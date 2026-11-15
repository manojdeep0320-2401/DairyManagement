using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface ISaasBillingService
{
    Task<TenantRegistrationResult> RegisterTenantAsync(TenantRegistrationRequest request, string? remoteIp, CancellationToken ct);
    Task<bool> VerifyEmailAsync(ProvisioningContactCodeRequest request, CancellationToken ct);
    Task<bool> VerifyMobileAsync(ProvisioningContactCodeRequest request, CancellationToken ct);
    Task<TenantProvisioningStatusItem?> GetProvisioningStatusAsync(Guid requestId, CancellationToken ct);
    Task<TenantProvisioningResult> CompleteProvisioningAsync(CompleteTenantProvisioningRequest request, CancellationToken ct);
    Task<PlanCatalog> GetCatalogAsync(CancellationToken ct);
    Task<TenantSubscriptionSummary?> GetCurrentSubscriptionAsync(CancellationToken ct);
    Task<TenantBillingPage> GetBillingPageAsync(int page, int pageSize, CancellationToken ct);
    Task<TenantInvoiceDocument?> GetInvoiceAsync(Guid invoiceId, CancellationToken ct);
    Task<TenantPaymentReceipt?> GetPaymentReceiptAsync(Guid paymentId, CancellationToken ct);
    Task<SubscriptionCheckoutResult> CreateCheckoutAsync(SubscriptionCheckoutRequest request, CancellationToken ct);
    Task<PaymentReconciliationResult> ReconcileCheckoutAsync(GatewayCheckoutCallback request, CancellationToken ct);
    Task<bool> ReceiveWebhookAsync(string rawBody, string signature, string? eventId, CancellationToken ct);
    Task CancelSubscriptionAsync(CancelSubscriptionRequest request, CancellationToken ct);
    Task SchedulePlanChangeAsync(ChangeSubscriptionPlanRequest request, CancellationToken ct);
}

public interface ISaasUsageMeter
{
    Task<bool> TryConsumeApiRequestAsync(Guid tenantId, CancellationToken ct);
    Task EnsureStorageBaselineAsync(Guid tenantId, CancellationToken ct);
    Task<SaasStorageReservation> ReserveStorageAsync(Guid tenantId, string providerCode, string storageKey,
        long byteCount, CancellationToken ct);
    Task ReleaseStorageReservationAsync(SaasStorageReservation reservation, CancellationToken ct);
    Task RemoveStorageArtifactAsync(Guid tenantId, string providerCode, string storageKey, CancellationToken ct);
}

public interface IPlatformSaasService
{
    Task<IReadOnlyList<PlatformProvisioningRequestItem>> GetProvisioningRequestsAsync(CancellationToken ct);
    Task ReviewProvisioningRequestAsync(ProvisioningReviewRequest request, CancellationToken ct);
    Task<IReadOnlyList<SubscriptionPlanItem>> GetPlansAsync(CancellationToken ct);
    Task<SubscriptionPlanItem> SavePlanVersionAsync(PlanVersionUpsertRequest request, CancellationToken ct);
    Task<IReadOnlyList<PlatformTenantSubscriptionItem>> GetTenantsAsync(string? search, SubscriptionState? state, int page, int pageSize, CancellationToken ct);
    Task<PlatformSaasOverview> GetOverviewAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
    Task<IReadOnlyList<PlatformAuditItem>> GetAuditAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct);
    Task ExtendTrialAsync(TrialExtensionRequest request, CancellationToken ct);
    Task SetTemporaryEntitlementOverrideAsync(Guid tenantId, TenantEntitlementOverrideRequest request, CancellationToken ct);
    Task<Guid> RequestRefundAsync(RefundRequest request, CancellationToken ct);
    Task ApproveRefundAsync(Guid refundId, CancellationToken ct);
    Task<IReadOnlyList<PlatformAdjustmentItem>> GetAdjustmentsAsync(Guid? tenantId, CancellationToken ct);
    Task<Guid> RequestAdjustmentAsync(PlatformAdjustmentRequest request, CancellationToken ct);
    Task ReviewAdjustmentAsync(PlatformAdjustmentReviewRequest request, CancellationToken ct);
    Task CreateCouponAsync(CreateCouponRequest request, CancellationToken ct);
    Task SaveTaxConfigurationAsync(SaasTaxConfigurationInput request, CancellationToken ct);
    Task SaveSettingsAsync(SaasPlatformSettingsInput request, CancellationToken ct);
    Task SetRegistrationAsync(bool enabled, CancellationToken ct);
    Task SetCheckoutAsync(bool enabled, CancellationToken ct);
    Task AssignLegacyPlanAsync(Guid tenantId, Guid planVersionId, BillingInterval interval, CancellationToken ct);
    Task ProcessLifecycleAsync(CancellationToken ct);
}

public interface IPaymentGateway
{
    string Name { get; }
    string PublicKeyId { get; }
    Task<ProviderOrderResult> CreateOrderAsync(ProviderOrderRequest request, CancellationToken ct);
    Task<ProviderPaymentStatus?> GetPaymentAsync(string paymentId, CancellationToken ct);
    VerifiedGatewayWebhook VerifyWebhook(string rawBody, string signature, string? eventId);
    bool VerifyCheckoutSignature(string orderId, string paymentId, string signature);
    Task<string> CreateRefundAsync(string paymentId, decimal amount, string receipt, CancellationToken ct);
}

public interface ISaasProvisioningMessageSender
{
    Task SendEmailVerificationAsync(string email, string dairyName, string code, CancellationToken ct);
    Task<bool> SendMobileVerificationAsync(string mobile, string dairyName, string code, CancellationToken ct);
}

public interface ISaasBillingNotifier
{
    Task SendAsync(string email, string dairyName, string subject, string message, CancellationToken ct);
}

/// <summary>Explicit, scoped authorization for trusted SaaS provisioning and lifecycle jobs.</summary>
public interface ISaasTenantWriteScope
{
    Guid? TenantId { get; }
    bool IsPlatformOperation { get; }
    IDisposable EnterTenant(Guid tenantId);
    IDisposable EnterPlatformOperation();
}

