using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record TenantRegistrationRequest(
    [Required, StringLength(160, MinimumLength = 2)] string DairyName,
    [Required, RegularExpression("^[A-Za-z0-9-]{3,20}$")] string TenantCode,
    [Required, StringLength(160, MinimumLength = 2)] string OwnerName,
    [Required, EmailAddress, StringLength(256)] string OwnerEmail,
    [Required, Phone, StringLength(32)] string MobileNumber,
    [StringLength(500)] string? Address,
    [StringLength(120)] string? Village,
    [StringLength(120)] string? District,
    [StringLength(120)] string? State,
    [Required, StringLength(80, MinimumLength = 16)] string IdempotencyKey);

public sealed record TenantRegistrationResult(Guid RequestId, DateTimeOffset VerificationExpiresAtUtc, string MaskedEmail, string MaskedMobile);
public sealed record VerifyOwnerContactRequest(Guid RequestId, [Required, StringLength(16, MinimumLength = 6)] string Code);
public sealed record CompleteTenantProvisioningRequest(Guid RequestId, [Required, MinLength(12)] string Password);
public sealed record TenantProvisioningResult(Guid TenantId, string OwnerEmail, Guid SubscriptionId, DateTimeOffset TrialStartAtUtc, DateTimeOffset TrialEndAtUtc);
public sealed record TenantProvisioningStatusItem(Guid RequestId, TenantProvisioningStatus Status, bool EmailVerified,
    bool MobileVerified, DateTimeOffset VerificationExpiresAtUtc, string? ReviewReason);
public sealed record PlatformProvisioningRequestItem(Guid RequestId, string DairyName, string TenantCode, string OwnerName,
    string OwnerEmail, string MobileNumber, string? Address, DateTimeOffset SubmittedAtUtc, DateTimeOffset VerificationExpiresAtUtc,
    TenantProvisioningStatus Status, bool EmailVerified, bool MobileVerified);
public sealed record ProvisioningReviewRequest(Guid RequestId, bool Approve,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record SaasStorageReservation(Guid TenantId, string ProviderCode, string StorageKey,
    long PreviousByteCount, long ReservedByteCount);

public sealed record PlanFeatureInput([Required, RegularExpression("^[A-Z][A-Z0-9_.-]{1,79}$")] string FeatureCode, bool IsEnabled);
public sealed record PlanLimitInput([Required, RegularExpression("^[A-Z][A-Z0-9_.-]{1,79}$")] string LimitCode, [Range(0, long.MaxValue)] long LimitValue, [StringLength(40)] string Unit = "records");
public sealed record PlanVersionUpsertRequest(
    [Required] string PlanCode,
    [Required, Range(0.01, 100000000)] decimal MonthlyPrice,
    [Required, Range(0.01, 100000000)] decimal YearlyPrice,
    [Required, StringLength(3, MinimumLength = 3)] string CurrencyCode,
    DateTimeOffset EffectiveFromUtc,
    IReadOnlyList<PlanFeatureInput> Features,
    IReadOnlyList<PlanLimitInput> Limits,
    bool Publish);
public sealed record SubscriptionPlanItem(Guid PlanId, string Code, string DisplayName, string? Description, int Version, Guid PlanVersionId,
    decimal? MonthlyPrice, decimal? YearlyPrice, string CurrencyCode, IReadOnlyDictionary<string, bool> Features,
    IReadOnlyDictionary<string, long> Limits, bool IsPurchasable);
public sealed record PlanCatalog(IReadOnlyList<SubscriptionPlanItem> Plans, int TrialDays, string CurrencyCode);

public sealed record SubscriptionCheckoutRequest(Guid PlanVersionId, BillingInterval Interval, string? CouponCode, [Required] string IdempotencyKey);
public sealed record SubscriptionCheckoutResult(Guid PaymentId, Guid InvoiceId, string GatewayOrderId, string PublicKeyId,
    long AmountMinor, string CurrencyCode, string DairyName, string OwnerEmail, string CheckoutDescription);
public sealed record GatewayCheckoutCallback([Required] string GatewayOrderId, [Required] string GatewayPaymentId, [Required] string GatewaySignature);
public sealed record PaymentReconciliationResult(bool Verified, GatewayPaymentState State, string Message);

public sealed record TenantSubscriptionSummary(Guid Id, string PlanCode, string PlanName, int PlanVersion,
    SubscriptionState State, BillingInterval? BillingInterval, string CurrencyCode, decimal? Price,
    DateTimeOffset? PeriodEndAtUtc, DateTimeOffset? GraceEndsAtUtc, bool CancelAtPeriodEnd,
    IReadOnlyDictionary<string, bool> Features, IReadOnlyDictionary<string, long> Limits, bool IsBillingExempt);
public sealed record TenantBillingInvoice(Guid Id, string InvoiceNumber, SubscriptionInvoiceState State, string CurrencyCode,
    decimal Subtotal, decimal Discount, decimal Tax, decimal Total, decimal Paid, DateTimeOffset IssuedAtUtc,
    DateTimeOffset DueAtUtc, string BilledToName);
public sealed record TenantPaymentItem(Guid Id, string Gateway, string? GatewayPaymentId, GatewayPaymentState State,
    decimal Amount, string CurrencyCode, DateTimeOffset CreatedAtUtc, DateTimeOffset? CapturedAtUtc);
public sealed record TenantPaymentReceipt(Guid PaymentId, string InvoiceNumber, string Gateway, string GatewayPaymentId,
    decimal Amount, string CurrencyCode, DateTimeOffset CapturedAtUtc, string BilledToName, string SellerName,
    string? SellerTaxRegistration, string? SellerAddress);
public sealed record PlatformAdjustmentRequest(Guid TenantId, SubscriptionAdjustmentType Type, [Range(0.01, 100000000)] decimal Amount,
    [Required, StringLength(100, MinimumLength = 16)] string IdempotencyKey, [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record PlatformAdjustmentReviewRequest(Guid AdjustmentId, bool Approve,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record PlatformAdjustmentItem(Guid Id, Guid TenantId, string DairyName, SubscriptionAdjustmentType Type,
    SubscriptionAdjustmentState State, decimal Amount, string CurrencyCode, string Reason, string RequestedByUserId,
    string? ReviewedByUserId, DateTimeOffset RequestedAtUtc, DateTimeOffset? AppliedAtUtc, Guid? AppliedInvoiceId);
public sealed record TenantBillingPage(TenantSubscriptionSummary? Subscription,
    IReadOnlyList<TenantBillingInvoice> Invoices, IReadOnlyList<TenantPaymentItem> Payments);

public sealed record PlatformTenantSubscriptionItem(Guid TenantId, string DairyName, string TenantCode, string OwnerEmail,
    string PlanCode, SubscriptionState State, DateTimeOffset? PeriodEndAtUtc, DateTimeOffset? GraceEndsAtUtc,
    bool IsBillingExempt, DateTimeOffset CreatedAtUtc);
public sealed record PlatformSaasOverview(int TotalTenants, int ActiveTenants, int TrialTenants, int PayingTenants,
    decimal Mrr, decimal Arr, decimal VerifiedCollections, int FailedPayments, int Cancellations,
    decimal TrialConversionRate, decimal RenewalRate, decimal ChurnRate,
    IReadOnlyDictionary<string, decimal> RevenueByPlan, DateTimeOffset AsOfUtc);
public sealed record PlatformAuditItem(Guid Id, Guid? TenantId, string ActorUserId, string Action,
    string EntityType, string? EntityId, string? Reason, DateTimeOffset OccurredAtUtc);
public sealed record RefundRequest(Guid PaymentId, [Range(0.01, 100000000)] decimal Amount,
    [Required, StringLength(500, MinimumLength = 5)] string Reason, [Required] string IdempotencyKey);
public sealed record TrialExtensionRequest(Guid TrialId, [Range(1, 90)] int AdditionalDays,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record TenantEntitlementOverrideRequest(DateTimeOffset EffectiveToUtc,
    IReadOnlyList<PlanFeatureInput> Features, IReadOnlyList<PlanLimitInput> Limits,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record CancelSubscriptionRequest(bool CancelAtPeriodEnd, [StringLength(500)] string? Reason);
public sealed record ChangeSubscriptionPlanRequest(Guid PlanVersionId, BillingInterval Interval);
public sealed record SaasTaxConfigurationInput([Required, StringLength(40)] string TaxCode,
    [Required, StringLength(40)] string ComponentCode, [Range(0, 100)] decimal RatePercent,
    DateTimeOffset EffectiveFromUtc, DateTimeOffset? EffectiveToUtc, string? LegalReference);
public sealed record SaasPlatformSettingsInput([Required, StringLength(160)] string SellerName,
    [StringLength(32)] string? SellerTaxRegistration, [StringLength(1000)] string? SellerAddress,
    [StringLength(120)] string? SellerState, [StringLength(40)] string? TaxCode);
public sealed record TenantInvoiceDocument(TenantBillingInvoice Invoice, string SellerName,
    string? SellerTaxRegistration, string? SellerAddress, string CurrencyCode,
    IReadOnlyList<SubscriptionInvoiceLine> Lines, IReadOnlyList<SubscriptionInvoiceTaxComponent> TaxComponents);
public sealed record CreateCouponRequest([Required, StringLength(32)] string Code, CouponDiscountType DiscountType,
    [Range(0.01, 100000000)] decimal DiscountValue, string CurrencyCode,
    DateTimeOffset StartsAtUtc, DateTimeOffset? EndsAtUtc, [Range(1, int.MaxValue)] int? MaxRedemptions);

public sealed record ProvisioningContactCodeRequest(Guid RequestId, string Code);
public sealed record ProviderOrderRequest(string Receipt, decimal Amount, string CurrencyCode, IReadOnlyDictionary<string, string> Notes);
public sealed record ProviderOrderResult(string ProviderOrderId, long AmountMinor, string CurrencyCode);
public sealed record ProviderPaymentStatus(string PaymentId, string OrderId, long AmountMinor, string CurrencyCode,
    string Status, DateTimeOffset? CapturedAtUtc);
public sealed record VerifiedGatewayWebhook(string EventId, string EventType, string? OrderId, string? PaymentId,
    string? RefundId, long? AmountMinor, string? CurrencyCode, string PayloadSha256);

