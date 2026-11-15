namespace DairyManagement.Core.Entities;

public enum TenantProvisioningStatus { VerificationPending, ReadyToProvision, Provisioned, Rejected, Expired, ApprovedToProvision }
public enum SubscriptionState { Trialing, Active, PastDue, GracePeriod, Suspended, Cancelled, Expired }
public enum BillingInterval { Monthly, Yearly }
public enum GatewayPaymentState { Created, Pending, Authorized, Captured, Failed, Cancelled, Refunded }
public enum SubscriptionInvoiceState { Draft, Issued, PartiallyPaid, Paid, Overdue, Void }
public enum SubscriptionAdjustmentType { Debit, Credit }
public enum SubscriptionAdjustmentState { Requested, Approved, Rejected, Applied }
public enum GatewayWebhookState { Received, Processed, Ignored, Failed }
public enum SubscriptionRefundState { Requested, Pending, Succeeded, Failed, Rejected }
public enum CouponDiscountType { Percentage, FixedAmount }

/// <summary>Global catalog entry. Commercial terms live in separately versioned rows.</summary>
public sealed class SubscriptionPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Code { get; set; }
    public required string DisplayName { get; set; }
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsEnabled { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SubscriptionPlanVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public int VersionNumber { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedByUserId { get; set; } = "";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SubscriptionPlanPrice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanVersionId { get; set; }
    public BillingInterval Interval { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public decimal Amount { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
}

public sealed class SubscriptionPlanFeature
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanVersionId { get; set; }
    public required string FeatureCode { get; set; }
    public bool IsEnabled { get; set; }
}

public sealed class SubscriptionPlanLimit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanVersionId { get; set; }
    public required string LimitCode { get; set; }
    public long LimitValue { get; set; }
    public string Unit { get; set; } = "records";
}

/// <summary>Public signup request. Verification material is stored only as hashes.</summary>
public sealed class TenantProvisioningRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string IdempotencyKey { get; set; }
    public required string DairyName { get; set; }
    public required string TenantCode { get; set; }
    public required string OwnerName { get; set; }
    public required string OwnerEmail { get; set; }
    public required string NormalizedOwnerEmail { get; set; }
    public required string MobileNumber { get; set; }
    public required string NormalizedMobileNumber { get; set; }
    public string? Address { get; set; }
    public string? Village { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }
    public required string EmailVerificationHash { get; set; }
    public required string MobileVerificationHash { get; set; }
    public int VerificationAttempts { get; set; }
    public DateTimeOffset VerificationExpiresAtUtc { get; set; }
    public DateTimeOffset? EmailVerifiedAtUtc { get; set; }
    public DateTimeOffset? MobileVerifiedAtUtc { get; set; }
    public TenantProvisioningStatus Status { get; set; } = TenantProvisioningStatus.VerificationPending;
    public Guid? TenantId { get; set; }
    public string? OwnerUserId { get; set; }
    public string? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProvisionedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TenantProvisioningHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProvisioningRequestId { get; set; }
    public Guid? TenantId { get; set; }
    public string Action { get; set; } = "";
    public string ActorUserId { get; set; } = "System";
    public string? Details { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TrialEligibilityRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string SubjectType { get; set; }
    public required string SubjectHash { get; set; }
    public Guid ProvisioningRequestId { get; set; }
    public Guid? TenantId { get; set; }
    public bool Eligible { get; set; }
    public DateTimeOffset CheckedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantTrial : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PlanVersionId { get; set; }
    public DateTimeOffset TrialStartAtUtc { get; set; }
    public DateTimeOffset TrialEndAtUtc { get; set; }
    public bool Converted { get; set; }
    public DateTimeOffset? ConvertedAtUtc { get; set; }
    public DateTimeOffset? LastReminderAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TrialExtensionHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid TenantTrialId { get; set; }
    public DateTimeOffset PreviousEndAtUtc { get; set; }
    public DateTimeOffset NewEndAtUtc { get; set; }
    public required string Reason { get; set; }
    public required string ApprovedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantSubscription : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PlanVersionId { get; set; }
    public Guid? TenantTrialId { get; set; }
    public SubscriptionState State { get; set; }
    public BillingInterval? BillingInterval { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public decimal? PriceSnapshot { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CurrentPeriodStartAtUtc { get; set; }
    public DateTimeOffset? CurrentPeriodEndAtUtc { get; set; }
    public DateTimeOffset? NextBillingAtUtc { get; set; }
    public DateTimeOffset? GraceEndsAtUtc { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public DateTimeOffset? CancellationRequestedAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public DateTimeOffset? SuspendedAtUtc { get; set; }
    public DateTimeOffset? ReactivatedAtUtc { get; set; }
    public DateTimeOffset? LastRenewalReminderAtUtc { get; set; }
    public Guid? PendingPlanVersionId { get; set; }
    public BillingInterval? PendingBillingInterval { get; set; }
    public DateTimeOffset? PendingChangeEffectiveAtUtc { get; set; }
    public string? CancellationReason { get; set; }
    public bool IsLegacyBillingExempt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SubscriptionBillingCycle : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTimeOffset PeriodStartAtUtc { get; set; }
    public DateTimeOffset PeriodEndAtUtc { get; set; }
    public DateTimeOffset DueAtUtc { get; set; }
    public Guid? InvoiceId { get; set; }
    public bool PaymentVerified { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantEntitlementSnapshot : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public Guid PlanVersionId { get; set; }
    public string FeatureSnapshotJson { get; set; } = "{}";
    public string LimitSnapshotJson { get; set; } = "{}";
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public string Source { get; set; } = "Plan";
    public string? OverrideReason { get; set; }
    public string CreatedByUserId { get; set; } = "System";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantUsageCounter : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string LimitCode { get; set; }
    public long CurrentValue { get; set; }
    public long LimitValue { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TenantStorageUsageArtifact : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string ProviderCode { get; set; }
    public required string StorageKey { get; set; }
    public long ByteCount { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantStorageUsageBaseline : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string ProviderCode { get; set; }
    public DateTimeOffset ReconciledAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SubscriptionInvoice : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public Guid? BillingCycleId { get; set; }
    public required string InvoiceNumber { get; set; }
    public SubscriptionInvoiceState State { get; set; } = SubscriptionInvoiceState.Issued;
    public string CurrencyCode { get; set; } = "INR";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string BilledToNameSnapshot { get; set; } = "";
    public string BilledToEmailSnapshot { get; set; } = "";
    public string? TaxRegistrationSnapshot { get; set; }
    public string? AddressSnapshot { get; set; }
    public string SellerNameSnapshot { get; set; } = "";
    public string? SellerTaxRegistrationSnapshot { get; set; }
    public string? SellerAddressSnapshot { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset DueAtUtc { get; set; }
    public DateTimeOffset? PaidAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SubscriptionInvoiceLine : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid InvoiceId { get; set; }
    public string LineType { get; set; } = "Plan";
    public required string Description { get; set; }
    public decimal Quantity { get; set; } = 1m;
    public decimal UnitAmount { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public string PlanSnapshotJson { get; set; } = "{}";
}

/// <summary>A maker-checker financial adjustment applied once to a future issued invoice.</summary>
public sealed class SubscriptionAdjustment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public Guid? AppliedInvoiceId { get; set; }
    public required string IdempotencyKey { get; set; }
    public SubscriptionAdjustmentType Type { get; set; }
    public SubscriptionAdjustmentState State { get; set; } = SubscriptionAdjustmentState.Requested;
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public required string Reason { get; set; }
    public string RequestedByUserId { get; set; } = "";
    public string? ReviewedByUserId { get; set; }
    public string? ReviewReason { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public DateTimeOffset? AppliedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SubscriptionInvoiceTaxComponent : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid InvoiceLineId { get; set; }
    public required string ComponentCode { get; set; }
    public decimal RatePercent { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal Amount { get; set; }
}

public sealed class SubscriptionPayment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public Guid InvoiceId { get; set; }
    public required string IdempotencyKey { get; set; }
    public string Gateway { get; set; } = "Razorpay";
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public GatewayPaymentState State { get; set; } = GatewayPaymentState.Created;
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string? FailureCode { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CapturedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Platform inbox; accessible only to the webhook processor and platform operators.</summary>
public sealed class GatewayWebhookEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Gateway { get; set; } = "Razorpay";
    public required string EventId { get; set; }
    public required string EventType { get; set; }
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public string? GatewayRefundId { get; set; }
    public decimal? Amount { get; set; }
    public string? CurrencyCode { get; set; }
    public GatewayWebhookState State { get; set; } = GatewayWebhookState.Received;
    public string PayloadSha256 { get; set; } = "";
    public string? FailureSummary { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAtUtc { get; set; }
}

public sealed class SubscriptionRefund : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SubscriptionPaymentId { get; set; }
    public required string IdempotencyKey { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public SubscriptionRefundState State { get; set; } = SubscriptionRefundState.Requested;
    public string? GatewayRefundId { get; set; }
    public string RequestedByUserId { get; set; } = "";
    public string? ApprovedByUserId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class SubscriptionCreditNote : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid RefundId { get; set; }
    public required string CreditNoteNumber { get; set; }
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public required string Reason { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string IssuedByUserId { get; set; } = "System";
}

public sealed class PaymentReconciliationRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Gateway { get; set; } = "Razorpay";
    public required string ReconciliationKey { get; set; }
    public Guid? TenantId { get; set; }
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public string Result { get; set; } = "";
    public string? Details { get; set; }
    public DateTimeOffset ReconciledAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string ActorUserId { get; set; } = "System";
}

public sealed class SubscriptionCoupon
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Code { get; set; }
    public CouponDiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset? EndsAtUtc { get; set; }
    public int? MaxRedemptions { get; set; }
    public int RedeemedCount { get; set; }
    public bool IsEnabled { get; set; }
    public string CreatedByUserId { get; set; } = "";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SubscriptionCouponRedemption : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid CouponId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal DiscountAmount { get; set; }
    public DateTimeOffset RedeemedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SaasTaxConfiguration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string TaxCode { get; set; }
    public required string ComponentCode { get; set; }
    public decimal RatePercent { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public bool IsEnabled { get; set; }
    public string? LegalReference { get; set; }
}

public sealed class SaasPlatformSettings
{
    public int Id { get; set; } = 1;
    public int TrialDays { get; set; } = 14;
    public int GracePeriodDays { get; set; } = 7;
    public string CurrencyCode { get; set; } = "INR";
    public string? TaxCode { get; set; }
    public string SellerName { get; set; } = "";
    public string? SellerTaxRegistration { get; set; }
    public string? SellerAddress { get; set; }
    public string? SellerState { get; set; }
    public bool RegistrationEnabled { get; set; }
    public bool CheckoutEnabled { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string UpdatedByUserId { get; set; } = "System";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SaasAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string ActorUserId { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

