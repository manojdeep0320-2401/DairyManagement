using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record FarmerSettlementListItem(Guid Id, DateOnly CycleStartDate, DateOnly CycleEndDate,
    FarmerSettlementStatus Status, decimal TotalMilkAmount, decimal PayableAmount, decimal PaidAmount, decimal OutstandingAmount);

public sealed record FarmerSettlementLineDetails(Guid MilkCollectionId, DateOnly CollectionDate, ShiftType ShiftType,
    MilkType MilkType, decimal QuantityLitres, decimal FatPercentage, decimal SNFPercentage, decimal RatePerLitre, decimal Amount,
    Guid? QualityDecisionId = null, decimal OriginalQuantityLitres = 0m,
    decimal RejectedQuantityLitres = 0m, decimal HeldQuantityLitres = 0m);

public sealed record FarmerCollectionReviewItem(Guid Id, Guid FarmerId, string FarmerCode, string FarmerName,
    DateOnly CollectionDate, ShiftType ShiftType, MilkType MilkType, decimal QuantityLitres,
    MilkPricingStatus PricingStatus, MilkCollectionStatus CollectionStatus, MilkCollectionSyncStatus SyncStatus,
    string? ReviewReasons, bool RequiresSettlementAddendum, string RowVersion);

public sealed record FarmerSettlementBlocker(Guid CollectionId, DateOnly CollectionDate, MilkPricingStatus PricingStatus,
    MilkCollectionStatus CollectionStatus, MilkCollectionSyncStatus SyncStatus, string Reason);

public sealed record FarmerSettlementAddendumDetails(Guid Id, Guid SettlementId, Guid FarmerId, Guid MilkCollectionId,
    Guid? FarmerLedgerEntryId,
    DateOnly CollectionDate, MilkType MilkType, decimal QuantityLitres, decimal FatPercentage,
    decimal SNFPercentage, decimal RatePerLitre, decimal Amount, string Reason, FarmerSettlementAddendumStatus Status,
    string RequestedBy, DateTimeOffset RequestedAtUtc, string? ReviewedBy, DateTimeOffset? ReviewedAtUtc,
    string? ReviewNotes, string RowVersion);

public sealed record FarmerSettlementDetails(Guid Id, Guid FarmerId, string TenantName, string FarmerCode, string FarmerName,
    DateOnly CycleStartDate, DateOnly CycleEndDate, FarmerSettlementStatus Status, decimal TotalMilkAmount,
    decimal ApprovedAddendumAmount, decimal PayableAmount,
    decimal PaidAmount, decimal OutstandingAmount, DateTimeOffset CreatedAtUtc, DateTimeOffset? FinalizedAtUtc,
    string RowVersion, IReadOnlyList<FarmerSettlementLineDetails> Lines,
    IReadOnlyList<FarmerSettlementBlocker> Blockers, IReadOnlyList<FarmerPaymentDetails> Payments,
    IReadOnlyList<FarmerSettlementAddendumDetails> Addenda,
    decimal AdvanceRecoveryAmount = 0m,
    IReadOnlyList<FarmerAdvanceRecoveryPreview>? ProposedAdvanceRecoveries = null,
    IReadOnlyList<FarmerAdvanceRecoveryDetails>? PostedAdvanceRecoveries = null,
    bool AdvanceRecoveryPreviewIsStale = false,
    decimal FarmerCreditRecoveryAmount = 0m,
    IReadOnlyList<FarmerCreditRecoveryPreview>? ProposedFarmerCreditRecoveries = null,
    IReadOnlyList<FarmerCreditRecoveryDetails>? PostedFarmerCreditRecoveries = null);

public sealed record RequestFarmerSettlementReversalRequest(
    [Required] Guid IdempotencyKey,
    [Required, StringLength(500, MinimumLength = 5)] string Reason,
    [Required] string ExpectedRowVersion);

public sealed record ReviewFarmerSettlementReversalRequest(
    bool Approve,
    [StringLength(500)] string? ReviewNotes,
    [Required] string ExpectedRowVersion);

public sealed record FarmerSettlementReversalDetails(Guid Id, Guid SettlementId, Guid FarmerId,
    string Reason, FarmerSettlementReversalStatus Status, string RequestedBy, DateTimeOffset RequestedAtUtc,
    string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string? ReviewNotes, string RowVersion);

public sealed record RequestFarmerSettlementAddendumRequest(
    [Required] Guid IdempotencyKey,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);

public sealed record ReviewFarmerSettlementAddendumRequest(
    bool Approve,
    [StringLength(500)] string? ReviewNotes,
    string? ExpectedRowVersion);

public sealed record RecordFarmerPaymentRequest(
    [Required] Guid IdempotencyKey,
    DateOnly PaymentDate,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [EnumDataType(typeof(FarmerPaymentMethod))] FarmerPaymentMethod PaymentMethod,
    [StringLength(120)] string? ReferenceNumber,
    [StringLength(500)] string? Remarks);

public sealed record RequestFarmerPaymentReversalRequest(
    [Required] Guid IdempotencyKey,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);

public sealed record ReviewFarmerPaymentReversalRequest(
    bool Approve,
    [StringLength(500)] string? ReviewNotes,
    string? ExpectedRowVersion);

public sealed record FarmerPaymentDetails(Guid Id, Guid SettlementId, DateOnly PaymentDate, decimal Amount,
    FarmerPaymentMethod PaymentMethod, string? ReferenceNumber, string? Remarks, FarmerPaymentStatus Status,
    decimal ReversedAmount, decimal NetAmount, string RecordedBy, DateTimeOffset CreatedAtUtc, string RowVersion);

public sealed record FarmerPaymentAdjustmentDetails(Guid Id, Guid FarmerPaymentId, Guid FarmerId,
    decimal Amount, string Reason, FarmerPaymentAdjustmentStatus Status, string RequestedBy,
    DateTimeOffset RequestedAtUtc, string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string? ReviewNotes, string RowVersion);

public sealed record ClearFarmerCollectionReviewRequest(
    [Required, StringLength(500, MinimumLength = 5)] string Reason,
    [Required] string ExpectedRowVersion);
