namespace DairyManagement.Core.Entities;

public enum DistributionCustomerType { Household = 1, Shop = 2, Hotel = 3, Restaurant = 4, Distributor = 5 }
public enum SellingRateStatus { Draft = 1, PendingApproval = 2, Approved = 3, Rejected = 4, Retired = 5 }
public enum CustomerOrderStatus { Draft = 1, Confirmed = 2, Allocated = 3, PartiallyDispatched = 4, Dispatched = 5, PartiallyDelivered = 6, Delivered = 7, Cancelled = 8 }
public enum RecurringOrderFrequency { Daily = 1, SelectedDays = 2, Weekly = 3 }
public enum DistributionDispatchStatus { Draft = 1, PendingApproval = 2, Approved = 3, Posted = 4, InTransit = 5, PartiallyDelivered = 6, Delivered = 7, Failed = 8, Reconciled = 9, Cancelled = 10 }
public enum StockReservationStatus { Active = 1, Consumed = 2, Released = 3, Expired = 4 }
public enum DeliveryStatus { Pending = 1, InTransit = 2, PartiallyDelivered = 3, Delivered = 4, Failed = 5, Returned = 6, Reconciled = 7 }
public enum DeliveryFailureReason { CustomerUnavailable = 1, CustomerRefused = 2, AddressNotFound = 3, VehicleIssue = 4, ProductIssue = 5, Other = 6 }
public enum MilkReturnStatus { Quarantined = 1, QualityReview = 2, DispositionPending = 3, Released = 4, Rejected = 5, Wasted = 6 }
public enum ReturnQualityStatus { Pending = 1, Accepted = 2, Rejected = 3, Inconclusive = 4 }
public enum ReturnDisposition { Saleable = 1, InternalUse = 2, Disposal = 3 }
public enum DistributionWastageStatus { PendingApproval = 1, Approved = 2, Rejected = 3, Posted = 4 }
public enum CustomerInvoiceStatus { Posted = 1, PartiallyPaid = 2, Paid = 3, PartiallyCredited = 4, Credited = 5, Void = 6 }
public enum CustomerPaymentMethod { Cash = 1, Upi = 2, Bank = 3, Other = 4 }
public enum CustomerPaymentStatus { PendingConfirmation = 1, Confirmed = 2, Reversed = 3 }
public enum ReceivableEntryKind { Invoice = 1, Payment = 2, CreditNote = 3, PaymentReversal = 4, OpeningBalance = 5 }
public enum DistributionTaxRuleStatus { Draft = 1, Approved = 2, Retired = 3 }

public sealed class TenantDistributionSettings : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string TimeZoneId { get; set; } = "Asia/Kolkata";
    public int ReservationExpiryHours { get; set; } = 24;
    public int ProofRetentionDays { get; set; } = 365;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DistributionCustomer : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CustomerCode { get; set; }
    public required string CustomerName { get; set; }
    public DistributionCustomerType CustomerType { get; set; }
    public string? MobileNumber { get; set; }
    public string? NormalizedMobileNumber { get; set; }
    public string? Email { get; set; }
    public string? BillingAddress { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public decimal CreditLimit { get; set; }
    public int PaymentTermsDays { get; set; } = 0;
    public bool IsCreditSuspended { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DistributionCustomerAddress : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public required string Label { get; set; }
    public required string AddressLine { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MilkProduct : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ProductCode { get; set; }
    public required string ProductName { get; set; }
    public MilkType? MilkType { get; set; }
    public required string UnitOfMeasure { get; set; } = "Litre";
    public bool RequiresMixedBatch { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CustomerSellingRate : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CustomerId { get; set; }
    public Guid ProductId { get; set; }
    public decimal RatePerLitre { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public SellingRateStatus Status { get; set; } = SellingRateStatus.Draft;
    public int VersionNumber { get; set; } = 1;
    public string? ApprovalReason { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SellingRateApprovalHistory : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerSellingRateId { get; set; }
    public SellingRateStatus Status { get; set; }
    public required string ActorId { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class DistributionTaxRule : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public required string TaxCode { get; set; }
    public bool IsTaxExempt { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DistributionTaxRuleStatus Status { get; set; } = DistributionTaxRuleStatus.Draft;
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DistributionTaxRuleComponent : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DistributionTaxRuleId { get; set; }
    public required string ComponentCode { get; set; }
    public decimal RatePercent { get; set; }
    public int SortOrder { get; set; }
}

public sealed class CustomerOrder : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string OrderNumber { get; set; }
    public Guid CustomerId { get; set; }
    public Guid DeliveryAddressId { get; set; }
    public DateOnly DeliveryDate { get; set; }
    public ShiftType ShiftType { get; set; }
    public CustomerOrderStatus Status { get; set; } = CustomerOrderStatus.Draft;
    public string CustomerNameSnapshot { get; set; } = "";
    public string AddressSnapshot { get; set; } = "";
    public Guid? RecurringCustomerOrderId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string? Notes { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
    public string? CancellationReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CustomerOrderItem : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerOrderId { get; set; }
    public Guid ProductId { get; set; }
    public decimal OrderedQuantityLitres { get; set; }
    public decimal DispatchedQuantityLitres { get; set; }
    public decimal DeliveredQuantityLitres { get; set; }
    public decimal ReturnedQuantityLitres { get; set; }
    public decimal RateSnapshot { get; set; }
    public Guid? SellingRateId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
}

public sealed class RecurringCustomerOrder : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ScheduleCode { get; set; }
    public Guid CustomerId { get; set; }
    public Guid DeliveryAddressId { get; set; }
    public RecurringOrderFrequency Frequency { get; set; }
    public int DaysOfWeekMask { get; set; }
    public ShiftType ShiftType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class RecurringCustomerOrderItem : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecurringCustomerOrderId { get; set; }
    public Guid ProductId { get; set; }
    public decimal QuantityLitres { get; set; }
}

public sealed class RecurringOrderGeneration : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecurringCustomerOrderId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public Guid CustomerOrderId { get; set; }
    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class DeliveryRoute : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string RouteCode { get; set; }
    public required string RouteName { get; set; }
    public Guid? CentreId { get; set; }
    public ShiftType ShiftType { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DeliveryRouteStop : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeliveryRouteId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid AddressId { get; set; }
    public int Sequence { get; set; }
    public decimal PlannedQuantityLitres { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class DistributionVehicleProfile : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExpenseVehicleId { get; set; }
    public decimal CapacityLitres { get; set; }
    public bool SupportsCowMilk { get; set; } = true;
    public bool SupportsBuffaloMilk { get; set; } = true;
    public bool SupportsMixedMilk { get; set; }
    public bool IsAvailable { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DeliveryRouteAssignment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeliveryRouteId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public Guid DriverWorkerId { get; set; }
    public Guid VehicleProfileId { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DistributionDispatch : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DispatchNumber { get; set; }
    public Guid CentreId { get; set; }
    public Guid DeliveryRouteId { get; set; }
    public Guid? RouteAssignmentId { get; set; }
    public DateOnly DispatchDate { get; set; }
    public ShiftType ShiftType { get; set; }
    public DistributionDispatchStatus Status { get; set; } = DistributionDispatchStatus.Draft;
    public Guid IdempotencyKey { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? SubmittedBy { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ApprovalReason { get; set; }
    public string? PostedBy { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DistributionDispatchItem : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DistributionDispatchId { get; set; }
    public Guid CustomerOrderItemId { get; set; }
    public Guid ProductId { get; set; }
    public Guid TankId { get; set; }
    public Guid BatchId { get; set; }
    public decimal QuantityLitres { get; set; }
}

public sealed class DistributionStockReservation : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DistributionDispatchId { get; set; }
    public Guid DispatchItemId { get; set; }
    public Guid TankId { get; set; }
    public Guid BatchId { get; set; }
    public decimal QuantityLitres { get; set; }
    public StockReservationStatus Status { get; set; } = StockReservationStatus.Active;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBy { get; set; } = "";
    public string? ReleasedBy { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public string? ReleaseReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DeliveryConfirmation : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DistributionDispatchId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid AddressId { get; set; }
    public DeliveryStatus Status { get; set; }
    public DateTimeOffset ConfirmedAtUtc { get; set; }
    public string ConfirmedBy { get; set; } = "";
    public Guid IdempotencyKey { get; set; }
    public string? ReceiverName { get; set; }
    public string? ReceiverPhone { get; set; }
    public DeliveryFailureReason? FailureReason { get; set; }
    public string? Reason { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? GpsAccuracyMeters { get; set; }
    public DateTimeOffset? GpsCapturedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DeliveryConfirmationItem : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeliveryConfirmationId { get; set; }
    public Guid DispatchItemId { get; set; }
    public decimal DeliveredQuantityLitres { get; set; }
    public decimal ReturnedQuantityLitres { get; set; }
    public string? Reason { get; set; }
}

public sealed class DeliveryProof : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeliveryConfirmationId { get; set; }
    public required string StorageKey { get; set; }
    public required string ContentType { get; set; }
    public required string Sha256 { get; set; }
    public long LengthBytes { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string UploadedBy { get; set; } = "";
    public DateTimeOffset RetainUntilUtc { get; set; }
}

public sealed class DeliveryStatusHistory : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DistributionDispatchId { get; set; }
    public DeliveryStatus Status { get; set; }
    public required string ActorId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class MilkReturn : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ReturnNumber { get; set; }
    public Guid DistributionDispatchId { get; set; }
    public Guid DeliveryConfirmationId { get; set; }
    public Guid QuarantineTankId { get; set; }
    public MilkReturnStatus Status { get; set; } = MilkReturnStatus.Quarantined;
    public required string Reason { get; set; }
    public decimal? TemperatureCelsius { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string ReceivedBy { get; set; } = "";
    public Guid IdempotencyKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MilkReturnItem : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MilkReturnId { get; set; }
    public Guid DispatchItemId { get; set; }
    public Guid BatchId { get; set; }
    public decimal QuantityLitres { get; set; }
    public ReturnQualityStatus QualityStatus { get; set; } = ReturnQualityStatus.Pending;
    public decimal ReleasedQuantityLitres { get; set; }
    public decimal WastedQuantityLitres { get; set; }
    public ReturnDisposition? ApprovedDisposition { get; set; }
    public string? DispositionReason { get; set; }
    public string? DispositionApprovedBy { get; set; }
    public DateTimeOffset? DispositionApprovedAtUtc { get; set; }
}

public sealed class ReturnQualityInspection : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MilkReturnItemId { get; set; }
    public Guid? MilkQualityStandardId { get; set; }
    public ReturnQualityStatus Status { get; set; }
    public decimal? FatPercentage { get; set; }
    public decimal? SNFPercentage { get; set; }
    public decimal? TemperatureCelsius { get; set; }
    public decimal? Density { get; set; }
    public string? DensityUnit { get; set; }
    public decimal? Acidity { get; set; }
    public string? AcidityUnit { get; set; }
    public string? AcidityMethod { get; set; }
    public MilkQualityAssessmentStatus AssessmentStatus { get; set; } = MilkQualityAssessmentStatus.Incomplete;
    public string? TestMethod { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset TestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string TestedBy { get; set; } = "";
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
}

public sealed class ReturnQualityInspectionAssay : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReturnQualityInspectionId { get; set; }
    public MilkAdulterationTestType TestType { get; set; }
    public MilkAdulterationResult Result { get; set; }
    public string? Method { get; set; }
    public DateTimeOffset TestedAtUtc { get; set; }
    public string TestedBy { get; set; } = "";
}

public sealed class DistributionWastage : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string WastageNumber { get; set; }
    public Guid? MilkReturnItemId { get; set; }
    public Guid? DispatchItemId { get; set; }
    public Guid BatchId { get; set; }
    public Guid TankId { get; set; }
    public decimal QuantityLitres { get; set; }
    public required string Reason { get; set; }
    public DistributionWastageStatus Status { get; set; } = DistributionWastageStatus.PendingApproval;
    public Guid IdempotencyKey { get; set; }
    public string RequestedBy { get; set; } = "";
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CustomerInvoice : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string InvoiceNumber { get; set; }
    public Guid CustomerId { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public CustomerInvoiceStatus Status { get; set; } = CustomerInvoiceStatus.Posted;
    public string CustomerNameSnapshot { get; set; } = "";
    public string? CustomerTaxRegistrationSnapshot { get; set; }
    public string BillingAddressSnapshot { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CustomerInvoiceItem : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerInvoiceId { get; set; }
    public Guid ProductId { get; set; }
    public Guid DeliveryConfirmationItemId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public decimal QuantityLitres { get; set; }
    public decimal UnitRate { get; set; }
    public decimal DiscountAmount { get; set; }
    public string TaxCodeSnapshot { get; set; } = "";
    public decimal TaxRatePercentSnapshot { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class CustomerInvoiceItemTaxComponent : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerInvoiceItemId { get; set; }
    public required string ComponentCodeSnapshot { get; set; }
    public decimal RatePercentSnapshot { get; set; }
    public decimal Amount { get; set; }
}

public sealed class CustomerCreditNote : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CreditNoteNumber { get; set; }
    public Guid CustomerInvoiceId { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CustomerPayment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string PaymentNumber { get; set; }
    public Guid CustomerId { get; set; }
    public CustomerPaymentMethod Method { get; set; }
    public CustomerPaymentStatus Status { get; set; } = CustomerPaymentStatus.Confirmed;
    public decimal Amount { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Reference { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string RecordedBy { get; set; } = "";
    public string? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
}

public sealed class CustomerPaymentAllocation : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerPaymentId { get; set; }
    public Guid CustomerInvoiceId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset AllocatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string AllocatedBy { get; set; } = "";
}

public sealed class CustomerPaymentReversal : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerPaymentId { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public string ApprovedBy { get; set; } = "";
    public DateTimeOffset ApprovedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid IdempotencyKey { get; set; }
}

public sealed class CustomerPaymentReversalAllocation : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerPaymentReversalId { get; set; }
    public Guid CustomerInvoiceId { get; set; }
    public decimal Amount { get; set; }
}

public sealed class CustomerReceivableLedger : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Guid? CustomerInvoiceId { get; set; }
    public ReceivableEntryKind Kind { get; set; }
    public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string PostedBy { get; set; } = "";
    public Guid IdempotencyKey { get; set; }
}

public sealed class CustomerCreditOverride : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Guid CustomerOrderId { get; set; }
    public decimal CreditLimitSnapshot { get; set; }
    public decimal CurrentExposureSnapshot { get; set; }
    public decimal RequestedExposureSnapshot { get; set; }
    public required string Reason { get; set; }
    public string ApprovedBy { get; set; } = "";
    public DateTimeOffset ApprovedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
