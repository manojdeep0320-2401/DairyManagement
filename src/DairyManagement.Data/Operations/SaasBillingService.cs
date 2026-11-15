using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class SaasBillingService(ApplicationDbContext db, ITenantContext tenantContext,
    UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles,
    IFarmerPortalOtpHasher otpHasher, ISaasProvisioningMessageSender messages,
    IPaymentGateway gateway, ISaasTenantWriteScope writeScope) : ISaasBillingService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const int VerificationMinutes = 15;
    private const int MaxVerificationAttempts = 5;

    public async Task<TenantRegistrationResult> RegisterTenantAsync(TenantRegistrationRequest request, string? remoteIp, CancellationToken ct)
    {
        var settings = await db.SaasPlatformSettings.AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        if (!settings.RegistrationEnabled) throw new InvalidOperationException("Dairy registration is currently closed by the platform administrator.");
        var key = request.IdempotencyKey.Trim();
        var existing = await db.TenantProvisioningRequests.SingleOrDefaultAsync(x => x.IdempotencyKey == key, ct);
        var email = request.OwnerEmail.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        var mobile = NormalizeMobile(request.MobileNumber);
        if (existing is not null)
        {
            if (!string.Equals(existing.NormalizedOwnerEmail, normalizedEmail, StringComparison.Ordinal)
                || !string.Equals(existing.NormalizedMobileNumber, mobile, StringComparison.Ordinal)
                || !string.Equals(existing.TenantCode, request.TenantCode.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("This idempotency key was already used for a different signup.");
            if (existing.Status is TenantProvisioningStatus.Provisioned or TenantProvisioningStatus.Rejected or TenantProvisioningStatus.ApprovedToProvision)
                return Result(existing);
            if (existing.Status == TenantProvisioningStatus.Expired)
                throw new InvalidOperationException("This signup request expired. Start a new registration.");
            var retryEmailCode = existing.EmailVerifiedAtUtc is null ? otpHasher.NewCode() : null;
            var retryMobileCode = existing.MobileVerifiedAtUtc is null ? otpHasher.NewCode() : null;
            if (retryEmailCode is not null) existing.EmailVerificationHash = HashCode("email", existing.Id, retryEmailCode);
            if (retryMobileCode is not null) existing.MobileVerificationHash = HashCode("mobile", existing.Id, retryMobileCode);
            existing.VerificationExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(VerificationMinutes);
            existing.VerificationAttempts = 0;
            await db.SaveChangesAsync(ct);
            await SendVerificationAsync(existing, retryEmailCode, retryMobileCode, ct);
            return Result(existing);
        }
        if (await db.UserManagerUsersIgnoreFilterEmailExistsAsync(users, email))
            throw new InvalidOperationException("An account with this email address already exists.");
        if (await db.TenantProvisioningRequests.AnyAsync(x => x.TenantCode == request.TenantCode.Trim().ToUpperInvariant()
            && (x.Status == TenantProvisioningStatus.VerificationPending || x.Status == TenantProvisioningStatus.ReadyToProvision
                || x.Status == TenantProvisioningStatus.ApprovedToProvision), ct))
            throw new InvalidOperationException("This dairy code is already being used by another signup request.");
        if (await db.Tenants.AnyAsync(x => x.TenantCode == request.TenantCode.Trim().ToUpperInvariant(), ct))
            throw new InvalidOperationException("This dairy code is already in use.");

        var row = new TenantProvisioningRequest
        {
            IdempotencyKey = key, DairyName = request.DairyName.Trim(), TenantCode = request.TenantCode.Trim().ToUpperInvariant(),
            OwnerName = request.OwnerName.Trim(), OwnerEmail = email, NormalizedOwnerEmail = normalizedEmail,
            MobileNumber = request.MobileNumber.Trim(), NormalizedMobileNumber = mobile, Address = Clean(request.Address),
            Village = Clean(request.Village), District = Clean(request.District), State = Clean(request.State),
            EmailVerificationHash = "pending", MobileVerificationHash = "pending", VerificationExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(VerificationMinutes)
        };
        var emailCode = otpHasher.NewCode();
        var mobileCode = otpHasher.NewCode();
        row.EmailVerificationHash = HashCode("email", row.Id, emailCode);
        row.MobileVerificationHash = HashCode("mobile", row.Id, mobileCode);
        db.TenantProvisioningRequests.Add(row);
        db.TenantProvisioningHistories.Add(new TenantProvisioningHistory { ProvisioningRequestId = row.Id, Action = "SignupSubmitted", ActorUserId = "Anonymous" });
        await db.SaveChangesAsync(ct);
        await SendVerificationAsync(row, emailCode, mobileCode, ct);
        return Result(row);
    }

    public async Task<bool> VerifyEmailAsync(ProvisioningContactCodeRequest request, CancellationToken ct)
        => await VerifyContactAsync(request, "email", ct);

    public async Task<bool> VerifyMobileAsync(ProvisioningContactCodeRequest request, CancellationToken ct)
        => await VerifyContactAsync(request, "mobile", ct);

    public async Task<TenantProvisioningStatusItem?> GetProvisioningStatusAsync(Guid requestId, CancellationToken ct)
    {
        var request = await db.TenantProvisioningRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        return request is null ? null : new TenantProvisioningStatusItem(request.Id, request.Status,
            request.EmailVerifiedAtUtc is not null, request.MobileVerifiedAtUtc is not null,
            request.VerificationExpiresAtUtc, request.ReviewReason);
    }

    public async Task<TenantProvisioningResult> CompleteProvisioningAsync(CompleteTenantProvisioningRequest request, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var item = await db.TenantProvisioningRequests.SingleOrDefaultAsync(x => x.Id == request.RequestId, ct)
            ?? throw new InvalidOperationException("The signup request was not found.");
        if (item.Status == TenantProvisioningStatus.Provisioned)
        {
            var prior = await db.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(x => x.TenantId == item.TenantId, ct);
            var priorTrial = await db.TenantTrials.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == item.TenantId, ct);
            return new TenantProvisioningResult(item.TenantId!.Value, item.OwnerEmail, prior.Id, priorTrial?.TrialStartAtUtc ?? now, priorTrial?.TrialEndAtUtc ?? now);
        }
        if (item.Status != TenantProvisioningStatus.ApprovedToProvision || item.EmailVerifiedAtUtc is null || item.MobileVerifiedAtUtc is null)
            throw new InvalidOperationException("Verify both owner contacts and wait for platform approval before creating the dairy workspace.");
        if (await db.Tenants.AnyAsync(x => x.TenantCode == item.TenantCode, ct)) throw new InvalidOperationException("This dairy code is already in use.");
        if (await users.FindByEmailAsync(item.OwnerEmail) is not null) throw new InvalidOperationException("An account with this email address already exists.");
        if (!await roles.RoleExistsAsync(DairyRoles.Owner)) throw new InvalidOperationException("Identity roles have not been seeded. Run the role seed command first.");

        var basic = await GetCurrentPublishedPlanAsync("BASIC", now, ct);
        if (basic.Plan is null || basic.Version is null) throw new InvalidOperationException("The platform administrator must publish and configure the Basic plan before tenant registration can be enabled.");
        var existingTrial = await db.TrialEligibilityRecords.AsNoTracking().AnyAsync(x => x.Eligible &&
            ((x.SubjectType == "email" && x.SubjectHash == SubjectHash(item.NormalizedOwnerEmail))
             || (x.SubjectType == "mobile" && x.SubjectHash == SubjectHash(item.NormalizedMobileNumber))), ct);
        var settings = await db.SaasPlatformSettings.SingleAsync(x => x.Id == 1, ct);
        var trialEligible = !existingTrial;
        var tenant = new Tenant
        {
            DairyName = item.DairyName, TenantCode = item.TenantCode, OwnerName = item.OwnerName,
            MobileNumber = item.MobileNumber, Email = item.OwnerEmail, Address = item.Address, Village = item.Village,
            District = item.District, State = item.State, CreatedAt = now, LedgerGoLiveAtUtc = now,
            IsActive = true, SubscriptionEnforcementEnabled = true
        };
        var owner = new ApplicationUser
        {
            UserName = item.OwnerEmail, Email = item.OwnerEmail, EmailConfirmed = true,
            PhoneNumber = item.MobileNumber, PhoneNumberConfirmed = true, FullName = item.OwnerName,
            TenantId = tenant.Id, TenantMembershipKey = tenant.Id, IsActive = true, CreatedAt = now
        };
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        using var tenantWrite = writeScope.EnterTenant(tenant.Id);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(ct);
        TenantTrial? trial = null;
        if (trialEligible)
        {
            trial = new TenantTrial { TenantId = tenant.Id, PlanVersionId = basic.Version.Id, TrialStartAtUtc = now,
                TrialEndAtUtc = now.AddDays(settings.TrialDays), CreatedAtUtc = now };
            db.TenantTrials.Add(trial);
        }
        var subscription = new TenantSubscription
        {
            TenantId = tenant.Id, PlanVersionId = basic.Version.Id, TenantTrialId = trial?.Id,
            State = trialEligible ? SubscriptionState.Trialing : SubscriptionState.Expired,
            StartedAtUtc = now, CurrencyCode = settings.CurrencyCode, IsLegacyBillingExempt = false,
            CurrentPeriodStartAtUtc = trial?.TrialStartAtUtc, CurrentPeriodEndAtUtc = trial?.TrialEndAtUtc,
            NextBillingAtUtc = trial?.TrialEndAtUtc
        };
        db.TenantSubscriptions.Add(subscription);
        var snapshot = await CreateEntitlementSnapshotAsync(tenant.Id, subscription.Id, basic.Version.Id, now, owner.Id, "Trial", ct);
        if (!trialEligible) snapshot.EffectiveToUtc = now;
        db.TenantEntitlementSnapshots.Add(snapshot);
        var createUser = await users.CreateAsync(owner, request.Password);
        if (!createUser.Succeeded)
            throw new InvalidOperationException($"Owner account could not be created: {string.Join(", ", createUser.Errors.Select(x => x.Description))}");
        var assignRole = await users.AddToRoleAsync(owner, DairyRoles.Owner);
        if (!assignRole.Succeeded) throw new InvalidOperationException("The Owner role could not be assigned.");

        db.TrialEligibilityRecords.Add(new TrialEligibilityRecord { SubjectType = "email", SubjectHash = SubjectHash(item.NormalizedOwnerEmail), ProvisioningRequestId = item.Id, TenantId = tenant.Id, Eligible = trialEligible });
        db.TrialEligibilityRecords.Add(new TrialEligibilityRecord { SubjectType = "mobile", SubjectHash = SubjectHash(item.NormalizedMobileNumber), ProvisioningRequestId = item.Id, TenantId = tenant.Id, Eligible = trialEligible });
        item.Status = TenantProvisioningStatus.Provisioned;
        item.TenantId = tenant.Id; item.OwnerUserId = owner.Id; item.ProvisionedAtUtc = now;
        db.TenantProvisioningHistories.Add(new TenantProvisioningHistory { ProvisioningRequestId = item.Id, TenantId = tenant.Id, Action = trialEligible ? "TenantProvisionedTrialStarted" : "TenantProvisionedTrialIneligible", ActorUserId = owner.Id });
        db.SaasAuditLogs.Add(new SaasAuditLog { TenantId = tenant.Id, ActorUserId = owner.Id, Action = "TenantProvisioned", EntityType = "Tenant", EntityId = tenant.Id.ToString(), Reason = trialEligible ? "Owner verification succeeded; trial created." : "Owner verification succeeded; prior trial history found." });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new TenantProvisioningResult(tenant.Id, owner.Email!, subscription.Id, trial?.TrialStartAtUtc ?? now, trial?.TrialEndAtUtc ?? now);
    }

    public async Task<PlanCatalog> GetCatalogAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var plans = await GetPlanCatalogAsync(now, publishedOnly: true, ct);
        var settings = await db.SaasPlatformSettings.AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        return new PlanCatalog(plans, settings.TrialDays, settings.CurrencyCode);
    }

    public async Task<TenantSubscriptionSummary?> GetCurrentSubscriptionAsync(CancellationToken ct)
    {
        var tenantId = RequireTenant();
        var subscription = await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync(ct);
        if (subscription is null) return null;
        return await ToSubscriptionSummaryAsync(subscription, ct);
    }

    public async Task<TenantBillingPage> GetBillingPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var subscription = await GetCurrentSubscriptionAsync(ct);
        var invoices = await db.SubscriptionInvoices.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.IssuedAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new TenantBillingInvoice(x.Id, x.InvoiceNumber, x.State, x.CurrencyCode, x.Subtotal, x.DiscountAmount, x.TaxAmount,
                x.TotalAmount, x.PaidAmount, x.IssuedAtUtc, x.DueAtUtc, x.BilledToNameSnapshot)).ToListAsync(ct);
        var payments = await db.SubscriptionPayments.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc).Take(pageSize)
            .Select(x => new TenantPaymentItem(x.Id, x.Gateway, x.GatewayPaymentId, x.State, x.Amount, x.CurrencyCode, x.CreatedAtUtc, x.CapturedAtUtc)).ToListAsync(ct);
        return new TenantBillingPage(subscription, invoices, payments);
    }

    public async Task<TenantInvoiceDocument?> GetInvoiceAsync(Guid invoiceId, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        var invoice = await db.SubscriptionInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == invoiceId && x.TenantId == tenantId, ct);
        if (invoice is null) return null;
        var lines = await db.SubscriptionInvoiceLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.InvoiceId == invoiceId).ToListAsync(ct);
        var lineIds = lines.Select(x => x.Id).ToArray();
        var taxes = await db.SubscriptionInvoiceTaxComponents.AsNoTracking().Where(x => x.TenantId == tenantId && lineIds.Contains(x.InvoiceLineId)).ToListAsync(ct);
        var dto = new TenantBillingInvoice(invoice.Id, invoice.InvoiceNumber, invoice.State, invoice.CurrencyCode, invoice.Subtotal,
            invoice.DiscountAmount, invoice.TaxAmount, invoice.TotalAmount, invoice.PaidAmount, invoice.IssuedAtUtc, invoice.DueAtUtc, invoice.BilledToNameSnapshot);
        return new TenantInvoiceDocument(dto, invoice.SellerNameSnapshot, invoice.SellerTaxRegistrationSnapshot,
            invoice.SellerAddressSnapshot, invoice.CurrencyCode, lines, taxes);
    }

    public async Task<TenantPaymentReceipt?> GetPaymentReceiptAsync(Guid paymentId, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        var payment = await db.SubscriptionPayments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId
            && x.TenantId == tenantId && x.State == GatewayPaymentState.Captured && x.GatewayPaymentId != null, ct);
        if (payment is null) return null;
        var invoice = await db.SubscriptionInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == payment.InvoiceId
            && x.TenantId == tenantId, ct);
        if (invoice is null || payment.CapturedAtUtc is null) return null;
        return new TenantPaymentReceipt(payment.Id, invoice.InvoiceNumber, payment.Gateway, payment.GatewayPaymentId!,
            payment.Amount, payment.CurrencyCode, payment.CapturedAtUtc.Value, invoice.BilledToNameSnapshot,
            invoice.SellerNameSnapshot, invoice.SellerTaxRegistrationSnapshot, invoice.SellerAddressSnapshot);
    }

    public async Task<SubscriptionCheckoutResult> CreateCheckoutAsync(SubscriptionCheckoutRequest request, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        if (!tenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can start subscription checkout.");
        var settings = await db.SaasPlatformSettings.AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        if (!settings.CheckoutEnabled) throw new InvalidOperationException("Subscription checkout is currently disabled by the platform administrator.");
        if (!string.Equals(settings.CurrencyCode, "INR", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Razorpay checkout is enabled only for INR subscriptions.");
        var idemKey = request.IdempotencyKey.Trim();
        var duplicate = await db.SubscriptionPayments.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idemKey, ct);
        if (duplicate is not null)
        {
            if (duplicate.GatewayOrderId is null)
            {
                var retryOrder = await gateway.CreateOrderAsync(new ProviderOrderRequest(duplicate.Id.ToString("N"), duplicate.Amount, duplicate.CurrencyCode,
                    new Dictionary<string, string> { ["tenantId"] = tenantId.ToString("N"), ["paymentId"] = duplicate.Id.ToString("N"), ["invoiceId"] = duplicate.InvoiceId.ToString("N") }), ct);
                duplicate.GatewayOrderId = retryOrder.ProviderOrderId; duplicate.State = GatewayPaymentState.Pending;
                await db.SaveChangesAsync(ct);
            }
            return await ToCheckoutResultAsync(duplicate, ct);
        }
        var now = DateTimeOffset.UtcNow;
        var version = await db.SubscriptionPlanVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.PlanVersionId
            && x.IsPublished && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now), ct)
            ?? throw new InvalidOperationException("The selected plan version is not available for purchase.");
        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(x => x.Id == version.PlanId && x.IsEnabled, ct);
        var price = await db.SubscriptionPlanPrices.AsNoTracking().Where(x => x.PlanVersionId == version.Id && x.Interval == request.Interval
            && x.CurrencyCode == settings.CurrencyCode && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
            .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("This plan version does not have a current price for the selected billing interval.");
        var subscription = await db.TenantSubscriptions.Where(x => x.TenantId == tenantId
                && x.State != SubscriptionState.Cancelled && x.State != SubscriptionState.Expired)
            .OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync(ct);
        if (subscription is null)
        {
            subscription = new TenantSubscription { TenantId = tenantId, PlanVersionId = version.Id, State = SubscriptionState.Expired,
                StartedAtUtc = now, CurrencyCode = settings.CurrencyCode };
            db.TenantSubscriptions.Add(subscription);
            await db.SaveChangesAsync(ct);
        }
        if (subscription.State == SubscriptionState.Active && subscription.CurrentPeriodEndAtUtc > now)
        {
            var currentRank = await db.SubscriptionPlanVersions.Where(x => x.Id == subscription.PlanVersionId).Join(db.SubscriptionPlans,
                v => v.PlanId, p => p.Id, (v, p) => p.DisplayOrder).SingleOrDefaultAsync(ct);
            if (plan.DisplayOrder < currentRank || request.Interval != subscription.BillingInterval)
                throw new InvalidOperationException("Downgrades and billing-cycle changes take effect at the next renewal. Schedule the change from the subscription page.");
        }
        var amount = price.Amount;
        var currentEnd = subscription.CurrentPeriodEndAtUtc;
        var isProration = subscription.State == SubscriptionState.Active && currentEnd > now && subscription.PriceSnapshot is decimal oldPrice;
        if (isProration)
        {
            var start = subscription.CurrentPeriodStartAtUtc ?? subscription.StartedAtUtc;
            var fraction = Math.Clamp((decimal)(currentEnd!.Value - now).Ticks / Math.Max(1L, (currentEnd.Value - start).Ticks), 0m, 1m);
            amount = decimal.Round(Math.Max(0m, price.Amount - subscription.PriceSnapshot!.Value) * fraction, 2, MidpointRounding.AwayFromZero);
        }
        var coupon = string.IsNullOrWhiteSpace(request.CouponCode) ? null
            : await db.SubscriptionCoupons.SingleOrDefaultAsync(x => x.Code == request.CouponCode.Trim().ToUpperInvariant()
                && x.IsEnabled && x.StartsAtUtc <= now && (x.EndsAtUtc == null || x.EndsAtUtc > now)
                && (x.MaxRedemptions == null || x.RedeemedCount < x.MaxRedemptions), ct);
        if (!string.IsNullOrWhiteSpace(request.CouponCode) && coupon is null) throw new InvalidOperationException("The coupon code is invalid, expired, or fully redeemed.");
        if (coupon is not null && coupon.CurrencyCode != settings.CurrencyCode) throw new InvalidOperationException("This coupon is not configured for the subscription currency.");
        var discount = coupon is null ? 0m : coupon.DiscountType == CouponDiscountType.Percentage
            ? decimal.Round(amount * Math.Min(coupon.DiscountValue, 100m) / 100m, 2, MidpointRounding.AwayFromZero)
            : Math.Min(amount, coupon.DiscountValue);
        var adjustments = await db.SubscriptionAdjustments.Where(x => x.TenantId == tenantId
            && x.State == SubscriptionAdjustmentState.Approved).OrderBy(x => x.RequestedAtUtc).ToListAsync(ct);
        if (adjustments.Any(x => !string.Equals(x.CurrencyCode, settings.CurrencyCode, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("An approved invoice adjustment uses a different currency and must be reviewed by the platform administrator.");
        var debits = adjustments.Where(x => x.Type == SubscriptionAdjustmentType.Debit).Sum(x => x.Amount);
        var credits = adjustments.Where(x => x.Type == SubscriptionAdjustmentType.Credit).Sum(x => x.Amount);
        var invoiceSubtotal = amount + debits;
        var invoiceDiscount = discount + credits;
        var net = invoiceSubtotal - invoiceDiscount;
        if (net < 1m)
            throw new InvalidOperationException("The approved credits exceed this invoice amount. Ask a platform administrator to review the adjustment before checkout.");
        var tenant = await db.Tenants.SingleAsync(x => x.Id == tenantId, ct);
        var invoice = await CreateInvoiceAsync(tenant, subscription, plan, version, price, request.Interval, amount, discount, coupon,
            net, settings, now, isProration, adjustments, ct);
        foreach (var adjustment in adjustments)
        {
            adjustment.State = SubscriptionAdjustmentState.Applied;
            adjustment.AppliedInvoiceId = invoice.Id;
            adjustment.AppliedAtUtc = now;
        }
        var cycleStart = isProration ? now : subscription.State == SubscriptionState.Active && currentEnd > now ? currentEnd!.Value : now;
        var cycleEnd = isProration ? currentEnd!.Value : AddInterval(cycleStart, request.Interval);
        var cycle = new SubscriptionBillingCycle { TenantId = tenantId, SubscriptionId = subscription.Id,
            IdempotencyKey = $"{idemKey}:cycle", PeriodStartAtUtc = cycleStart, PeriodEndAtUtc = cycleEnd,
            DueAtUtc = now, InvoiceId = invoice.Id, CreatedAtUtc = now };
        invoice.BillingCycleId = cycle.Id;
        db.SubscriptionBillingCycles.Add(cycle);
        var payment = new SubscriptionPayment { TenantId = tenantId, SubscriptionId = subscription.Id, InvoiceId = invoice.Id,
            IdempotencyKey = idemKey, Gateway = gateway.Name, Amount = invoice.TotalAmount, CurrencyCode = settings.CurrencyCode,
            State = GatewayPaymentState.Created, CreatedAtUtc = now };
        db.SubscriptionPayments.Add(payment);
        await db.SaveChangesAsync(ct);

        var providerOrder = await gateway.CreateOrderAsync(new ProviderOrderRequest(payment.Id.ToString("N"), payment.Amount, payment.CurrencyCode,
            new Dictionary<string, string> { ["tenantId"] = tenantId.ToString("N"), ["paymentId"] = payment.Id.ToString("N"), ["invoiceId"] = invoice.Id.ToString("N") }), ct);
        payment.GatewayOrderId = providerOrder.ProviderOrderId; payment.State = GatewayPaymentState.Pending;
        await db.SaveChangesAsync(ct);
        return await ToCheckoutResultAsync(payment, ct);
    }

    public async Task<PaymentReconciliationResult> ReconcileCheckoutAsync(GatewayCheckoutCallback request, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        var payment = await db.SubscriptionPayments.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.GatewayOrderId == request.GatewayOrderId, ct);
        if (payment is null) return new PaymentReconciliationResult(false, GatewayPaymentState.Failed, "Payment order not found.");
        if (!gateway.VerifyCheckoutSignature(request.GatewayOrderId, request.GatewayPaymentId, request.GatewaySignature))
            return new PaymentReconciliationResult(false, payment.State, "Payment signature verification failed.");
        var status = await gateway.GetPaymentAsync(request.GatewayPaymentId, ct);
        if (status is null || status.OrderId != payment.GatewayOrderId || status.AmountMinor != ToMinor(payment.Amount)
            || status.CurrencyCode != payment.CurrencyCode)
            return new PaymentReconciliationResult(false, payment.State, "Gateway payment details did not match this invoice.");
        if (!string.Equals(status.Status, "captured", StringComparison.OrdinalIgnoreCase))
        {
            if (payment.State != GatewayPaymentState.Captured) payment.State = MapPaymentState(status.Status);
            await db.SaveChangesAsync(ct);
            return new PaymentReconciliationResult(true, payment.State, "Gateway has not confirmed a captured payment yet. The subscription remains unchanged.");
        }
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ApplyCapturedPaymentAsync(payment, request.GatewayPaymentId, status.CapturedAtUtc ?? DateTimeOffset.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new PaymentReconciliationResult(true, GatewayPaymentState.Captured, "Payment is verified and the subscription is active.");
    }

    public async Task<bool> ReceiveWebhookAsync(string rawBody, string signature, string? eventId, CancellationToken ct)
    {
        var verified = gateway.VerifyWebhook(rawBody, signature, eventId);
        var duplicate = await db.GatewayWebhookEvents.AnyAsync(x => x.Gateway == gateway.Name && x.EventId == verified.EventId, ct);
        if (duplicate) return true;
        var webhook = new GatewayWebhookEvent { Gateway = gateway.Name, EventId = verified.EventId,
            EventType = verified.EventType, GatewayOrderId = verified.OrderId, GatewayPaymentId = verified.PaymentId,
            GatewayRefundId = verified.RefundId, Amount = verified.AmountMinor is long minor ? minor / 100m : null, CurrencyCode = verified.CurrencyCode,
            PayloadSha256 = verified.PayloadSha256, State = GatewayWebhookState.Received };
        db.GatewayWebhookEvents.Add(webhook);
        if (verified.EventType is "refund.processed" or "refund.failed" && !string.IsNullOrWhiteSpace(verified.RefundId))
        {
            var refund = await db.SubscriptionRefunds.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.GatewayRefundId == verified.RefundId, ct);
            if (refund is null)
            {
                webhook.State = GatewayWebhookState.Ignored; webhook.FailureSummary = "No locally recorded refund matched this provider event."; webhook.ProcessedAtUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct); return true;
            }
            using var refundScope = writeScope.EnterTenant(refund.TenantId);
            refund.State = verified.EventType == "refund.processed" ? SubscriptionRefundState.Succeeded : SubscriptionRefundState.Failed;
            refund.CompletedAtUtc = DateTimeOffset.UtcNow;
            if (refund.State == SubscriptionRefundState.Succeeded
                && !await db.SubscriptionCreditNotes.IgnoreQueryFilters().AnyAsync(x => x.TenantId == refund.TenantId && x.RefundId == refund.Id, ct))
            {
                var refundPayment = await db.SubscriptionPayments.IgnoreQueryFilters().SingleAsync(x => x.Id == refund.SubscriptionPaymentId && x.TenantId == refund.TenantId, ct);
                var invoice = await db.SubscriptionInvoices.IgnoreQueryFilters().SingleAsync(x => x.Id == refundPayment.InvoiceId && x.TenantId == refund.TenantId, ct);
                db.SubscriptionCreditNotes.Add(new SubscriptionCreditNote { TenantId = refund.TenantId, InvoiceId = invoice.Id,
                    RefundId = refund.Id, CreditNoteNumber = $"CN-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}",
                    Amount = refund.Amount, CurrencyCode = refundPayment.CurrencyCode, Reason = refund.Reason, IssuedAtUtc = DateTimeOffset.UtcNow,
                    IssuedByUserId = refund.ApprovedByUserId ?? "Platform" });
            }
            webhook.State = GatewayWebhookState.Processed; webhook.ProcessedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct); return true;
        }
        var isCapture = string.Equals(verified.EventType, "payment.captured", StringComparison.OrdinalIgnoreCase);
        if (!isCapture || string.IsNullOrWhiteSpace(verified.OrderId) || string.IsNullOrWhiteSpace(verified.PaymentId)
            || verified.AmountMinor is null || verified.CurrencyCode is null)
        {
            webhook.State = GatewayWebhookState.Ignored; webhook.ProcessedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct); return true;
        }
        var payment = await db.SubscriptionPayments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Gateway == gateway.Name
            && x.GatewayOrderId == verified.OrderId, ct);
        if (payment is null)
        {
            webhook.State = GatewayWebhookState.Ignored; webhook.FailureSummary = "No locally recorded order matched this provider event."; webhook.ProcessedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct); return true;
        }
        if (verified.AmountMinor.Value != ToMinor(payment.Amount) || !string.Equals(verified.CurrencyCode, payment.CurrencyCode, StringComparison.OrdinalIgnoreCase))
        {
            webhook.State = GatewayWebhookState.Failed; webhook.FailureSummary = "Captured amount or currency did not match the invoice."; webhook.ProcessedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct); return true;
        }
        using var tenantScope = writeScope.EnterTenant(payment.TenantId);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ApplyCapturedPaymentAsync(payment, verified.PaymentId, DateTimeOffset.UtcNow, ct);
        webhook.State = GatewayWebhookState.Processed; webhook.ProcessedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task CancelSubscriptionAsync(CancelSubscriptionRequest request, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        if (!tenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can cancel a subscription.");
        var item = await db.TenantSubscriptions.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.State != SubscriptionState.Cancelled && x.State != SubscriptionState.Expired, ct)
            ?? throw new InvalidOperationException("There is no active subscription to cancel.");
        var now = DateTimeOffset.UtcNow;
        if (request.CancelAtPeriodEnd && item.CurrentPeriodEndAtUtc > now)
        {
            item.CancelAtPeriodEnd = true; item.CancellationRequestedAtUtc = now; item.CancellationReason = Clean(request.Reason);
        }
        else
        {
            item.State = SubscriptionState.Cancelled; item.CancelledAtUtc = now; item.CancellationRequestedAtUtc = now;
            item.CancellationReason = Clean(request.Reason); item.CancelAtPeriodEnd = false;
        }
        db.SaasAuditLogs.Add(new SaasAuditLog { TenantId = tenantId, ActorUserId = tenantContext.UserId ?? "Unknown",
            Action = request.CancelAtPeriodEnd ? "CancellationScheduled" : "SubscriptionCancelled", EntityType = "TenantSubscription", EntityId = item.Id.ToString(), Reason = Clean(request.Reason) });
        await db.SaveChangesAsync(ct);
    }

    public async Task SchedulePlanChangeAsync(ChangeSubscriptionPlanRequest request, CancellationToken ct)
    {
        var tenantId = RequireTenant();
        if (!tenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can change the subscription plan.");
        var subscription = await db.TenantSubscriptions.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.State == SubscriptionState.Active, ct)
            ?? throw new InvalidOperationException("A paid active subscription is required to schedule a plan change.");
        if (subscription.CurrentPeriodEndAtUtc is null || subscription.CurrentPeriodEndAtUtc <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("The subscription is due for renewal; select the new plan in the renewal checkout.");
        var version = await db.SubscriptionPlanVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.PlanVersionId && x.IsPublished, ct)
            ?? throw new InvalidOperationException("The selected plan version is not published.");
        var oldRank = await db.SubscriptionPlanVersions.Where(x => x.Id == subscription.PlanVersionId).Join(db.SubscriptionPlans, v => v.PlanId, p => p.Id, (v, p) => p.DisplayOrder).SingleAsync(ct);
        var newRank = await db.SubscriptionPlans.Where(x => x.Id == version.PlanId).Select(x => x.DisplayOrder).SingleAsync(ct);
        if (newRank >= oldRank && request.Interval == subscription.BillingInterval)
            throw new InvalidOperationException("Upgrades take effect after the verified upgrade payment. Use checkout to upgrade now.");
        subscription.PendingPlanVersionId = version.Id; subscription.PendingBillingInterval = request.Interval;
        subscription.PendingChangeEffectiveAtUtc = subscription.CurrentPeriodEndAtUtc;
        db.SaasAuditLogs.Add(new SaasAuditLog { TenantId = tenantId, ActorUserId = tenantContext.UserId ?? "Unknown",
            Action = "PlanChangeScheduled", EntityType = "TenantSubscription", EntityId = subscription.Id.ToString(), Reason = $"Effective at period end {subscription.CurrentPeriodEndAtUtc:O}." });
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> VerifyContactAsync(ProvisioningContactCodeRequest request, string contact, CancellationToken ct)
    {
        var item = await db.TenantProvisioningRequests.SingleOrDefaultAsync(x => x.Id == request.RequestId, ct);
        if (item is null || item.Status is TenantProvisioningStatus.Provisioned or TenantProvisioningStatus.Rejected
            or TenantProvisioningStatus.Expired or TenantProvisioningStatus.ApprovedToProvision) return false;
        var now = DateTimeOffset.UtcNow;
        if (item.VerificationExpiresAtUtc <= now || item.VerificationAttempts >= MaxVerificationAttempts)
        {
            item.Status = TenantProvisioningStatus.Expired; await db.SaveChangesAsync(ct); return false;
        }
        var expected = contact == "email" ? item.EmailVerificationHash : item.MobileVerificationHash;
        var valid = otpHasher.Verify($"saas:{contact}:{item.Id:N}:{request.Code.Trim()}", expected);
        item.VerificationAttempts++;
        if (!valid) { await db.SaveChangesAsync(ct); return false; }
        if (contact == "email") item.EmailVerifiedAtUtc = now; else item.MobileVerifiedAtUtc = now;
        if (item.EmailVerifiedAtUtc is not null && item.MobileVerifiedAtUtc is not null) item.Status = TenantProvisioningStatus.ReadyToProvision;
        db.TenantProvisioningHistories.Add(new TenantProvisioningHistory { ProvisioningRequestId = item.Id,
            Action = contact == "email" ? "OwnerEmailVerified" : "OwnerMobileVerified", ActorUserId = "OwnerVerification" });
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task SendVerificationAsync(TenantProvisioningRequest row, string? emailCode, string? mobileCode, CancellationToken ct)
    {
        if (emailCode is not null) await messages.SendEmailVerificationAsync(row.OwnerEmail, row.DairyName, emailCode, ct);
        if (mobileCode is not null && !await messages.SendMobileVerificationAsync(row.MobileNumber, row.DairyName, mobileCode, ct))
            throw new InvalidOperationException("Mobile verification could not be delivered. Configure an SMS provider and retry signup with the same idempotency key.");
    }

    private string HashCode(string contact, Guid id, string code) => otpHasher.Hash($"saas:{contact}:{id:N}:{code}");
    private string SubjectHash(string value) => otpHasher.Hash("saas-trial-subject:" + value);
    private static TenantRegistrationResult Result(TenantProvisioningRequest row) => new(row.Id, row.VerificationExpiresAtUtc,
        MaskEmail(row.OwnerEmail), MaskMobile(row.MobileNumber));

    private async Task<(SubscriptionPlan? Plan, SubscriptionPlanVersion? Version)> GetCurrentPublishedPlanAsync(string code, DateTimeOffset now, CancellationToken ct)
    {
        return await (from plan in db.SubscriptionPlans.AsNoTracking()
                      join version in db.SubscriptionPlanVersions.AsNoTracking() on plan.Id equals version.PlanId
                      where plan.Code == code && plan.IsEnabled && version.IsPublished && version.EffectiveFromUtc <= now
                          && (version.EffectiveToUtc == null || version.EffectiveToUtc > now)
                      orderby version.VersionNumber descending
                      select new ValueTuple<SubscriptionPlan, SubscriptionPlanVersion>(plan, version)).FirstOrDefaultAsync(ct);
    }

    private async Task<IReadOnlyList<SubscriptionPlanItem>> GetPlanCatalogAsync(DateTimeOffset now, bool publishedOnly, CancellationToken ct)
    {
        var plans = await db.SubscriptionPlans.AsNoTracking().Where(x => x.IsEnabled).OrderBy(x => x.DisplayOrder).ToListAsync(ct);
        var result = new List<SubscriptionPlanItem>();
        foreach (var plan in plans)
        {
            var version = await db.SubscriptionPlanVersions.AsNoTracking().Where(x => x.PlanId == plan.Id
                    && (!publishedOnly || x.IsPublished) && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
                .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
            if (version is null) continue;
            var prices = await db.SubscriptionPlanPrices.AsNoTracking().Where(x => x.PlanVersionId == version.Id
                && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now)).ToListAsync(ct);
            var features = await db.SubscriptionPlanFeatures.AsNoTracking().Where(x => x.PlanVersionId == version.Id)
                .ToDictionaryAsync(x => x.FeatureCode, x => x.IsEnabled, StringComparer.OrdinalIgnoreCase, ct);
            var limits = await db.SubscriptionPlanLimits.AsNoTracking().Where(x => x.PlanVersionId == version.Id)
                .ToDictionaryAsync(x => x.LimitCode, x => x.LimitValue, StringComparer.OrdinalIgnoreCase, ct);
            var monthly = prices.Where(x => x.Interval == BillingInterval.Monthly).OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
            var yearly = prices.Where(x => x.Interval == BillingInterval.Yearly).OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
            var purchasable = version.IsPublished && monthly is not null && yearly is not null && features.Count > 0 && limits.Count > 0;
            if (!publishedOnly || purchasable)
                result.Add(new SubscriptionPlanItem(plan.Id, plan.Code, plan.DisplayName, plan.Description, version.VersionNumber, version.Id,
                    monthly?.Amount, yearly?.Amount, monthly?.CurrencyCode ?? yearly?.CurrencyCode ?? "INR", features, limits, purchasable));
        }
        return result;
    }

    private async Task<TenantSubscriptionSummary> ToSubscriptionSummaryAsync(TenantSubscription subscription, CancellationToken ct)
    {
        var version = await db.SubscriptionPlanVersions.AsNoTracking().SingleAsync(x => x.Id == subscription.PlanVersionId, ct);
        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(x => x.Id == version.PlanId, ct);
        var now = DateTimeOffset.UtcNow;
        var snapshot = (await db.TenantEntitlementSnapshots.AsNoTracking().Where(x => x.TenantId == subscription.TenantId
            && x.SubscriptionId == subscription.Id).ToListAsync(ct))
            .Where(x => x.EffectiveFromUtc <= now && (x.EffectiveToUtc is null || x.EffectiveToUtc > now))
            .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
        var features = snapshot is null ? new Dictionary<string, bool>() : JsonSerializer.Deserialize<Dictionary<string, bool>>(snapshot.FeatureSnapshotJson) ?? [];
        var limits = snapshot is null ? new Dictionary<string, long>() : JsonSerializer.Deserialize<Dictionary<string, long>>(snapshot.LimitSnapshotJson) ?? [];
        return new TenantSubscriptionSummary(subscription.Id, plan.Code, plan.DisplayName, version.VersionNumber, subscription.State,
            subscription.BillingInterval, subscription.CurrencyCode, subscription.PriceSnapshot, subscription.CurrentPeriodEndAtUtc,
            subscription.GraceEndsAtUtc, subscription.CancelAtPeriodEnd, features, limits, subscription.IsLegacyBillingExempt);
    }

    private async Task<SubscriptionInvoice> CreateInvoiceAsync(Tenant tenant, TenantSubscription subscription, SubscriptionPlan plan,
        SubscriptionPlanVersion version, SubscriptionPlanPrice price, BillingInterval interval, decimal subtotal, decimal discount,
        SubscriptionCoupon? coupon, decimal net, SaasPlatformSettings settings, DateTimeOffset now, bool isProration,
        IReadOnlyList<SubscriptionAdjustment> adjustments, CancellationToken ct)
    {
        var debits = adjustments.Where(x => x.Type == SubscriptionAdjustmentType.Debit).Sum(x => x.Amount);
        var credits = adjustments.Where(x => x.Type == SubscriptionAdjustmentType.Credit).Sum(x => x.Amount);
        var invoiceId = Guid.NewGuid();
        var invoice = new SubscriptionInvoice { Id = invoiceId, TenantId = tenant.Id, SubscriptionId = subscription.Id,
            InvoiceNumber = $"DF-{now:yyyyMMdd}-{invoiceId.ToString("N")[..10].ToUpperInvariant()}", State = SubscriptionInvoiceState.Issued,
            CurrencyCode = settings.CurrencyCode, Subtotal = subtotal + debits, DiscountAmount = discount + credits, TotalAmount = net,
            BilledToNameSnapshot = tenant.DairyName, BilledToEmailSnapshot = tenant.Email ?? "", TaxRegistrationSnapshot = tenant.TaxRegistrationNumber,
            AddressSnapshot = tenant.Address, SellerNameSnapshot = settings.SellerName,
            SellerTaxRegistrationSnapshot = settings.SellerTaxRegistration, SellerAddressSnapshot = settings.SellerAddress,
            IssuedAtUtc = now, DueAtUtc = now.AddDays(7) };
        var lineId = Guid.NewGuid();
        var periodStart = isProration ? now : subscription.State == SubscriptionState.Active && subscription.CurrentPeriodEndAtUtc > now
            ? subscription.CurrentPeriodEndAtUtc.Value : now;
        var periodEnd = isProration ? subscription.CurrentPeriodEndAtUtc!.Value : AddInterval(periodStart, interval);
        var snapshot = JsonSerializer.Serialize(new PlanPurchaseSnapshot(version.Id, interval, periodStart, periodEnd, price.Amount, isProration), JsonOptions);
        db.SubscriptionInvoices.Add(invoice);
        var invoiceLines = new List<SubscriptionInvoiceLine> { new() { Id = lineId, TenantId = tenant.Id, InvoiceId = invoice.Id,
            Description = $"{plan.DisplayName} {(interval == BillingInterval.Monthly ? "Monthly" : "Yearly")} subscription",
            LineType = "Plan", UnitAmount = subtotal, LineAmount = subtotal - discount, PlanSnapshotJson = snapshot } };
        foreach (var adjustment in adjustments)
        {
            var sign = adjustment.Type == SubscriptionAdjustmentType.Credit ? -1m : 1m;
            invoiceLines.Add(new SubscriptionInvoiceLine { TenantId = tenant.Id, InvoiceId = invoice.Id,
                Description = $"{(adjustment.Type == SubscriptionAdjustmentType.Credit ? "Credit" : "Debit")} adjustment: {adjustment.Reason}",
                LineType = adjustment.Type == SubscriptionAdjustmentType.Credit ? "CreditAdjustment" : "DebitAdjustment",
                UnitAmount = sign * adjustment.Amount, LineAmount = sign * adjustment.Amount,
                PlanSnapshotJson = JsonSerializer.Serialize(new { adjustment.Id, adjustment.Type, adjustment.Reason }, JsonOptions) });
        }
        db.SubscriptionInvoiceLines.AddRange(invoiceLines);
        if (coupon is not null)
            db.SubscriptionCouponRedemptions.Add(new SubscriptionCouponRedemption { TenantId = tenant.Id, CouponId = coupon.Id,
                InvoiceId = invoice.Id, DiscountAmount = discount, RedeemedAtUtc = now });
        if (!string.IsNullOrWhiteSpace(settings.TaxCode))
        {
            var components = await db.SaasTaxConfigurations.AsNoTracking().Where(x => x.TaxCode == settings.TaxCode && x.IsEnabled
                && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now)).ToListAsync(ct);
            var totalTax = 0m;
            foreach (var component in components)
            {
                foreach (var line in invoiceLines)
                {
                    var tax = decimal.Round(line.LineAmount * component.RatePercent / 100m, 2, MidpointRounding.AwayFromZero);
                    line.TaxAmount += tax; totalTax += tax;
                    if (tax != 0m)
                        db.SubscriptionInvoiceTaxComponents.Add(new SubscriptionInvoiceTaxComponent { TenantId = tenant.Id,
                            InvoiceLineId = line.Id, ComponentCode = component.ComponentCode, RatePercent = component.RatePercent,
                            TaxableAmount = line.LineAmount, Amount = tax });
                }
            }
            invoice.TaxAmount = totalTax; invoice.TotalAmount = net + totalTax;
        }
        if (invoice.TotalAmount < 1m) throw new InvalidOperationException("Checkout amount must be at least ₹1.00 after discounts.");
        if (!string.IsNullOrWhiteSpace(coupon?.Code)) coupon.RedeemedCount++;
        return invoice;
    }

    private async Task ApplyCapturedPaymentAsync(SubscriptionPayment payment, string providerPaymentId, DateTimeOffset capturedAt, CancellationToken ct)
    {
        if (payment.State == GatewayPaymentState.Captured) return;
        var invoice = await db.SubscriptionInvoices.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == payment.InvoiceId && x.TenantId == payment.TenantId, ct)
            ?? throw new InvalidOperationException("The payment invoice could not be found.");
        if (payment.Amount != invoice.TotalAmount || payment.CurrencyCode != invoice.CurrencyCode)
            throw new InvalidOperationException("Gateway payment does not match its immutable invoice total.");
        var cycle = await db.SubscriptionBillingCycles.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.InvoiceId == invoice.Id && x.TenantId == payment.TenantId, ct)
            ?? throw new InvalidOperationException("The subscription billing cycle was not found.");
        var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == payment.SubscriptionId && x.TenantId == payment.TenantId, ct)
            ?? throw new InvalidOperationException("The tenant subscription was not found.");
        var line = await db.SubscriptionInvoiceLines.IgnoreQueryFilters().SingleAsync(x => x.InvoiceId == invoice.Id
            && x.TenantId == payment.TenantId && x.LineType == "Plan", ct);
        var plan = JsonSerializer.Deserialize<PlanPurchaseSnapshot>(line.PlanSnapshotJson, JsonOptions)
            ?? throw new InvalidOperationException("The purchased plan snapshot is invalid.");
        var wasRestricted = subscription.State is SubscriptionState.PastDue or SubscriptionState.GracePeriod
            or SubscriptionState.Suspended or SubscriptionState.Expired or SubscriptionState.Cancelled;
        var oldSnapshot = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().Where(x => x.TenantId == payment.TenantId
            && x.SubscriptionId == subscription.Id && x.EffectiveToUtc == null).OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefaultAsync(ct);
        if (oldSnapshot is not null) oldSnapshot.EffectiveToUtc = capturedAt;
        subscription.PlanVersionId = plan.PlanVersionId;
        subscription.State = SubscriptionState.Active;
        subscription.BillingInterval = plan.Interval;
        subscription.CurrencyCode = invoice.CurrencyCode;
        subscription.PriceSnapshot = plan.ListPrice;
        if (!plan.IsProration) subscription.CurrentPeriodStartAtUtc = cycle.PeriodStartAtUtc;
        subscription.CurrentPeriodEndAtUtc = cycle.PeriodEndAtUtc;
        subscription.NextBillingAtUtc = cycle.PeriodEndAtUtc;
        subscription.GraceEndsAtUtc = null; subscription.SuspendedAtUtc = null;
        subscription.PendingPlanVersionId = null; subscription.PendingBillingInterval = null; subscription.PendingChangeEffectiveAtUtc = null;
        if (wasRestricted) subscription.ReactivatedAtUtc = capturedAt;
        payment.State = GatewayPaymentState.Captured; payment.GatewayPaymentId = providerPaymentId; payment.CapturedAtUtc = capturedAt;
        invoice.State = SubscriptionInvoiceState.Paid; invoice.PaidAmount = invoice.TotalAmount; invoice.PaidAtUtc = capturedAt;
        cycle.PaymentVerified = true;
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(x => x.Id == payment.TenantId, ct);
        tenant.SubscriptionEnforcementEnabled = true; tenant.IsActive = true;
        var snapshot = await CreateEntitlementSnapshotAsync(payment.TenantId, subscription.Id, plan.PlanVersionId, capturedAt, "Gateway", "Plan", ct);
        db.TenantEntitlementSnapshots.Add(snapshot);
        if (subscription.TenantTrialId is Guid trialId)
        {
            var trial = await db.TenantTrials.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == trialId && x.TenantId == payment.TenantId, ct);
            if (trial is not null) { trial.Converted = true; trial.ConvertedAtUtc = capturedAt; }
        }
        db.SaasAuditLogs.Add(new SaasAuditLog { TenantId = payment.TenantId, ActorUserId = "RazorpayWebhook",
            Action = "SubscriptionPaymentCaptured", EntityType = "SubscriptionPayment", EntityId = payment.Id.ToString(), Reason = "Provider verified payment capture." });
    }

    private async Task<TenantEntitlementSnapshot> CreateEntitlementSnapshotAsync(Guid tenantId, Guid subscriptionId,
        Guid versionId, DateTimeOffset effectiveAt, string actor, string source, CancellationToken ct)
    {
        var features = await db.SubscriptionPlanFeatures.AsNoTracking().Where(x => x.PlanVersionId == versionId)
            .ToDictionaryAsync(x => x.FeatureCode, x => x.IsEnabled, StringComparer.OrdinalIgnoreCase, ct);
        var limits = await db.SubscriptionPlanLimits.AsNoTracking().Where(x => x.PlanVersionId == versionId)
            .ToDictionaryAsync(x => x.LimitCode, x => x.LimitValue, StringComparer.OrdinalIgnoreCase, ct);
        return new TenantEntitlementSnapshot { TenantId = tenantId, SubscriptionId = subscriptionId, PlanVersionId = versionId,
            FeatureSnapshotJson = JsonSerializer.Serialize(features, JsonOptions), LimitSnapshotJson = JsonSerializer.Serialize(limits, JsonOptions),
            EffectiveFromUtc = effectiveAt, Source = source, CreatedByUserId = actor, CreatedAtUtc = effectiveAt };
    }

    private async Task<SubscriptionCheckoutResult> ToCheckoutResultAsync(SubscriptionPayment payment, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(payment.GatewayOrderId)) throw new InvalidOperationException("The payment gateway order is not ready yet.");
        var invoice = await db.SubscriptionInvoices.AsNoTracking().SingleAsync(x => x.Id == payment.InvoiceId && x.TenantId == payment.TenantId, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == payment.TenantId, ct);
        return new SubscriptionCheckoutResult(payment.Id, invoice.Id, payment.GatewayOrderId, gateway.PublicKeyId,
            ToMinor(payment.Amount), payment.CurrencyCode, tenant.DairyName, tenant.Email ?? "", $"DairyFlow invoice {invoice.InvoiceNumber}");
    }

    private Guid RequireTenant() => !tenantContext.IsPlatformAdmin && tenantContext.TenantId is Guid id
        ? id : throw new UnauthorizedAccessException("A dairy tenant is required for billing operations.");
    private static string NormalizeMobile(string value) => new string(value.Where(char.IsDigit).ToArray());
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string MaskEmail(string email)
    {
        var parts = email.Split('@'); return parts.Length != 2 ? "***" : $"{parts[0][..Math.Min(parts[0].Length, 2)]}***@{parts[1]}";
    }
    private static string MaskMobile(string mobile) => mobile.Length < 4 ? "****" : $"******{mobile[^4..]}";
    private static long ToMinor(decimal amount) => checked((long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));
    private static DateTimeOffset AddInterval(DateTimeOffset at, BillingInterval interval) => interval == BillingInterval.Monthly ? at.AddMonths(1) : at.AddYears(1);
    private static GatewayPaymentState MapPaymentState(string status) => status.ToLowerInvariant() switch
    {
        "authorized" => GatewayPaymentState.Authorized,
        "captured" => GatewayPaymentState.Captured,
        "failed" => GatewayPaymentState.Failed,
        "cancelled" => GatewayPaymentState.Cancelled,
        _ => GatewayPaymentState.Pending
    };

    private sealed record PlanPurchaseSnapshot(Guid PlanVersionId, BillingInterval Interval, DateTimeOffset PeriodStart,
        DateTimeOffset PeriodEnd, decimal ListPrice, bool IsProration);
}

internal static class SaasIdentityQueryExtensions
{
    public static async Task<bool> UserManagerUsersIgnoreFilterEmailExistsAsync(this ApplicationDbContext db,
        UserManager<ApplicationUser> users, string email)
        => await users.FindByEmailAsync(email) is not null;
}
