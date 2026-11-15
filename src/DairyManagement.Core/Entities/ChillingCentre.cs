namespace DairyManagement.Core.Entities;

public enum MilkTankCompatibilityPolicy
{
    CowOnly = 1,
    BuffaloOnly = 2,
    MixedAllowed = 3
}

public enum ChillingCentreAssignmentType
{
    Manager = 1,
    Operator = 2
}

public sealed class ChillingCentre : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CentreCode { get; set; }
    public required string CentreName { get; set; }
    public string? Address { get; set; }
    public string? Village { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? ContactNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ChillingCentreUserAssignment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChillingCentreId { get; set; }
    public required string UserId { get; set; }
    public ChillingCentreAssignmentType AssignmentType { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string AssignedBy { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevokedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MilkStorageTank : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChillingCentreId { get; set; }
    public required string TankCode { get; set; }
    public required string TankName { get; set; }
    public decimal CapacityLitres { get; set; }
    public MilkTankCompatibilityPolicy CompatibilityPolicy { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsUnderMaintenance { get; set; }
    /// <summary>Designated for quarantined returned milk; normal receipts and dispatches must not use it.</summary>
    public bool IsQuarantineOnly { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    /// <summary>Incremented by every stock posting to serialize capacity and negative-stock checks.</summary>
    public long StockRevision { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum MilkReceiptStatus { Draft = 1, Posted = 2, Cancelled = 3 }
public enum MilkReceiptQualityStatus { PendingQuality = 1, Accepted = 2, PartiallyAccepted = 3, OnHold = 4, Rejected = 5 }
public enum MilkBatchQualityStatus { Accepted = 1, Quarantined = 2, Rejected = 3, UntestedAccepted = 4 }
public enum MilkStockLocationType { Tank = 1, InTransit = 2 }
public enum MilkStockMovementType
{
    Receipt = 1, InternalTransferOut = 2, InternalTransferIn = 3,
    InterCentreDispatch = 4, InterCentreReceipt = 5, Dispatch = 6,
    Wastage = 7, Adjustment = 8, Reversal = 9,
    DistributionDispatchOut = 10, DistributionTransitIn = 11, DistributionDelivery = 12,
    DistributionReturn = 13, DistributionWastage = 14, DistributionRelease = 15, DistributionAdjustment = 16,
    DistributionReturnTransitOut = 17, DistributionReturnQuarantineIn = 18,
    DistributionReleaseQuarantineOut = 19, DistributionReleaseTankIn = 20
}
public enum MilkTransferType { TankToTank = 1, CentreToCentre = 2 }
public enum MilkTransferStatus
{
    Draft = 1, PendingApproval = 2, Approved = 3, Dispatched = 4, InTransit = 5,
    PartiallyReceived = 6, Received = 7, Cancelled = 8, DiscrepancyPending = 9
}
public enum MilkDispatchStatus { Draft = 1, Posted = 2, Cancelled = 3 }
public enum MilkLossType { Spillage = 1, Leakage = 2, Spoilage = 3, HandlingLoss = 4, TransportShortage = 5, Other = 6 }
public enum MilkStockAdjustmentType { Wastage = 1, CountReconciliation = 2, TransferDiscrepancy = 3, Correction = 4 }
public enum ApprovalStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }
public enum TankMaintenanceStatus { InProgress = 1, Completed = 2, Reopened = 3 }
public enum TankCleaningType { Routine = 1, DeepClean = 2, Sanitization = 3, Other = 4 }
public enum TankTemperatureReadingSource { Manual = 1, IoTDevice = 2 }

/// <summary>Tenant-configurable temperature policy. Null limits disable threshold alerts.</summary>
public sealed class TenantChillingSettings : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public decimal? WarningMinimumCelsius { get; set; }
    public decimal? WarningMaximumCelsius { get; set; }
    public decimal? CriticalMinimumCelsius { get; set; }
    public decimal? CriticalMaximumCelsius { get; set; }
    public int? StaleReadingAfterMinutes { get; set; }
    public int? MissingReadingAfterMinutes { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MilkReceipt : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ReceiptNumber { get; set; }
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    public MilkReceiptStatus Status { get; set; } = MilkReceiptStatus.Posted;
    public MilkReceiptQualityStatus QualityStatus { get; set; }
    public decimal ReceivedQuantityLitres { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string ReceivedBy { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string? Remarks { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public List<MilkReceiptSource> Sources { get; set; } = [];
}

/// <summary>Receipt source and quality allocation; a receipt line can refer to a collection or an internal source.</summary>
public sealed class MilkReceiptSource : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReceiptId { get; set; }
    public Guid? MilkCollectionId { get; set; }
    public required string SourceType { get; set; }
    public Guid SourceReferenceId { get; set; }
    public MilkType MilkType { get; set; }
    public decimal ReceivedQuantityLitres { get; set; }
    public decimal AcceptedQuantityLitres { get; set; }
    public decimal HeldQuantityLitres { get; set; }
    public decimal RejectedQuantityLitres { get; set; }
    public Guid? QualityDecisionId { get; set; }
    public Guid BatchId { get; set; }
    public string? DiscrepancyReason { get; set; }
}

public sealed class MilkBatch : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string BatchNumber { get; set; }
    public Guid CentreId { get; set; }
    public MilkType MilkType { get; set; }
    public bool IsMixed { get; set; }
    public MilkBatchQualityStatus QualityStatus { get; set; }
    public decimal OriginalQuantityLitres { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public List<MilkBatchSource> Sources { get; set; } = [];
}

/// <summary>Explicit batch lineage; source collection references are retained even after splits and transfers.</summary>
public sealed class MilkBatchSource : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public Guid? MilkCollectionId { get; set; }
    public required string SourceType { get; set; }
    public Guid SourceReferenceId { get; set; }
    public decimal OriginalQuantityLitres { get; set; }
}

public sealed class MilkBatchMixingEvent : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    public Guid OutputBatchId { get; set; }
    public required string EventNumber { get; set; }
    public decimal QuantityLitres { get; set; }
    public MilkBatchQualityStatus QualityStatus { get; set; }
    public required string Reason { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateTimeOffset MixedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string MixedBy { get; set; }
    public List<MilkBatchMixingInput> Inputs { get; set; } = [];
}

public sealed class MilkBatchMixingInput : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MixingEventId { get; set; }
    public Guid BatchId { get; set; }
    public decimal QuantityLitres { get; set; }
}

/// <summary>Append-only stock ledger. Balance is derived from QuantityInLitres - QuantityOutLitres.</summary>
public sealed class MilkStockMovement : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public MilkStockMovementType MovementType { get; set; }
    public MilkStockLocationType LocationType { get; set; } = MilkStockLocationType.Tank;
    public Guid CentreId { get; set; }
    public Guid? TankId { get; set; }
    public Guid? TransferId { get; set; }
    public Guid BatchId { get; set; }
    public bool IsQuarantined { get; set; }
    public decimal QuantityInLitres { get; set; }
    public decimal QuantityOutLitres { get; set; }
    public required string SourceType { get; set; }
    public Guid SourceReferenceId { get; set; }
    public Guid SourceLineId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string PostedBy { get; set; }
    public string? AuditReference { get; set; }
}

public sealed class MilkTransfer : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string TransferNumber { get; set; }
    public MilkTransferType Type { get; set; }
    public MilkTransferStatus Status { get; set; } = MilkTransferStatus.PendingApproval;
    public Guid SourceCentreId { get; set; }
    public Guid SourceTankId { get; set; }
    public Guid DestinationCentreId { get; set; }
    public Guid DestinationTankId { get; set; }
    public decimal RequestedQuantityLitres { get; set; }
    public decimal DispatchedQuantityLitres { get; set; }
    public decimal ReceivedQuantityLitres { get; set; }
    public decimal DiscrepancyQuantityLitres { get; set; }
    public string? DiscrepancyReason { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ApprovalReason { get; set; }
    public DateTimeOffset? DispatchedAtUtc { get; set; }
    public string? DispatchedBy { get; set; }
    public DateTimeOffset? ReceivedAtUtc { get; set; }
    public string? ReceivedBy { get; set; }
    public DateTimeOffset? DiscrepancyResolvedAtUtc { get; set; }
    public string? DiscrepancyResolvedBy { get; set; }
    public string? Remarks { get; set; }
    public Guid IdempotencyKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<MilkTransferLine> Lines { get; set; } = [];
}

public sealed class MilkTransferLine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TransferId { get; set; }
    public Guid BatchId { get; set; }
    public decimal DispatchedQuantityLitres { get; set; }
    public decimal ReceivedQuantityLitres { get; set; }
    public decimal ReconciledLossQuantityLitres { get; set; }
}

public sealed class MilkDispatch : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DispatchNumber { get; set; }
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    public required string DestinationType { get; set; }
    public string? DestinationReference { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public decimal QuantityLitres { get; set; }
    public MilkDispatchStatus Status { get; set; } = MilkDispatchStatus.Draft;
    public DateTimeOffset? DispatchedAtUtc { get; set; }
    public string? DispatchedBy { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid IdempotencyKey { get; set; }
    public string? Remarks { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<MilkDispatchLine> Lines { get; set; } = [];
}

public sealed class MilkDispatchLine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DispatchId { get; set; }
    public Guid BatchId { get; set; }
    public decimal QuantityLitres { get; set; }
}

public sealed class TankTemperatureReading : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TankId { get; set; }
    public decimal TemperatureCelsius { get; set; }
    public DateTimeOffset MeasuredAtUtc { get; set; }
    public DateTimeOffset EnteredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string EnteredBy { get; set; }
    public TankTemperatureReadingSource Source { get; set; } = TankTemperatureReadingSource.Manual;
    public string? DeviceId { get; set; }
    public Guid? IdempotencyKey { get; set; }
    public Guid? CorrectsReadingId { get; set; }
    public string? CorrectionReason { get; set; }
    public string? Remarks { get; set; }
}

public sealed class TankMaintenanceRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TankId { get; set; }
    public TankMaintenanceStatus Status { get; set; } = TankMaintenanceStatus.InProgress;
    public string RequiredReason { get; set; } = "";
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string StartedBy { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? CompletedBy { get; set; }
    public DateOnly? NextScheduledCleaningDate { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TankCleaningRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TankId { get; set; }
    public Guid MaintenanceRecordId { get; set; }
    public TankCleaningType CleaningType { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? EndedAtUtc { get; set; }
    public required string OperatorUserId { get; set; }
    public string? Remarks { get; set; }
    public DateOnly? NextScheduledCleaningDate { get; set; }
}

public sealed class MilkStockAdjustment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public MilkStockAdjustmentType Type { get; set; }
    public MilkLossType? LossType { get; set; }
    public Guid CentreId { get; set; }
    public Guid? TankId { get; set; }
    public Guid? TransferId { get; set; }
    public Guid? BatchId { get; set; }
    public MilkType MilkType { get; set; }
    public decimal ExpectedQuantityLitres { get; set; }
    public decimal? CountedQuantityLitres { get; set; }
    public decimal QuantityLitres { get; set; }
    public required string Reason { get; set; }
    public ApprovalStatus Status { get; set; } = ApprovalStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public Guid IdempotencyKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
