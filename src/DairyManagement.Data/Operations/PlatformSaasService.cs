using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

public sealed class PlatformSaasService(ApplicationDbContext db, ITenantContext tenantContext,
    IPaymentGateway gateway, ISaasTenantWriteScope writeScope, ISaasBillingNotifier notifier,
    ILogger<PlatformSaasService> logger) : IPlatformSaasService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] CommercialPlanCodes = ["BASIC", "STANDARD", "PREMIUM"];
    private static readonly string[] RequiredLimitCodes = ["FARMERS", "COLLECTORS", "USERS", "CHILLING_CENTRES"];

    public async Task<IReadOnlyList<SubscriptionPlanItem>> GetPlansAsync(CancellationToken ct)
    {
        RequirePlatformAdmin();
        var now = DateTimeOffset.UtcNow;
        var plans = await db.SubscriptionPlans.AsNoTracking().OrderBy(x => x.DisplayOrder).ToListAsync(ct);
        var result = new List<SubscriptionPlanItem>();
        foreach (var plan in plans)
        {
            var version = await db.SubscriptionPlanVersions.AsNoTracking().Where(x => x.PlanId == plan.Id
                    && x.IsPublished && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
                .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
            if (version is null) continue;
            var prices = await db.SubscriptionPlanPrices.AsNoTracking().Where(x => x.PlanVersionId == version.Id
                && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now)).ToListAsync(ct);
            var features = await db.SubscriptionPlanFeatures.AsNoTracking().Where(x => x.PlanVersionId == version.Id)
                .ToDictionaryAsync(x => x.FeatureCode, x => x.IsEnabled, StringComparer.OrdinalIgnoreCase, ct);
            var limits = await db.SubscriptionPlanLimits.AsNoTracking().Where(x => x.PlanVersionId == version.Id)
                .ToDictionaryAsync(x => x.LimitCode, x => x.LimitValue, StringComparer.OrdinalIgnoreCase, ct);
            var month = prices.Where(x => x.Interval == BillingInterval.Monthly).OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
            var year = prices.Where(x => x.Interval == BillingInterval.Yearly).OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
            result.Add(new SubscriptionPlanItem(plan.Id, plan.Code, plan.DisplayName, plan.Description, version.VersionNumber, version.Id,
                month?.Amount, year?.Amount, month?.CurrencyCode ?? year?.CurrencyCode ?? "INR", features, limits,
                plan.IsEnabled && version.IsPublished && month is not null && year is not null && features.Count > 0 && limits.Count > 0));
        }
        return result;
    }

    public async Task<IReadOnlyList<PlatformProvisioningRequestItem>> GetProvisioningRequestsAsync(CancellationToken ct)
    {
        RequirePlatformAdmin();
        return await db.TenantProvisioningRequests.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(200)
            .Select(x => new PlatformProvisioningRequestItem(x.Id, x.DairyName, x.TenantCode, x.OwnerName,
                x.OwnerEmail, x.MobileNumber, x.Address, x.CreatedAtUtc, x.VerificationExpiresAtUtc, x.Status,
                x.EmailVerifiedAtUtc != null, x.MobileVerifiedAtUtc != null)).ToListAsync(ct);
    }

    public async Task ReviewProvisioningRequestAsync(ProvisioningReviewRequest request, CancellationToken ct)
    {
        var actor = RequireActor();
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            throw new InvalidOperationException("Enter a review reason of at least five characters.");
        var item = await db.TenantProvisioningRequests.SingleOrDefaultAsync(x => x.Id == request.RequestId, ct)
            ?? throw new InvalidOperationException("Dairy registration request not found.");
        if (item.Status != TenantProvisioningStatus.ReadyToProvision)
            throw new InvalidOperationException("Only a registration with both verified contacts and pending review can be decided.");
        if (item.EmailVerifiedAtUtc is null || item.MobileVerifiedAtUtc is null)
            throw new InvalidOperationException("Both owner contacts must be verified before platform review.");
        item.Status = request.Approve ? TenantProvisioningStatus.ApprovedToProvision : TenantProvisioningStatus.Rejected;
        item.ReviewedByUserId = actor; item.ReviewedAtUtc = DateTimeOffset.UtcNow; item.ReviewReason = request.Reason.Trim();
        db.TenantProvisioningHistories.Add(new TenantProvisioningHistory { ProvisioningRequestId = item.Id,
            Action = request.Approve ? "RegistrationApproved" : "RegistrationRejected", ActorUserId = actor,
            Details = item.ReviewReason });
        AddAudit(request.Approve ? "TenantRegistrationApproved" : "TenantRegistrationRejected",
            "TenantProvisioningRequest", item.Id.ToString(), item.ReviewReason);
        await db.SaveChangesAsync(ct);

        try
        {
            var subject = request.Approve ? "Your DairyFlow registration is approved" : "Update on your DairyFlow registration";
            var message = request.Approve
                ? $"Your dairy registration was approved. Finish owner setup here: /Saas/FinishSignup?id={item.Id}."
                : $"Your dairy registration was not approved. Reason: {item.ReviewReason}";
            await notifier.SendAsync(item.OwnerEmail, item.DairyName, subject, message, ct);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Net.Mail.SmtpException or IOException)
        {
            logger.LogWarning(ex, "Registration decision notification could not be sent for request {RequestId}.", item.Id);
        }
    }

    public async Task<SubscriptionPlanItem> SavePlanVersionAsync(PlanVersionUpsertRequest request, CancellationToken ct)
    {
        RequirePlatformAdmin();
        var code = request.PlanCode.Trim().ToUpperInvariant();
        if (!CommercialPlanCodes.Contains(code, StringComparer.Ordinal)) throw new InvalidOperationException("Only the approved Basic, Standard, and Premium plan categories can be configured.");
        if (request.MonthlyPrice <= 0 || request.YearlyPrice <= 0) throw new InvalidOperationException("Both monthly and yearly plan prices must be configured.");
        if (request.CurrencyCode.Trim().ToUpperInvariant() != "INR") throw new InvalidOperationException("The initial Indian checkout is configured in INR.");
        if (request.Features.Count == 0 || request.Limits.Count == 0) throw new InvalidOperationException("Configure at least one feature and one numeric limit before saving a plan version.");
        if (request.Features.Select(x => x.FeatureCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Features.Count
            || request.Limits.Select(x => x.LimitCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Limits.Count)
            throw new InvalidOperationException("Plan feature and limit codes must be unique within a version.");
        if (request.Features.Any(x => !System.Text.RegularExpressions.Regex.IsMatch(x.FeatureCode.Trim(), "^[A-Z][A-Z0-9_.-]{1,79}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            || request.Limits.Any(x => !System.Text.RegularExpressions.Regex.IsMatch(x.LimitCode.Trim(), "^[A-Z][A-Z0-9_.-]{1,79}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)))
            throw new InvalidOperationException("Feature and limit codes may contain only letters, numbers, dot, underscore and dash.");
        if (request.Limits.Any(x => x.LimitValue < 0)) throw new InvalidOperationException("Limits must be non-negative. Do not use negative values to mean unlimited.");
        var configuredLimits = request.Limits.Select(x => x.LimitCode.Trim().ToUpperInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingLimits = RequiredLimitCodes.Where(x => !configuredLimits.Contains(x)).ToArray();
        if (missingLimits.Length > 0) throw new InvalidOperationException($"Every plan must define these limits: {string.Join(", ", missingLimits)}.");
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(x => x.Code == code, ct)
            ?? throw new InvalidOperationException("The initial commercial plan category was not seeded.");
        var latest = await db.SubscriptionPlanVersions.Where(x => x.PlanId == plan.Id).MaxAsync(x => (int?)x.VersionNumber, ct) ?? 0;
        var effective = request.EffectiveFromUtc == default ? DateTimeOffset.UtcNow : request.EffectiveFromUtc.ToUniversalTime();
        var version = new SubscriptionPlanVersion { PlanId = plan.Id, VersionNumber = latest + 1,
            EffectiveFromUtc = effective, IsPublished = request.Publish, CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = RequireActor() };
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (latest > 0)
        {
            var prior = await db.SubscriptionPlanVersions.Where(x => x.PlanId == plan.Id && x.VersionNumber == latest).SingleAsync(ct);
            if (prior.EffectiveFromUtc >= effective) throw new InvalidOperationException("A new plan version must begin after the current version's effective start.");
            prior.EffectiveToUtc = effective;
        }
        db.SubscriptionPlanVersions.Add(version);
        db.SubscriptionPlanPrices.AddRange(
            new SubscriptionPlanPrice { PlanVersionId = version.Id, Interval = BillingInterval.Monthly, Amount = decimal.Round(request.MonthlyPrice, 2, MidpointRounding.AwayFromZero), CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(), EffectiveFromUtc = effective },
            new SubscriptionPlanPrice { PlanVersionId = version.Id, Interval = BillingInterval.Yearly, Amount = decimal.Round(request.YearlyPrice, 2, MidpointRounding.AwayFromZero), CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(), EffectiveFromUtc = effective });
        db.SubscriptionPlanFeatures.AddRange(request.Features.Select(x => new SubscriptionPlanFeature { PlanVersionId = version.Id, FeatureCode = x.FeatureCode.Trim().ToUpperInvariant(), IsEnabled = x.IsEnabled }));
        db.SubscriptionPlanLimits.AddRange(request.Limits.Select(x => new SubscriptionPlanLimit { PlanVersionId = version.Id, LimitCode = x.LimitCode.Trim().ToUpperInvariant(), LimitValue = x.LimitValue, Unit = string.IsNullOrWhiteSpace(x.Unit) ? "records" : x.Unit.Trim() }));
        plan.IsEnabled = true;
        AddAudit("PlanVersionCreated", "SubscriptionPlanVersion", version.Id.ToString(), $"plan={code}; version={version.VersionNumber}; published={version.IsPublished}.");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var priceMonth = decimal.Round(request.MonthlyPrice, 2, MidpointRounding.AwayFromZero);
        var priceYear = decimal.Round(request.YearlyPrice, 2, MidpointRounding.AwayFromZero);
        return new SubscriptionPlanItem(plan.Id, plan.Code, plan.DisplayName, plan.Description, version.VersionNumber, version.Id,
            priceMonth, priceYear, request.CurrencyCode.ToUpperInvariant(), request.Features.ToDictionary(x => x.FeatureCode, x => x.IsEnabled),
            request.Limits.ToDictionary(x => x.LimitCode, x => x.LimitValue), version.IsPublished);
    }

    public async Task<IReadOnlyList<PlatformTenantSubscriptionItem>> GetTenantsAsync(string? search, SubscriptionState? state,
        int page, int pageSize, CancellationToken ct)
    {
        RequirePlatformAdmin(); page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var tenants = db.Tenants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            tenants = tenants.Where(x => x.DairyName.Contains(term) || x.TenantCode.Contains(term) || x.OwnerName.Contains(term) || (x.Email != null && x.Email.Contains(term)));
        }
        var rows = await tenants.OrderBy(x => x.DairyName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<PlatformTenantSubscriptionItem>();
        foreach (var tenant in rows)
        {
            var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.TenantId == tenant.Id)
                .OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync(ct);
            var planCode = "UNASSIGNED";
            if (subscription is not null)
                planCode = await (from version in db.SubscriptionPlanVersions.AsNoTracking().Where(x => x.Id == subscription.PlanVersionId)
                                  join plan in db.SubscriptionPlans.AsNoTracking() on version.PlanId equals plan.Id
                                  select plan.Code).SingleOrDefaultAsync(ct) ?? "UNKNOWN";
            if (state is not null && subscription?.State != state) continue;
            result.Add(new PlatformTenantSubscriptionItem(tenant.Id, tenant.DairyName, tenant.TenantCode, tenant.Email ?? "",
                planCode, subscription?.State ?? SubscriptionState.Expired, subscription?.CurrentPeriodEndAtUtc,
                subscription?.GraceEndsAtUtc, subscription?.IsLegacyBillingExempt ?? true, tenant.CreatedAt));
        }
        return result;
    }

    public async Task<PlatformSaasOverview> GetOverviewAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
    {
        RequirePlatformAdmin();
        if (toUtc <= fromUtc || toUtc - fromUtc > TimeSpan.FromDays(370)) throw new ArgumentException("Choose a reporting period up to 370 days.");
        var subscriptions = await db.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var tenants = await db.Tenants.AsNoTracking().CountAsync(ct);
        var active = subscriptions.Where(x => x.State == SubscriptionState.Active && !x.IsLegacyBillingExempt).ToArray();
        var trial = subscriptions.Count(x => x.State == SubscriptionState.Trialing);
        var paying = active.Select(x => x.TenantId).Distinct().Count();
        var mrr = active.Sum(x => x.PriceSnapshot is null ? 0m : x.BillingInterval == BillingInterval.Yearly ? x.PriceSnapshot.Value / 12m : x.PriceSnapshot.Value);
        var captured = await db.SubscriptionPayments.IgnoreQueryFilters().AsNoTracking().Where(x => x.State == GatewayPaymentState.Captured
            && x.CapturedAtUtc >= fromUtc && x.CapturedAtUtc < toUtc).ToListAsync(ct);
        var refunded = await db.SubscriptionRefunds.IgnoreQueryFilters().AsNoTracking().Where(x => x.State == SubscriptionRefundState.Succeeded
            && x.CompletedAtUtc >= fromUtc && x.CompletedAtUtc < toUtc).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var collections = captured.Sum(x => x.Amount) - refunded;
        var failed = await db.SubscriptionPayments.IgnoreQueryFilters().CountAsync(x => x.State == GatewayPaymentState.Failed
            && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toUtc, ct);
        var cancellations = subscriptions.Count(x => x.State == SubscriptionState.Cancelled && x.CancelledAtUtc >= fromUtc && x.CancelledAtUtc < toUtc);
        var trials = await db.TenantTrials.IgnoreQueryFilters().AsNoTracking().Where(x => x.TrialEndAtUtc >= fromUtc && x.TrialEndAtUtc < toUtc).ToListAsync(ct);
        var conversion = trials.Count == 0 ? 0m : decimal.Round(100m * trials.Count(x => x.Converted) / trials.Count, 2, MidpointRounding.AwayFromZero);
        var cycles = await db.SubscriptionBillingCycles.IgnoreQueryFilters().AsNoTracking().Where(x => x.DueAtUtc >= fromUtc && x.DueAtUtc < toUtc).ToListAsync(ct);
        var renewalRate = cycles.Count == 0 ? 0m : decimal.Round(100m * cycles.Count(x => x.PaymentVerified) / cycles.Count, 2, MidpointRounding.AwayFromZero);
        var initialPaying = subscriptions.Where(x => !x.IsLegacyBillingExempt && x.State == SubscriptionState.Active
            && x.StartedAtUtc < fromUtc && (x.CancelledAtUtc == null || x.CancelledAtUtc >= fromUtc)).Select(x => x.TenantId).Distinct().Count();
        var churn = initialPaying == 0 ? 0m : decimal.Round(100m * cancellations / initialPaying, 2, MidpointRounding.AwayFromZero);
        var revenueByPlan = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var payment in captured)
        {
            var subscription = subscriptions.FirstOrDefault(x => x.Id == payment.SubscriptionId);
            var code = subscription is null ? "UNKNOWN" : await (from version in db.SubscriptionPlanVersions.AsNoTracking().Where(x => x.Id == subscription.PlanVersionId)
                join plan in db.SubscriptionPlans.AsNoTracking() on version.PlanId equals plan.Id select plan.Code).SingleOrDefaultAsync(ct) ?? "UNKNOWN";
            revenueByPlan[code] = revenueByPlan.GetValueOrDefault(code) + payment.Amount;
        }
        return new PlatformSaasOverview(tenants, active.Length, trial, paying, decimal.Round(mrr, 2), decimal.Round(mrr * 12m, 2),
            decimal.Round(collections, 2), failed, cancellations, conversion, renewalRate, churn, revenueByPlan, DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<PlatformAuditItem>> GetAuditAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct)
    {
        RequirePlatformAdmin(); page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        return await db.SaasAuditLogs.AsNoTracking().Where(x => tenantId == null || x.TenantId == tenantId)
            .OrderByDescending(x => x.OccurredAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new PlatformAuditItem(x.Id, x.TenantId, x.ActorUserId, x.Action, x.EntityType, x.EntityId, x.Reason, x.OccurredAtUtc)).ToListAsync(ct);
    }

    public async Task ExtendTrialAsync(TrialExtensionRequest request, CancellationToken ct)
    {
        var actor = RequireActor();
        var trial = await db.TenantTrials.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == request.TrialId, ct)
            ?? throw new InvalidOperationException("Trial not found.");
        if (trial.Converted) throw new InvalidOperationException("A converted trial cannot be extended.");
        using var scope = writeScope.EnterTenant(trial.TenantId);
        var previous = trial.TrialEndAtUtc; trial.TrialEndAtUtc = previous.AddDays(request.AdditionalDays);
        var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == trial.TenantId && x.TenantTrialId == trial.Id, ct);
        if (subscription?.State is SubscriptionState.Trialing or SubscriptionState.Expired)
        {
            subscription.State = SubscriptionState.Trialing; subscription.CurrentPeriodEndAtUtc = trial.TrialEndAtUtc;
            subscription.NextBillingAtUtc = trial.TrialEndAtUtc;
        }
        db.TrialExtensionHistories.Add(new TrialExtensionHistory { TenantId = trial.TenantId, TenantTrialId = trial.Id,
            PreviousEndAtUtc = previous, NewEndAtUtc = trial.TrialEndAtUtc, Reason = request.Reason.Trim(), ApprovedByUserId = actor });
        AddAudit("TrialExtended", "TenantTrial", trial.Id.ToString(), request.Reason);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetTemporaryEntitlementOverrideAsync(Guid tenantId, TenantEntitlementOverrideRequest request, CancellationToken ct)
    {
        var actor = RequireActor();
        if (request.EffectiveToUtc <= DateTimeOffset.UtcNow || request.EffectiveToUtc > DateTimeOffset.UtcNow.AddDays(90))
            throw new InvalidOperationException("A temporary entitlement override must expire within the next 90 days.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            throw new InvalidOperationException("Enter an audit reason of at least five characters.");
        if (request.Features is null || request.Limits is null || (request.Features.Count == 0 && request.Limits.Count == 0))
            throw new InvalidOperationException("At least one feature or limit must be changed in a temporary override.");
        if (request.Features.Select(x => x.FeatureCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Features.Count
            || request.Limits.Select(x => x.LimitCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Limits.Count)
            throw new InvalidOperationException("Feature and limit codes must be unique within the override.");
        if (request.Features.Any(x => !System.Text.RegularExpressions.Regex.IsMatch(x.FeatureCode.Trim(), "^[A-Z][A-Z0-9_.-]{1,79}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            || request.Limits.Any(x => !System.Text.RegularExpressions.Regex.IsMatch(x.LimitCode.Trim(), "^[A-Z][A-Z0-9_.-]{1,79}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)
                || x.LimitValue < 0))
            throw new InvalidOperationException("Override codes must use valid feature/limit names and non-negative limits.");

        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, ct)
            ?? throw new InvalidOperationException("Tenant not found.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var snapshots = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().Where(x => x.TenantId == tenantId).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var active = snapshots.Where(x => x.EffectiveFromUtc <= now && (x.EffectiveToUtc is null || x.EffectiveToUtc > now))
            .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault()
            ?? throw new InvalidOperationException("The tenant has no active entitlement snapshot to override.");
        var features = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, bool>>(active.FeatureSnapshotJson)
            ?? new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var limits = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, long>>(active.LimitSnapshotJson)
            ?? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var feature in request.Features) features[feature.FeatureCode.Trim().ToUpperInvariant()] = feature.IsEnabled;
        foreach (var limit in request.Limits) limits[limit.LimitCode.Trim().ToUpperInvariant()] = limit.LimitValue;
        foreach (var required in RequiredLimitCodes)
            if (!limits.ContainsKey(required)) throw new InvalidOperationException($"The override is missing the required {required} limit.");

        var restoreAt = request.EffectiveToUtc.ToUniversalTime();
        active.EffectiveToUtc = now;
        db.TenantEntitlementSnapshots.Add(new TenantEntitlementSnapshot
        {
            TenantId = tenantId, SubscriptionId = active.SubscriptionId, PlanVersionId = active.PlanVersionId,
            FeatureSnapshotJson = System.Text.Json.JsonSerializer.Serialize(features),
            LimitSnapshotJson = System.Text.Json.JsonSerializer.Serialize(limits), EffectiveFromUtc = now,
            EffectiveToUtc = restoreAt, Source = "AuthorizedTemporaryOverride", OverrideReason = request.Reason.Trim(),
            CreatedByUserId = actor, CreatedAtUtc = now
        });
        db.TenantEntitlementSnapshots.Add(new TenantEntitlementSnapshot
        {
            TenantId = tenantId, SubscriptionId = active.SubscriptionId, PlanVersionId = active.PlanVersionId,
            FeatureSnapshotJson = active.FeatureSnapshotJson, LimitSnapshotJson = active.LimitSnapshotJson,
            EffectiveFromUtc = restoreAt, Source = "TemporaryOverrideRestore", OverrideReason = request.Reason.Trim(),
            CreatedByUserId = actor, CreatedAtUtc = now
        });
        AddAudit("TemporaryEntitlementOverrideCreated", "TenantEntitlementSnapshot", tenantId.ToString(),
            $"Expires {restoreAt:O}. {request.Reason.Trim()}", tenantId);
        tenant.SubscriptionEnforcementEnabled = true;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<Guid> RequestRefundAsync(RefundRequest request, CancellationToken ct)
    {
        var actor = RequireActor();
        var existing = await db.SubscriptionRefunds.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) return existing.Id;
        var payment = await db.SubscriptionPayments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == request.PaymentId, ct)
            ?? throw new InvalidOperationException("Payment not found.");
        if (payment.State != GatewayPaymentState.Captured || string.IsNullOrWhiteSpace(payment.GatewayPaymentId)) throw new InvalidOperationException("Only a captured payment can be refunded.");
        var reserved = await db.SubscriptionRefunds.IgnoreQueryFilters().Where(x => x.SubscriptionPaymentId == payment.Id
            && (x.State == SubscriptionRefundState.Requested || x.State == SubscriptionRefundState.Pending || x.State == SubscriptionRefundState.Succeeded)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (request.Amount <= 0 || request.Amount > payment.Amount - reserved) throw new InvalidOperationException("Refund amount exceeds the remaining captured balance.");
        var refund = new SubscriptionRefund { TenantId = payment.TenantId, SubscriptionPaymentId = payment.Id,
            IdempotencyKey = request.IdempotencyKey.Trim(), Amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            Reason = request.Reason.Trim(), State = SubscriptionRefundState.Requested, RequestedByUserId = actor };
        db.SubscriptionRefunds.Add(refund);
        AddAudit("RefundRequested", "SubscriptionRefund", refund.Id.ToString(), refund.Reason, payment.TenantId);
        await db.SaveChangesAsync(ct);
        return refund.Id;
    }

    public async Task ApproveRefundAsync(Guid refundId, CancellationToken ct)
    {
        var actor = RequireActor();
        var refund = await db.SubscriptionRefunds.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == refundId, ct)
            ?? throw new InvalidOperationException("Refund request not found.");
        if (refund.RequestedByUserId == actor) throw new UnauthorizedAccessException("A different platform administrator must approve this refund.");
        if (refund.State != SubscriptionRefundState.Requested) throw new InvalidOperationException("This refund is no longer awaiting approval.");
        var payment = await db.SubscriptionPayments.IgnoreQueryFilters().SingleAsync(x => x.Id == refund.SubscriptionPaymentId && x.TenantId == refund.TenantId, ct);
        if (payment.State != GatewayPaymentState.Captured || payment.GatewayPaymentId is null) throw new InvalidOperationException("The payment is not refundable in its current state.");
        refund.ApprovedByUserId = actor; refund.State = SubscriptionRefundState.Pending;
        db.PaymentReconciliationRecords.Add(new PaymentReconciliationRecord { Gateway = gateway.Name,
            ReconciliationKey = $"refund:{refund.Id:N}", TenantId = refund.TenantId, GatewayPaymentId = payment.GatewayPaymentId,
            Result = "RefundRequested", Details = $"Refund amount {refund.Amount:0.00} {payment.CurrencyCode}.", ActorUserId = actor });
        AddAudit("RefundApproved", "SubscriptionRefund", refund.Id.ToString(), refund.Reason, refund.TenantId);
        await db.SaveChangesAsync(ct);
        var gatewayRefundId = await gateway.CreateRefundAsync(payment.GatewayPaymentId, refund.Amount, refund.Id.ToString("N"), ct);
        refund.GatewayRefundId = gatewayRefundId;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PlatformAdjustmentItem>> GetAdjustmentsAsync(Guid? tenantId, CancellationToken ct)
    {
        RequirePlatformAdmin();
        var query = from adjustment in db.SubscriptionAdjustments.IgnoreQueryFilters().AsNoTracking()
                    join tenant in db.Tenants.AsNoTracking() on adjustment.TenantId equals tenant.Id
                    where tenantId == null || adjustment.TenantId == tenantId.Value
                    orderby adjustment.RequestedAtUtc descending
                    select new PlatformAdjustmentItem(adjustment.Id, adjustment.TenantId, tenant.DairyName,
                        adjustment.Type, adjustment.State, adjustment.Amount, adjustment.CurrencyCode, adjustment.Reason,
                        adjustment.RequestedByUserId, adjustment.ReviewedByUserId, adjustment.RequestedAtUtc,
                        adjustment.AppliedAtUtc, adjustment.AppliedInvoiceId);
        return await query.Take(200).ToListAsync(ct);
    }

    public async Task<Guid> RequestAdjustmentAsync(PlatformAdjustmentRequest request, CancellationToken ct)
    {
        var actor = RequireActor();
        var key = request.IdempotencyKey.Trim();
        if (key.Length < 16 || key.Length > 100) throw new InvalidOperationException("Adjustment idempotency keys must contain 16 to 100 characters.");
        if (request.Amount <= 0 || string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            throw new InvalidOperationException("Enter a positive adjustment amount and an audit reason of at least five characters.");
        var duplicate = await db.SubscriptionAdjustments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == request.TenantId
            && x.IdempotencyKey == key, ct);
        if (duplicate is not null) return duplicate.Id;
        _ = await db.Tenants.SingleOrDefaultAsync(x => x.Id == request.TenantId, ct)
            ?? throw new InvalidOperationException("Tenant not found.");
        var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId)
            .OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("The tenant does not have a subscription record.");
        if (subscription.IsLegacyBillingExempt || subscription.State == SubscriptionState.Trialing)
            throw new InvalidOperationException("Trial and billing-exempt tenants cannot receive commercial invoice adjustments.");
        var adjustment = new SubscriptionAdjustment { TenantId = request.TenantId, SubscriptionId = subscription.Id,
            IdempotencyKey = key, Type = request.Type, Amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            CurrencyCode = subscription.CurrencyCode, Reason = request.Reason.Trim(), RequestedByUserId = actor };
        db.SubscriptionAdjustments.Add(adjustment);
        AddAudit("SubscriptionAdjustmentRequested", "SubscriptionAdjustment", adjustment.Id.ToString(), adjustment.Reason, request.TenantId);
        await db.SaveChangesAsync(ct);
        return adjustment.Id;
    }

    public async Task ReviewAdjustmentAsync(PlatformAdjustmentReviewRequest request, CancellationToken ct)
    {
        var actor = RequireActor();
        var adjustment = await db.SubscriptionAdjustments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == request.AdjustmentId, ct)
            ?? throw new InvalidOperationException("Subscription adjustment not found.");
        if (adjustment.RequestedByUserId == actor)
            throw new UnauthorizedAccessException("A different platform administrator must review this financial adjustment.");
        if (adjustment.State != SubscriptionAdjustmentState.Requested)
            throw new InvalidOperationException("This adjustment has already been reviewed.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            throw new InvalidOperationException("Enter a review reason of at least five characters.");
        adjustment.ReviewedByUserId = actor; adjustment.ReviewReason = request.Reason.Trim();
        adjustment.ReviewedAtUtc = DateTimeOffset.UtcNow;
        adjustment.State = request.Approve ? SubscriptionAdjustmentState.Approved : SubscriptionAdjustmentState.Rejected;
        AddAudit(request.Approve ? "SubscriptionAdjustmentApproved" : "SubscriptionAdjustmentRejected",
            "SubscriptionAdjustment", adjustment.Id.ToString(), request.Reason.Trim(), adjustment.TenantId);
        await db.SaveChangesAsync(ct);
    }

    public async Task CreateCouponAsync(CreateCouponRequest request, CancellationToken ct)
    {
        var actor = RequireActor(); var code = request.Code.Trim().ToUpperInvariant();
        if (request.DiscountType == CouponDiscountType.Percentage && request.DiscountValue > 100m) throw new InvalidOperationException("Percentage discounts cannot exceed 100%.");
        if (request.EndsAtUtc is not null && request.EndsAtUtc <= request.StartsAtUtc) throw new InvalidOperationException("Coupon end time must be later than start time.");
        var coupon = new SubscriptionCoupon { Code = code, DiscountType = request.DiscountType,
            DiscountValue = decimal.Round(request.DiscountValue, 2, MidpointRounding.AwayFromZero),
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(), StartsAtUtc = request.StartsAtUtc.ToUniversalTime(),
            EndsAtUtc = request.EndsAtUtc?.ToUniversalTime(), MaxRedemptions = request.MaxRedemptions, IsEnabled = true, CreatedByUserId = actor };
        db.SubscriptionCoupons.Add(coupon); AddAudit("CouponCreated", "SubscriptionCoupon", coupon.Id.ToString(), $"Coupon {code} created.");
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveTaxConfigurationAsync(SaasTaxConfigurationInput request, CancellationToken ct)
    {
        var actor = RequireActor();
        var taxCode = request.TaxCode.Trim().ToUpperInvariant(); var component = request.ComponentCode.Trim().ToUpperInvariant();
        var effective = request.EffectiveFromUtc.ToUniversalTime();
        if (request.EffectiveToUtc is not null && request.EffectiveToUtc <= effective) throw new InvalidOperationException("Tax end time must be after its effective start.");
        if (request.RatePercent is < 0 or > 100) throw new InvalidOperationException("Tax rate must be between 0 and 100 percent.");
        if (await db.SaasTaxConfigurations.AnyAsync(x => x.TaxCode == taxCode && x.ComponentCode == component && x.EffectiveFromUtc == effective, ct))
            throw new InvalidOperationException("A tax component already exists for this code and effective time.");
        db.SaasTaxConfigurations.Add(new SaasTaxConfiguration { TaxCode = taxCode, ComponentCode = component,
            RatePercent = request.RatePercent, EffectiveFromUtc = effective, EffectiveToUtc = request.EffectiveToUtc?.ToUniversalTime(),
            IsEnabled = true, LegalReference = string.IsNullOrWhiteSpace(request.LegalReference) ? null : request.LegalReference.Trim() });
        AddAudit("SaasTaxConfigurationCreated", "SaasTaxConfiguration", taxCode + ":" + component, $"Entered by {actor}; legalReference={request.LegalReference}");
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveSettingsAsync(SaasPlatformSettingsInput request, CancellationToken ct)
    {
        var actor = RequireActor(); var settings = await db.SaasPlatformSettings.SingleAsync(x => x.Id == 1, ct);
        settings.SellerName = request.SellerName.Trim(); settings.SellerTaxRegistration = Clean(request.SellerTaxRegistration);
        settings.SellerAddress = Clean(request.SellerAddress); settings.SellerState = Clean(request.SellerState);
        settings.TaxCode = Clean(request.TaxCode)?.ToUpperInvariant(); settings.UpdatedAtUtc = DateTimeOffset.UtcNow; settings.UpdatedByUserId = actor;
        AddAudit("SaasBillingProfileUpdated", "SaasPlatformSettings", "1", "Seller and tax profile configuration updated.");
        await db.SaveChangesAsync(ct);
    }

    public async Task SetRegistrationAsync(bool enabled, CancellationToken ct)
    {
        var actor = RequireActor();
        if (enabled)
        {
            var basic = await GetPublishedPlanReadyAsync("BASIC", ct);
            if (!basic) throw new InvalidOperationException("Publish Basic with monthly/yearly pricing, features, and limits before opening registration.");
            if (string.IsNullOrWhiteSpace((await db.SaasPlatformSettings.SingleAsync(x => x.Id == 1, ct)).SellerName))
                throw new InvalidOperationException("Configure the SaaS seller billing profile before opening registration.");
        }
        var settings = await db.SaasPlatformSettings.SingleAsync(x => x.Id == 1, ct);
        settings.RegistrationEnabled = enabled; settings.UpdatedAtUtc = DateTimeOffset.UtcNow; settings.UpdatedByUserId = actor;
        AddAudit(enabled ? "TenantRegistrationEnabled" : "TenantRegistrationDisabled", "SaasPlatformSettings", "1", "Registration availability changed.");
        await db.SaveChangesAsync(ct);
    }

    public async Task SetCheckoutAsync(bool enabled, CancellationToken ct)
    {
        var actor = RequireActor();
        if (enabled)
        {
            foreach (var code in CommercialPlanCodes)
                if (!await GetPublishedPlanReadyAsync(code, ct))
                    throw new InvalidOperationException($"Publish and configure {code} with monthly/yearly prices, features and all required limits before enabling checkout.");
            var settings = await db.SaasPlatformSettings.SingleAsync(x => x.Id == 1, ct);
            if (string.IsNullOrWhiteSpace(settings.SellerName)) throw new InvalidOperationException("Configure the seller billing profile first.");
            _ = gateway.PublicKeyId; // Fails closed unless provider credentials are configured.
        }
        var row = await db.SaasPlatformSettings.SingleAsync(x => x.Id == 1, ct);
        row.CheckoutEnabled = enabled; row.UpdatedAtUtc = DateTimeOffset.UtcNow; row.UpdatedByUserId = actor;
        AddAudit(enabled ? "CheckoutEnabled" : "CheckoutDisabled", "SaasPlatformSettings", "1", "Gateway checkout availability changed.");
        await db.SaveChangesAsync(ct);
    }

    public async Task AssignLegacyPlanAsync(Guid tenantId, Guid planVersionId, BillingInterval interval, CancellationToken ct)
    {
        var actor = RequireActor();
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, ct) ?? throw new InvalidOperationException("Tenant not found.");
        var version = await db.SubscriptionPlanVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == planVersionId && x.IsPublished, ct)
            ?? throw new InvalidOperationException("A published plan version is required.");
        var existing = await db.TenantSubscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && (x.State == SubscriptionState.Trialing || x.State == SubscriptionState.Active || x.State == SubscriptionState.PastDue || x.State == SubscriptionState.GracePeriod || x.State == SubscriptionState.Suspended), ct);
        using var scope = writeScope.EnterTenant(tenantId);
        if (existing is null)
        {
            existing = new TenantSubscription { TenantId = tenantId, PlanVersionId = version.Id, State = SubscriptionState.Active,
                BillingInterval = interval, CurrencyCode = "INR", StartedAtUtc = DateTimeOffset.UtcNow, IsLegacyBillingExempt = true };
            db.TenantSubscriptions.Add(existing);
        }
        else
        {
            existing.PlanVersionId = version.Id; existing.State = SubscriptionState.Active; existing.BillingInterval = interval;
            existing.CurrencyCode = "INR"; existing.PriceSnapshot = null; existing.IsLegacyBillingExempt = true;
            existing.CurrentPeriodStartAtUtc = null; existing.CurrentPeriodEndAtUtc = null; existing.NextBillingAtUtc = null;
            existing.GraceEndsAtUtc = null; existing.SuspendedAtUtc = null;
        }
        tenant.SubscriptionEnforcementEnabled = true; tenant.IsActive = true;
        var previous = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.EffectiveToUtc == null).ToListAsync(ct);
        foreach (var row in previous) row.EffectiveToUtc = DateTimeOffset.UtcNow;
        var snapshot = await CreateSnapshotAsync(tenantId, existing.Id, version.Id, DateTimeOffset.UtcNow, actor, "LegacyTransition", ct);
        db.TenantEntitlementSnapshots.Add(snapshot);
        AddAudit("LegacyPlanAssigned", "TenantSubscription", existing.Id.ToString(), "Audited existing-tenant transition; no charge initiated.", tenantId);
        await db.SaveChangesAsync(ct);
    }

    public async Task ProcessLifecycleAsync(CancellationToken ct)
    {
        using var platformScope = writeScope.EnterPlatformOperation();
        var now = DateTimeOffset.UtcNow;
        var notices = new List<(string Email, string DairyName, string Subject, string Message)>();
        var settings = await db.SaasPlatformSettings.AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        var trialReminders = await db.TenantTrials.IgnoreQueryFilters().Where(x => !x.Converted
            && x.TrialEndAtUtc > now && x.TrialEndAtUtc <= now.AddDays(3)
            && (x.LastReminderAtUtc == null || x.LastReminderAtUtc <= now.AddHours(-24))).ToListAsync(ct);
        foreach (var trial in trialReminders)
        {
            trial.LastReminderAtUtc = now;
            var dairy = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == trial.TenantId)
                .Select(x => new { x.DairyName, x.Email }).SingleOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(dairy?.Email))
                notices.Add((dairy.Email, dairy.DairyName, "Your DairyFlow trial is ending soon",
                    $"Your 14-day trial ends on {trial.TrialEndAtUtc:yyyy-MM-dd HH:mm} UTC. Choose a subscription plan before then to keep making updates."));
        }
        var renewalReminders = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.State == SubscriptionState.Active
            && !x.IsLegacyBillingExempt && x.NextBillingAtUtc != null && x.NextBillingAtUtc > now
            && x.NextBillingAtUtc <= now.AddDays(3)
            && (x.LastRenewalReminderAtUtc == null || x.LastRenewalReminderAtUtc <= now.AddHours(-24))).ToListAsync(ct);
        foreach (var subscription in renewalReminders)
        {
            subscription.LastRenewalReminderAtUtc = now;
            var dairy = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == subscription.TenantId)
                .Select(x => new { x.DairyName, x.Email }).SingleOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(dairy?.Email))
                notices.Add((dairy.Email, dairy.DairyName, "DairyFlow subscription renewal is coming up",
                    $"Your subscription renews on {subscription.NextBillingAtUtc:yyyy-MM-dd HH:mm} UTC. Open billing to review the plan and complete payment."));
        }
        var trials = await db.TenantTrials.IgnoreQueryFilters().Where(x => x.TrialEndAtUtc <= now && !x.Converted).ToListAsync(ct);
        foreach (var trial in trials)
        {
            var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantTrialId == trial.Id && x.TenantId == trial.TenantId, ct);
            if (subscription?.State == SubscriptionState.Trialing)
            {
                subscription.State = SubscriptionState.Expired; subscription.CurrentPeriodEndAtUtc = trial.TrialEndAtUtc;
                subscription.NextBillingAtUtc = null;
                AddAudit("TrialExpired", "TenantSubscription", subscription.Id.ToString(), "The 14-day trial ended without verified payment.", trial.TenantId);
                var dairy = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == trial.TenantId)
                    .Select(x => new { x.DairyName, x.Email }).SingleOrDefaultAsync(ct);
                if (!string.IsNullOrWhiteSpace(dairy?.Email))
                    notices.Add((dairy.Email, dairy.DairyName, "Your DairyFlow trial has ended",
                        "Your data is preserved and you can still open billing to choose a paid plan. The dairy workspace is now read-only."));
            }
        }
        var activeSubscriptions = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.State == SubscriptionState.Active
            && !x.IsLegacyBillingExempt && x.NextBillingAtUtc <= now).ToListAsync(ct);
        foreach (var subscription in activeSubscriptions)
        {
            if (subscription.CancelAtPeriodEnd && subscription.CurrentPeriodEndAtUtc <= now)
            {
                subscription.State = SubscriptionState.Cancelled; subscription.CancelledAtUtc = now; subscription.NextBillingAtUtc = null;
                AddAudit("SubscriptionCancelledAtPeriodEnd", "TenantSubscription", subscription.Id.ToString(), "Scheduled cancellation took effect.", subscription.TenantId);
                continue;
            }
            subscription.State = SubscriptionState.PastDue;
            subscription.GraceEndsAtUtc = (subscription.CurrentPeriodEndAtUtc ?? now).AddDays(settings.GracePeriodDays);
            AddAudit("SubscriptionPastDue", "TenantSubscription", subscription.Id.ToString(), "Renewal was not verified by the due date; grace period started.", subscription.TenantId);
            var dairy = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == subscription.TenantId)
                .Select(x => new { x.DairyName, x.Email }).SingleOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(dairy?.Email))
                notices.Add((dairy.Email, dairy.DairyName, "DairyFlow payment is overdue",
                    $"Your subscription payment is not verified. A {settings.GracePeriodDays}-day grace period ends on {subscription.GraceEndsAtUtc:yyyy-MM-dd HH:mm} UTC. Billing remains available during this time."));
        }
        var pastDue = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.State == SubscriptionState.PastDue).ToListAsync(ct);
        foreach (var subscription in pastDue) subscription.State = SubscriptionState.GracePeriod;
        var graceExpired = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.State == SubscriptionState.GracePeriod
            && x.GraceEndsAtUtc <= now).ToListAsync(ct);
        foreach (var subscription in graceExpired)
        {
            subscription.State = SubscriptionState.Suspended; subscription.SuspendedAtUtc = now;
            AddAudit("SubscriptionSuspended", "TenantSubscription", subscription.Id.ToString(), "Seven-day grace period expired; tenant is read-only.", subscription.TenantId);
            var dairy = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == subscription.TenantId)
                .Select(x => new { x.DairyName, x.Email }).SingleOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(dairy?.Email))
                notices.Add((dairy.Email, dairy.DairyName, "DairyFlow workspace is read-only",
                    "The grace period ended without a verified renewal. Your historical data is preserved. Renew from the billing page to restore operational updates."));
        }
        var planChanges = await db.TenantSubscriptions.IgnoreQueryFilters().Where(x => x.State == SubscriptionState.Active
            && x.PendingPlanVersionId != null && x.PendingChangeEffectiveAtUtc <= now).ToListAsync(ct);
        foreach (var subscription in planChanges)
        {
            var versionId = subscription.PendingPlanVersionId!.Value;
            var interval = subscription.PendingBillingInterval ?? subscription.BillingInterval ?? BillingInterval.Monthly;
            var price = await db.SubscriptionPlanPrices.AsNoTracking().Where(x => x.PlanVersionId == versionId && x.Interval == interval
                && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now)).OrderByDescending(x => x.EffectiveFromUtc).Select(x => (decimal?)x.Amount).FirstOrDefaultAsync(ct);
            if (price is null) continue;
            var previous = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().Where(x => x.TenantId == subscription.TenantId && x.SubscriptionId == subscription.Id && x.EffectiveToUtc == null).ToListAsync(ct);
            foreach (var row in previous) row.EffectiveToUtc = now;
            subscription.PlanVersionId = versionId; subscription.BillingInterval = interval; subscription.PriceSnapshot = price;
            subscription.CurrentPeriodStartAtUtc = now; subscription.CurrentPeriodEndAtUtc = AddInterval(now, interval); subscription.NextBillingAtUtc = subscription.CurrentPeriodEndAtUtc;
            subscription.PendingPlanVersionId = null; subscription.PendingBillingInterval = null; subscription.PendingChangeEffectiveAtUtc = null;
            db.TenantEntitlementSnapshots.Add(await CreateSnapshotAsync(subscription.TenantId, subscription.Id, versionId, now, "System", "ScheduledChange", ct));
            AddAudit("ScheduledPlanChangeApplied", "TenantSubscription", subscription.Id.ToString(), "Effective-dated plan change applied.", subscription.TenantId);
        }
        await db.SaveChangesAsync(ct);
        foreach (var notice in notices)
        {
            try { await notifier.SendAsync(notice.Email, notice.DairyName, notice.Subject, notice.Message, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { logger.LogWarning(ex, "SaaS notice delivery failed for a tenant; lifecycle state remains recorded."); }
        }
    }

    private async Task<bool> GetPublishedPlanReadyAsync(string code, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var version = await (from p in db.SubscriptionPlans.AsNoTracking().Where(x => x.Code == code && x.IsEnabled)
            join v in db.SubscriptionPlanVersions.AsNoTracking() on p.Id equals v.PlanId
            where v.IsPublished && v.EffectiveFromUtc <= now && (v.EffectiveToUtc == null || v.EffectiveToUtc > now)
            orderby v.VersionNumber descending select v).FirstOrDefaultAsync(ct);
        if (version is null) return false;
        var hasMonthly = await db.SubscriptionPlanPrices.AnyAsync(x => x.PlanVersionId == version.Id
            && x.Interval == BillingInterval.Monthly && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now), ct);
        var hasYearly = await db.SubscriptionPlanPrices.AnyAsync(x => x.PlanVersionId == version.Id
            && x.Interval == BillingInterval.Yearly && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now), ct);
        var configuredLimits = await db.SubscriptionPlanLimits.Where(x => x.PlanVersionId == version.Id)
            .Select(x => x.LimitCode).ToListAsync(ct);
        return hasMonthly && hasYearly && await db.SubscriptionPlanFeatures.AnyAsync(x => x.PlanVersionId == version.Id, ct)
            && RequiredLimitCodes.All(configuredLimits.Contains);
    }

    private async Task<TenantEntitlementSnapshot> CreateSnapshotAsync(Guid tenantId, Guid subscriptionId, Guid versionId,
        DateTimeOffset effectiveAt, string actor, string source, CancellationToken ct)
    {
        var features = await db.SubscriptionPlanFeatures.AsNoTracking().Where(x => x.PlanVersionId == versionId).ToDictionaryAsync(x => x.FeatureCode, x => x.IsEnabled, StringComparer.OrdinalIgnoreCase, ct);
        var limits = await db.SubscriptionPlanLimits.AsNoTracking().Where(x => x.PlanVersionId == versionId).ToDictionaryAsync(x => x.LimitCode, x => x.LimitValue, StringComparer.OrdinalIgnoreCase, ct);
        return new TenantEntitlementSnapshot { TenantId = tenantId, SubscriptionId = subscriptionId, PlanVersionId = versionId,
            FeatureSnapshotJson = JsonSerializer.Serialize(features, JsonOptions), LimitSnapshotJson = JsonSerializer.Serialize(limits, JsonOptions),
            EffectiveFromUtc = effectiveAt, Source = source, CreatedByUserId = actor, CreatedAtUtc = effectiveAt };
    }

    private async Task<bool> HasPlatformPlanAsync(string code, CancellationToken ct) => await GetPublishedPlanReadyAsync(code, ct);
    private void RequirePlatformAdmin()
    {
        if (!tenantContext.IsPlatformAdmin) throw new UnauthorizedAccessException("Platform administrator access is required.");
    }
    private string RequireActor() => tenantContext.IsPlatformAdmin && !string.IsNullOrWhiteSpace(tenantContext.UserId)
        ? tenantContext.UserId! : throw new UnauthorizedAccessException("An authenticated platform administrator is required.");
    private void AddAudit(string action, string entity, string? id, string? reason, Guid? tenantId = null)
        => db.SaasAuditLogs.Add(new SaasAuditLog { ActorUserId = tenantContext.UserId ?? "System", Action = action,
            EntityType = entity, EntityId = id, Reason = reason, TenantId = tenantId, OccurredAtUtc = DateTimeOffset.UtcNow });
    private static DateTimeOffset AddInterval(DateTimeOffset at, BillingInterval interval) => interval == BillingInterval.Monthly ? at.AddMonths(1) : at.AddYears(1);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
