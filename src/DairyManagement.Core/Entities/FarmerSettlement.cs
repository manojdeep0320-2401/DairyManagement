namespace DairyManagement.Core.Entities;

public enum FarmerSettlementStatus
{
    Draft = 1,
    Finalized = 2,
    Reversed = 3
}

public sealed class FarmerSettlement : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public DateOnly CycleStartDate { get; set; }
    public DateOnly CycleEndDate { get; set; }
    public FarmerSettlementStatus Status { get; set; } = FarmerSettlementStatus.Draft;
    public decimal TotalMilkAmount { get; set; }
    /// <summary>Frozen advance recovery total posted when this settlement was finalized.</summary>
    public decimal AdvanceRecoveryAmount { get; set; }
    /// <summary>Frozen Module 9 feed and medicine credit recovery posted with this settlement.</summary>
    public decimal FarmerCreditRecoveryAmount { get; set; }
    public string? AdvanceRecoveryPreviewFingerprint { get; set; }
    public bool IsCurrent { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedBy { get; set; }
    public DateTimeOffset? FinalizedAtUtc { get; set; }
    public string? FinalizedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<FarmerSettlementLine> Lines { get; set; } = [];
}

/// <summary>Frozen source facts included in one settlement; final settlement lines cannot be edited.</summary>
public sealed class FarmerSettlementLine : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SettlementId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid? FarmerLedgerEntryId { get; set; }
    public Guid? MilkQualityDecisionId { get; set; }
    public MilkCollectionStatus OriginalCollectionStatus { get; set; } = MilkCollectionStatus.Recorded;
    public DateOnly CollectionDate { get; set; }
    public ShiftType ShiftType { get; set; }
    public MilkType MilkType { get; set; }
    public decimal QuantityLitres { get; set; }
    public decimal OriginalQuantityLitres { get; set; }
    public decimal RejectedQuantityLitres { get; set; }
    public decimal HeldQuantityLitres { get; set; }
    public bool QualityTestingRequired { get; set; }
    public decimal FatPercentage { get; set; }
    public decimal SNFPercentage { get; set; }
    public decimal RatePerLitre { get; set; }
    public decimal Amount { get; set; }
}

public enum FarmerSettlementReversalStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }

/// <summary>Immutable request/review trail for reversing a finalized settlement.</summary>
public sealed class FarmerSettlementReversal : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid SettlementId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string Reason { get; set; }
    public FarmerSettlementReversalStatus Status { get; set; } = FarmerSettlementReversalStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum FarmerPaymentMethod
{
    Cash = 1,
    Upi = 2,
    BankTransfer = 3,
    Other = 4
}

public enum FarmerPaymentStatus
{
    Recorded = 1,
    PartiallyReversed = 2,
    Reversed = 3
}

public sealed class FarmerPayment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid SettlementId { get; set; }
    public Guid FarmerLedgerEntryId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public FarmerPaymentMethod PaymentMethod { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Remarks { get; set; }
    public FarmerPaymentStatus Status { get; set; } = FarmerPaymentStatus.Recorded;
    public decimal ReversedAmount { get; set; }
    public required string RecordedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public enum FarmerPaymentAdjustmentStatus
{
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3
}

public enum FarmerSettlementAddendumStatus
{
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3
}

/// <summary>Owner-reviewed payable for a late collection; it never changes the finalized settlement snapshot.</summary>
public sealed class FarmerSettlementAddendum : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid SettlementId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid? FarmerLedgerEntryId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateOnly CollectionDate { get; set; }
    public MilkType MilkType { get; set; }
    public decimal QuantityLitres { get; set; }
    public decimal FatPercentage { get; set; }
    public decimal SNFPercentage { get; set; }
    public decimal RatePerLitre { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public FarmerSettlementAddendumStatus Status { get; set; } = FarmerSettlementAddendumStatus.PendingApproval;
    public byte[] ExpectedCollectionRowVersion { get; set; } = [];
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable request/review record for a partial or full payment reversal.</summary>
public sealed class FarmerPaymentAdjustment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid FarmerPaymentId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public FarmerPaymentAdjustmentStatus Status { get; set; } = FarmerPaymentAdjustmentStatus.PendingApproval;
    public Guid? ReversalLedgerEntryId { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
