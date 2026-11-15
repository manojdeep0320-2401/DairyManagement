namespace DairyManagement.Core.Entities;

public enum FarmerAdvanceStatus
{
    Draft = 1,
    Submitted = 2,
    Approved = 3,
    PartiallyDisbursed = 4,
    Disbursed = 5,
    PartiallyRecovered = 6,
    Recovered = 7,
    Rejected = 8,
    Cancelled = 9
}

public enum FarmerAdvanceDisbursementMethod { Cash = 1, Upi = 2, BankTransfer = 3, Other = 4 }
public enum FarmerAdvanceRecoverySource { SettlementDeduction = 1, ManualRepayment = 2, Reversal = 3 }
public enum FarmerAdvanceReversalStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }

/// <summary>Request and approval metadata only. Principal balance is derived from posted transactions.</summary>
public sealed class FarmerAdvance : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public required string AdvanceNumber { get; set; }
    public required string AdvanceTypeCode { get; set; }
    public string? AdvanceTypeName { get; set; }
    public decimal RequestedAmount { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public required string Purpose { get; set; }
    public DateOnly RequestDate { get; set; }
    public string? Remarks { get; set; }
    public FarmerAdvanceStatus Status { get; set; } = FarmerAdvanceStatus.Draft;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ApprovedBy { get; set; }
    public string? ApprovalReason { get; set; }
    public DateTimeOffset? RejectedAtUtc { get; set; }
    public string? RejectedBy { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public string? CancelledBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>One confirmed tranche. Multiple tranches are allowed up to the approved principal.</summary>
public sealed class FarmerAdvanceDisbursement : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid FarmerAdvanceId { get; set; }
    public decimal Amount { get; set; }
    public FarmerAdvanceDisbursementMethod PaymentMethod { get; set; }
    public string? TransactionReference { get; set; }
    public DateOnly DisbursementDate { get; set; }
    public DateTimeOffset ConfirmedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string ConfirmedBy { get; set; }
    public Guid IdempotencyKey { get; set; }
    public Guid FarmerLedgerEntryId { get; set; }
}

/// <summary>Append-only effective-dated fixed recovery policy for an approved advance.</summary>
public sealed class FarmerAdvanceRecoveryPlan : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid FarmerAdvanceId { get; set; }
    public decimal FixedRecoveryAmountPerCycle { get; set; }
    public DateOnly EffectiveCycleStart { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Posted settlement deduction, manual repayment, or approved compensating reversal.</summary>
public sealed class FarmerAdvanceRecovery : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid FarmerAdvanceId { get; set; }
    public Guid? FarmerSettlementId { get; set; }
    public DateOnly RecoveryDate { get; set; }
    public decimal Amount { get; set; }
    public FarmerAdvanceRecoverySource Source { get; set; }
    public Guid? SourceReferenceId { get; set; }
    public Guid? ReversalOfRecoveryId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public FarmerAdvanceDisbursementMethod? PaymentMethod { get; set; }
    public string? TransactionReference { get; set; }
    public string? Remarks { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public Guid? FarmerLedgerEntryId { get; set; }
}

/// <summary>Pending request only; approval creates an immutable compensating recovery row.</summary>
public sealed class FarmerAdvanceReversalRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid FarmerAdvanceId { get; set; }
    public Guid OriginalRecoveryId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public FarmerAdvanceReversalStatus Status { get; set; } = FarmerAdvanceReversalStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public Guid? ReversalRecoveryId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
