using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class SaasBillingFeatureTests
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task SaaS_plan_categories_and_trial_defaults_are_seeded_without_prices()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var plans = fixture.Db.SubscriptionPlans.OrderBy(x => x.DisplayOrder).ToArray();
        Assert.Equal(["BASIC", "STANDARD", "PREMIUM"], plans.Select(x => x.Code));
        Assert.Empty(fixture.Db.SubscriptionPlanPrices);
        var settings = fixture.Db.SaasPlatformSettings.Single(x => x.Id == 1);
        Assert.Equal(14, settings.TrialDays);
        Assert.Equal(7, settings.GracePeriodDays);
        Assert.False(settings.RegistrationEnabled);
        Assert.False(settings.CheckoutEnabled);
    }

    [Fact]
    public void Razorpay_webhook_accepts_a_valid_raw_body_signature_and_rejects_tampering()
    {
        const string secret = "webhook-test-secret";
        const string body = "{\"event\":\"payment.captured\",\"payload\":{\"payment\":{\"entity\":{\"id\":\"pay_01\",\"order_id\":\"order_01\",\"amount\":12500,\"currency\":\"INR\"}}}}";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Payments:Razorpay:WebhookSecret"] = secret }).Build();
        var gateway = new RazorpayPaymentGateway(new HttpClient(), config);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

        var verified = gateway.VerifyWebhook(body, signature, "evt_001");

        Assert.Equal("payment.captured", verified.EventType);
        Assert.Equal("order_01", verified.OrderId);
        Assert.Equal("pay_01", verified.PaymentId);
        Assert.Equal(12500, verified.AmountMinor);
        Assert.Equal("INR", verified.CurrencyCode);
        Assert.Throws<UnauthorizedAccessException>(() => gateway.VerifyWebhook(body + " ", signature, "evt_001"));
        Assert.Throws<UnauthorizedAccessException>(() => gateway.VerifyWebhook(body, signature, null));
    }

    [Fact]
    public async Task Suspended_tenants_cannot_bypass_read_only_mode_with_direct_API_writes()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.Tenant.SubscriptionEnforcementEnabled = true;
        await fixture.Db.SaveChangesAsync(Ct);
        var middleware = new SaasAccessMiddleware(_ => Task.CompletedTask);
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, fixture.TenantContext.UserId!)], "Test"));
        context.Request.Path = "/api/v1/farmers";
        context.Request.Method = HttpMethods.Post;

        await middleware.InvokeAsync(context, fixture.TenantContext, fixture.Db);

        Assert.Equal(StatusCodes.Status423Locked, context.Response.StatusCode);
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Request.Method = HttpMethods.Get;
        var reachedNext = false;
        var readMiddleware = new SaasAccessMiddleware(_ => { reachedNext = true; return Task.CompletedTask; });
        await readMiddleware.InvokeAsync(context, fixture.TenantContext, fixture.Db);
        Assert.True(reachedNext);
    }

    [Fact]
    public async Task Farmer_plan_limit_is_enforced_when_records_are_saved()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.Tenant.SubscriptionEnforcementEnabled = true;
        var plan = fixture.Db.SubscriptionPlans.Single(x => x.Code == "BASIC");
        var now = DateTimeOffset.UtcNow;
        var version = new SubscriptionPlanVersion { PlanId = plan.Id, VersionNumber = 1, EffectiveFromUtc = now,
            IsPublished = true, CreatedAtUtc = now, CreatedByUserId = fixture.TenantContext.UserId! };
        var subscription = new TenantSubscription { TenantId = fixture.Tenant.Id, PlanVersionId = version.Id,
            State = SubscriptionState.Active, StartedAtUtc = now, CurrencyCode = "INR" };
        fixture.Db.SubscriptionPlanVersions.Add(version);
        fixture.Db.TenantSubscriptions.Add(subscription);
        fixture.Db.TenantEntitlementSnapshots.Add(new TenantEntitlementSnapshot { TenantId = fixture.Tenant.Id,
            SubscriptionId = subscription.Id, PlanVersionId = version.Id,
            FeatureSnapshotJson = "{\"FARMER_MANAGEMENT\":true}",
            LimitSnapshotJson = "{\"FARMERS\":1,\"COLLECTORS\":5,\"USERS\":5,\"CHILLING_CENTRES\":1}",
            EffectiveFromUtc = now, Source = "Test", CreatedByUserId = fixture.TenantContext.UserId! });
        await fixture.Db.SaveChangesAsync(Ct);

        fixture.Db.Farmers.Add(Farmer("F-001"));
        await fixture.Db.SaveChangesAsync(Ct);
        Assert.Equal(1, fixture.Db.TenantUsageCounters.Single(x => x.LimitCode == "FARMERS").CurrentValue);

        fixture.Db.Farmers.Add(Farmer("F-002"));
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Db.SaveChangesAsync(Ct));
        Assert.Contains("plan limit", exception.Message, StringComparison.OrdinalIgnoreCase);

        Farmer Farmer(string code) => new() { TenantId = fixture.Tenant.Id, FarmerCode = code,
            FullName = "Farmer " + code, MobileNumber = "9000000001", Village = "Village", District = "District",
            State = "State", Pincode = "123456", RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow), CreatedBy = fixture.TenantContext.UserId! };
    }

    [Fact]
    public async Task Temporary_entitlement_override_restores_the_original_snapshot_and_is_audited()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsPlatformAdmin = true;
        var plan = fixture.Db.SubscriptionPlans.Single(x => x.Code == "BASIC");
        var now = DateTimeOffset.UtcNow;
        var version = new SubscriptionPlanVersion { PlanId = plan.Id, VersionNumber = 1, EffectiveFromUtc = now,
            IsPublished = true, CreatedAtUtc = now, CreatedByUserId = fixture.TenantContext.UserId! };
        var subscription = new TenantSubscription { TenantId = fixture.Tenant.Id, PlanVersionId = version.Id,
            State = SubscriptionState.Active, StartedAtUtc = now, CurrencyCode = "INR" };
        fixture.Db.SubscriptionPlanVersions.Add(version);
        fixture.Db.TenantSubscriptions.Add(subscription);
        fixture.Db.TenantEntitlementSnapshots.Add(new TenantEntitlementSnapshot { TenantId = fixture.Tenant.Id,
            SubscriptionId = subscription.Id, PlanVersionId = version.Id,
            FeatureSnapshotJson = "{\"INVENTORY\":false}",
            LimitSnapshotJson = "{\"FARMERS\":10,\"COLLECTORS\":5,\"USERS\":5,\"CHILLING_CENTRES\":1}",
            EffectiveFromUtc = now, Source = "Plan", CreatedByUserId = fixture.TenantContext.UserId! });
        await fixture.Db.SaveChangesAsync(Ct);

        var service = PlatformService(fixture);
        await service.SetTemporaryEntitlementOverrideAsync(fixture.Tenant.Id,
            new TenantEntitlementOverrideRequest(now.AddDays(2), [new PlanFeatureInput("INVENTORY", true)],
                [new PlanLimitInput("FARMERS", 20)], "Temporary seasonal requirement"), Ct);

        var snapshots = fixture.Db.TenantEntitlementSnapshots.OrderBy(x => x.EffectiveFromUtc).ToArray();
        Assert.Equal(3, snapshots.Length);
        Assert.Equal("Plan", snapshots[0].Source);
        Assert.Equal("AuthorizedTemporaryOverride", snapshots[1].Source);
        Assert.Equal("TemporaryOverrideRestore", snapshots[2].Source);
        Assert.Equal(now.AddDays(2).ToUniversalTime(), snapshots[2].EffectiveFromUtc);
        Assert.Equal("{\"INVENTORY\":false}", snapshots[2].FeatureSnapshotJson);
        Assert.Contains(fixture.Db.SaasAuditLogs, x => x.Action == "TemporaryEntitlementOverrideCreated");
    }

    [Fact]
    public async Task Financial_adjustment_requires_a_different_reviewer()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsPlatformAdmin = true;
        var plan = fixture.Db.SubscriptionPlans.Single(x => x.Code == "BASIC");
        var now = DateTimeOffset.UtcNow;
        var version = new SubscriptionPlanVersion { PlanId = plan.Id, VersionNumber = 1, EffectiveFromUtc = now,
            IsPublished = true, CreatedAtUtc = now, CreatedByUserId = fixture.TenantContext.UserId! };
        var subscription = new TenantSubscription { TenantId = fixture.Tenant.Id, PlanVersionId = version.Id,
            State = SubscriptionState.Active, StartedAtUtc = now, CurrencyCode = "INR" };
        fixture.Db.SubscriptionPlanVersions.Add(version);
        fixture.Db.TenantSubscriptions.Add(subscription);
        await fixture.Db.SaveChangesAsync(Ct);
        var service = PlatformService(fixture);
        var id = await service.RequestAdjustmentAsync(new PlatformAdjustmentRequest(fixture.Tenant.Id,
            SubscriptionAdjustmentType.Credit, 25m, "adjustment-test-key-123", "Verified billing correction"), Ct);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReviewAdjustmentAsync(
            new PlatformAdjustmentReviewRequest(id, true, "Reviewed and approved"), Ct));
        fixture.TenantContext.UserId = "second-platform-admin";
        await service.ReviewAdjustmentAsync(new PlatformAdjustmentReviewRequest(id, true, "Reviewed and approved"), Ct);

        var adjustment = await fixture.Db.SubscriptionAdjustments.SingleAsync(x => x.Id == id, Ct);
        Assert.Equal(SubscriptionAdjustmentState.Approved, adjustment.State);
        Assert.Equal("second-platform-admin", adjustment.ReviewedByUserId);
        Assert.Contains(fixture.Db.SaasAuditLogs, x => x.Action == "SubscriptionAdjustmentApproved");
    }

    private static PlatformSaasService PlatformService(IdentityFixture fixture)
        => new(fixture.Db, fixture.TenantContext, new TestPaymentGateway(), new SaasTenantWriteScope(),
            new TestBillingNotifier(), NullLogger<PlatformSaasService>.Instance);

    private sealed class TestBillingNotifier : ISaasBillingNotifier
    {
        public Task SendAsync(string email, string dairyName, string subject, string message, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class TestPaymentGateway : IPaymentGateway
    {
        public string Name => "Test";
        public string PublicKeyId => "test";
        public Task<ProviderOrderResult> CreateOrderAsync(ProviderOrderRequest request, CancellationToken ct) => Task.FromResult(new ProviderOrderResult("order", 100, "INR"));
        public Task<ProviderPaymentStatus?> GetPaymentAsync(string paymentId, CancellationToken ct) => Task.FromResult<ProviderPaymentStatus?>(null);
        public VerifiedGatewayWebhook VerifyWebhook(string rawBody, string signature, string? eventId) => throw new NotImplementedException();
        public bool VerifyCheckoutSignature(string orderId, string paymentId, string signature) => false;
        public Task<string> CreateRefundAsync(string paymentId, decimal amount, string receipt, CancellationToken ct) => Task.FromResult("refund");
    }
}
