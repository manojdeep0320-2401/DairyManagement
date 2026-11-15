using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CreateFarmerAdvanceRequest(
    [Required, StringLength(32, MinimumLength = 2)] string AdvanceTypeCode,
    [StringLength(80)] string? AdvanceTypeName,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal RequestedAmount,
    [Required, StringLength(500, MinimumLength = 5)] string Purpose,
    DateOnly RequestDate,
    [StringLength(500)] string? Remarks);

public sealed record UpdateFarmerAdvanceRequest(
    [Required, StringLength(32, MinimumLength = 2)] string AdvanceTypeCode,
    [StringLength(80)] string? AdvanceTypeName,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal RequestedAmount,
    [Required, StringLength(500, MinimumLength = 5)] string Purpose,
    DateOnly RequestDate,
    [StringLength(500)] string? Remarks,
    [Required] string ExpectedRowVersion);

public sealed record ReviewFarmerAdvanceRequest(
    bool Approve,
    decimal? ApprovedAmount,
    [StringLength(500)] string? Reason,
    [Required] string ExpectedRowVersion);

public sealed record RecordFarmerAdvanceDisbursementRequest(
    [Required] Guid IdempotencyKey,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [EnumDataType(typeof(FarmerAdvanceDisbursementMethod))] FarmerAdvanceDisbursementMethod PaymentMethod,
    DateOnly DisbursementDate,
    [StringLength(120)] string? TransactionReference,
    [StringLength(500)] string? Remarks);

public sealed record SetFarmerAdvanceRecoveryPlanRequest(
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal FixedRecoveryAmountPerCycle,
    DateOnly EffectiveCycleStart,
    [Required] string ExpectedRowVersion);

public sealed record RecordFarmerAdvanceRepaymentRequest(
    [Required] Guid IdempotencyKey,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [EnumDataType(typeof(FarmerAdvanceDisbursementMethod))] FarmerAdvanceDisbursementMethod PaymentMethod,
    DateOnly PaymentDate,
    [StringLength(120)] string? TransactionReference,
    [StringLength(500)] string? Remarks);

public sealed record RequestFarmerAdvanceReversalRequest(
    [Required] Guid IdempotencyKey,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);

public sealed record ReviewFarmerAdvanceReversalRequest(
    bool Approve,
    [StringLength(500)] string? ReviewNotes,
    [Required] string ExpectedRowVersion);

public sealed record FarmerAdvanceRecoveryDetails(
    Guid Id, Guid FarmerAdvanceId, Guid? FarmerSettlementId, DateOnly RecoveryDate, decimal Amount,
    FarmerAdvanceRecoverySource Source, Guid? SourceReferenceId, Guid? ReversalOfRecoveryId,
    FarmerAdvanceDisbursementMethod? PaymentMethod, string? TransactionReference, string? Remarks,
    DateTimeOffset PostedAtUtc, string CreatedBy);

public sealed record FarmerAdvancePlanDetails(Guid Id, decimal FixedRecoveryAmountPerCycle,
    DateOnly EffectiveCycleStart, DateTimeOffset CreatedAtUtc, string CreatedBy, string RowVersion);

public sealed record FarmerAdvanceDisbursementDetails(Guid Id, decimal Amount,
    FarmerAdvanceDisbursementMethod PaymentMethod, string? TransactionReference,
    DateOnly DisbursementDate, DateTimeOffset ConfirmedAtUtc, string ConfirmedBy);

public sealed record FarmerAdvanceDetails(
    Guid Id, Guid FarmerId, string FarmerCode, string FarmerName, string AdvanceNumber,
    string AdvanceTypeCode, string? AdvanceTypeName, decimal RequestedAmount, decimal? ApprovedAmount,
    decimal TotalDisbursed, decimal TotalRecovered, decimal OutstandingAmount, string Purpose,
    DateOnly RequestDate, string? Remarks, FarmerAdvanceStatus Status, DateTimeOffset CreatedAtUtc,
    string CreatedBy, DateTimeOffset? SubmittedAtUtc, DateTimeOffset? ApprovedAtUtc,
    string? ApprovedBy, string? ApprovalReason, DateTimeOffset? RejectedAtUtc, string? RejectedBy,
    string? RejectionReason, string RowVersion,
    IReadOnlyList<FarmerAdvanceDisbursementDetails> Disbursements,
    IReadOnlyList<FarmerAdvancePlanDetails> RecoveryPlans,
    IReadOnlyList<FarmerAdvanceRecoveryDetails> Recoveries);

public sealed record FarmerAdvanceListItem(Guid Id, Guid FarmerId, string FarmerCode, string FarmerName,
    string AdvanceNumber, string AdvanceTypeCode, decimal RequestedAmount, decimal? ApprovedAmount,
    decimal TotalDisbursed, decimal TotalRecovered, decimal OutstandingAmount,
    FarmerAdvanceStatus Status, DateOnly RequestDate);

public sealed record FarmerAdvancePage(IReadOnlyList<FarmerAdvanceListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record FarmerAdvanceBalance(Guid FarmerId, string FarmerCode, string FarmerName,
    decimal TotalDisbursed, decimal TotalRecovered, decimal OutstandingAmount, int ActiveAdvanceCount,
    DateTimeOffset AsOfUtc);

public sealed record FarmerAdvanceDashboardSummary(decimal TotalDisbursed, decimal TotalRecovered,
    decimal TotalOutstanding, int ActiveAdvanceCount, int FullyRecoveredCount, int OverdueAdvanceCount,
    DateTimeOffset AsOfUtc, decimal OverdueAmount = 0m, decimal UpcomingRecoveryAmount = 0m);

public sealed record FarmerAdvanceRecoveryPreview(Guid FarmerAdvanceId, string AdvanceNumber,
    DateTimeOffset OldestDisbursementAtUtc, decimal OutstandingBefore, decimal CycleLimit,
    decimal ProposedAmount, decimal OutstandingAfter);

public sealed record FarmerAdvanceRecoveryReportRow(Guid FarmerAdvanceId, string AdvanceNumber,
    Guid FarmerId, string FarmerCode, string FarmerName, Guid? FarmerSettlementId,
    DateOnly RecoveryDate, decimal Amount, FarmerAdvanceRecoverySource Source);

public sealed record FarmerAdvanceReversalDetails(Guid Id, Guid FarmerAdvanceId, Guid OriginalRecoveryId,
    decimal Amount, string Reason, FarmerAdvanceReversalStatus Status, string RequestedBy,
    DateTimeOffset RequestedAtUtc, string? ReviewedBy, DateTimeOffset? ReviewedAtUtc,
    string? ReviewNotes, string RowVersion);
