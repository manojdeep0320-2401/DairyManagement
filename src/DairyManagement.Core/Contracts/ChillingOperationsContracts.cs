using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record TenantChillingSettingsRequest(
    [Range(typeof(decimal), "-100", "100")] decimal? WarningMinimumCelsius,
    [Range(typeof(decimal), "-100", "100")] decimal? WarningMaximumCelsius,
    [Range(typeof(decimal), "-100", "100")] decimal? CriticalMinimumCelsius,
    [Range(typeof(decimal), "-100", "100")] decimal? CriticalMaximumCelsius,
    [Range(1, 10080)] int? StaleReadingAfterMinutes,
    [Range(1, 10080)] int? MissingReadingAfterMinutes);

public sealed record ChillingSettingsDetails(decimal? WarningMinimumCelsius, decimal? WarningMaximumCelsius,
    decimal? CriticalMinimumCelsius, decimal? CriticalMaximumCelsius, int? StaleReadingAfterMinutes,
    int? MissingReadingAfterMinutes, DateTimeOffset UpdatedAtUtc, string UpdatedBy);

public sealed record MilkReceiptSourceRequest(Guid? MilkCollectionId, [Required, StringLength(32)] string SourceType,
    Guid SourceReferenceId, MilkType MilkType, [Range(typeof(decimal), "0.001", "999999999.999")] decimal ReceivedQuantityLitres,
    [Range(typeof(decimal), "0", "999999999.999")] decimal AcceptedQuantityLitres,
    [Range(typeof(decimal), "0", "999999999.999")] decimal HeldQuantityLitres,
    [Range(typeof(decimal), "0", "999999999.999")] decimal RejectedQuantityLitres,
    [StringLength(500)] string? DiscrepancyReason);

public sealed record CreateMilkReceiptRequest(Guid IdempotencyKey, Guid CentreId, Guid TankId,
    [Required, StringLength(32)] string? ReceiptNumber, DateTimeOffset ReceivedAtUtc,
    [Required, MinLength(1)] IReadOnlyList<MilkReceiptSourceRequest> Sources, [StringLength(1000)] string? Remarks);

public sealed record MilkReceiptSourceDetails(Guid Id, Guid? MilkCollectionId, string SourceType, Guid SourceReferenceId,
    MilkType MilkType, decimal ReceivedQuantityLitres, decimal AcceptedQuantityLitres, decimal HeldQuantityLitres,
    decimal RejectedQuantityLitres, Guid BatchId, Guid? QualityDecisionId, string? DiscrepancyReason);

public sealed record MilkReceiptDetails(Guid Id, string ReceiptNumber, Guid CentreId, string CentreCode,
    Guid TankId, string TankCode, MilkReceiptStatus Status, MilkReceiptQualityStatus QualityStatus,
    decimal ReceivedQuantityLitres, DateTimeOffset ReceivedAtUtc, string ReceivedBy, string? Remarks,
    string RowVersion, IReadOnlyList<MilkReceiptSourceDetails> Sources);

public sealed record MilkTankStockDetails(Guid CentreId, string CentreCode, Guid TankId, string TankCode,
    string TankName, decimal CapacityLitres, decimal UsableQuantityLitres, decimal QuarantinedQuantityLitres,
    decimal TotalQuantityLitres, decimal AvailableCapacityLitres, decimal UtilizationPercent,
    bool IsActive, bool IsUnderMaintenance, MilkTankCompatibilityPolicy CompatibilityPolicy);

public sealed record MilkBatchDetails(Guid Id, string BatchNumber, Guid CentreId, string CentreCode,
    MilkType MilkType, bool IsMixed, MilkBatchQualityStatus QualityStatus, decimal OriginalQuantityLitres,
    decimal CurrentUsableQuantityLitres, decimal CurrentQuarantinedQuantityLitres, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<MilkBatchSourceDetails> Sources);
public sealed record MilkBatchSourceDetails(string SourceType, Guid SourceReferenceId, Guid? MilkCollectionId, decimal OriginalQuantityLitres);
public sealed record MilkBatchMixingInputRequest(Guid BatchId, [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres);
public sealed record MixMilkBatchesRequest(Guid IdempotencyKey, Guid CentreId, Guid TankId,
    [Required, MinLength(2)] IReadOnlyList<MilkBatchMixingInputRequest> Inputs,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record MilkBatchMixingDetails(Guid Id, string EventNumber, Guid OutputBatchId, string OutputBatchNumber,
    decimal QuantityLitres, bool IsMixed, MilkBatchQualityStatus QualityStatus, string Reason,
    DateTimeOffset MixedAtUtc, string MixedBy, IReadOnlyList<MilkBatchMixingInputRequest> Inputs);

public sealed record RecordTankTemperatureRequest(Guid? IdempotencyKey, [Range(typeof(decimal), "-100", "100")] decimal TemperatureCelsius,
    DateTimeOffset MeasuredAtUtc, [StringLength(100)] string? DeviceId, [StringLength(1000)] string? Remarks);
public sealed record CorrectTankTemperatureRequest(Guid IdempotencyKey, [Range(typeof(decimal), "-100", "100")] decimal CorrectedTemperatureCelsius,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record TankTemperatureReadingDetails(Guid Id, Guid TankId, decimal TemperatureCelsius,
    DateTimeOffset MeasuredAtUtc, DateTimeOffset EnteredAtUtc, string EnteredBy, TankTemperatureReadingSource Source,
    string? DeviceId, string? Remarks, string AlertLevel, Guid? CorrectsReadingId = null, string? CorrectionReason = null);

public sealed record CreateMilkTransferRequest(Guid IdempotencyKey, Guid SourceCentreId, Guid SourceTankId,
    Guid DestinationCentreId, Guid DestinationTankId,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres, [StringLength(1000)] string? Remarks);
public sealed record ReviewMilkTransferRequest(bool Approve, [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required, StringLength(24)] string ExpectedRowVersion);
public sealed record ReceiveMilkTransferRequest([Range(typeof(decimal), "0.001", "999999999.999")] decimal ReceivedQuantityLitres,
    bool IsFinalReceipt, [StringLength(500)] string? DiscrepancyReason, [Required, StringLength(24)] string ExpectedRowVersion);
public sealed record ResolveTransferDiscrepancyRequest(bool ApproveShortage, [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required, StringLength(24)] string ExpectedRowVersion);
public sealed record MilkTransferDetails(Guid Id, string TransferNumber, MilkTransferType Type, MilkTransferStatus Status,
    Guid SourceCentreId, string SourceCentreCode, Guid SourceTankId, string SourceTankCode,
    Guid DestinationCentreId, string DestinationCentreCode, Guid DestinationTankId, string DestinationTankCode,
    decimal RequestedQuantityLitres, decimal DispatchedQuantityLitres, decimal ReceivedQuantityLitres,
    decimal InTransitQuantityLitres, decimal DiscrepancyQuantityLitres, string? DiscrepancyReason,
    string RequestedBy, DateTimeOffset RequestedAtUtc, string? ApprovedBy, DateTimeOffset? ApprovedAtUtc,
    DateTimeOffset? DispatchedAtUtc, DateTimeOffset? ReceivedAtUtc, string? Remarks, string RowVersion);

public sealed record CreateMilkDispatchRequest(Guid IdempotencyKey, Guid CentreId, Guid TankId,
    [Required, StringLength(48)] string DestinationType, [StringLength(160)] string? DestinationReference,
    [StringLength(32)] string? VehicleNumber, [StringLength(120)] string? DriverName,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres, [StringLength(1000)] string? Remarks);
public sealed record MilkDispatchDetails(Guid Id, string DispatchNumber, Guid CentreId, string CentreCode,
    Guid TankId, string TankCode, string DestinationType, string? DestinationReference, string? VehicleNumber,
    string? DriverName, decimal QuantityLitres, MilkDispatchStatus Status, DateTimeOffset? DispatchedAtUtc,
    string? DispatchedBy, string? Remarks, string RowVersion, IReadOnlyList<MilkDispatchLineDetails> Lines);
public sealed record MilkDispatchLineDetails(Guid BatchId, string BatchNumber, MilkType MilkType, decimal QuantityLitres);

public sealed record CreateMilkStockAdjustmentRequest(Guid IdempotencyKey, Guid CentreId, Guid TankId,
    MilkStockAdjustmentType Type, MilkLossType? LossType, Guid? BatchId, MilkType MilkType,
    [Range(typeof(decimal), "0", "999999999.999")] decimal QuantityLitres,
    [Range(typeof(decimal), "0", "999999999.999")] decimal? CountedQuantityLitres,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record ReviewMilkStockAdjustmentRequest(bool Approve, [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required, StringLength(24)] string ExpectedRowVersion);
public sealed record MilkStockAdjustmentDetails(Guid Id, MilkStockAdjustmentType Type, MilkLossType? LossType,
    Guid CentreId, string CentreCode, Guid? TankId, string? TankCode, decimal ExpectedQuantityLitres,
    decimal? CountedQuantityLitres, decimal QuantityLitres, string Reason, ApprovalStatus Status,
    string RequestedBy, DateTimeOffset RequestedAtUtc, string? ApprovedBy, DateTimeOffset? ApprovedAtUtc,
    string? ReviewReason, string RowVersion);

public sealed record StartTankMaintenanceRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    TankCleaningType CleaningType, DateTimeOffset StartedAtUtc, DateOnly? NextScheduledCleaningDate, [StringLength(1000)] string? Remarks);
public sealed record CompleteTankMaintenanceRequest(DateTimeOffset EndedAtUtc, DateOnly? NextScheduledCleaningDate,
    [StringLength(1000)] string? Remarks, [Required, StringLength(24)] string ExpectedRowVersion);
public sealed record ReopenTankMaintenanceRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    TankCleaningType CleaningType, DateTimeOffset StartedAtUtc, DateOnly? NextScheduledCleaningDate,
    [StringLength(1000)] string? Remarks);
public sealed record TankMaintenanceDetails(Guid Id, Guid TankId, string TankCode, TankMaintenanceStatus Status,
    string Reason, DateTimeOffset StartedAtUtc, string StartedBy, DateTimeOffset? CompletedAtUtc,
    string? CompletedBy, TankCleaningType CleaningType, DateOnly? NextScheduledCleaningDate,
    string? Remarks, string RowVersion);

public sealed record ChillingAlertDetails(string AlertKey, string Type, string Severity, Guid CentreId,
    string CentreCode, Guid? TankId, string? TankCode, string Message, DateTimeOffset DetectedAtUtc);
public sealed record ChillingCentreDashboard(Guid CentreId, string CentreCode, string CentreName,
    decimal ReceivedTodayLitres, decimal AcceptedTodayLitres, decimal HeldTodayLitres, decimal RejectedTodayLitres,
    decimal UsableStockLitres, decimal QuarantinedStockLitres,
    decimal InTransitLitres, decimal DispatchedTodayLitres, decimal WastageTodayLitres,
    decimal CapacityLitres, decimal CapacityUsedLitres, decimal CapacityUtilizationPercent,
    int TemperatureExceptions, int PendingApprovals, int TransferDiscrepancies);
public sealed record ChillingReportRow(DateOnly BusinessDate, string CentreCode, string CentreName,
    decimal ReceivedLitres, decimal UsableLitres, decimal QuarantinedLitres, decimal DispatchedLitres,
    decimal InTransitLitres, decimal WastageLitres, decimal TransferLossLitres);
public sealed record StockReconciliationResult(Guid CentreId, Guid? TankId, decimal LedgerQuantityLitres,
    decimal UsableQuantityLitres, decimal QuarantinedQuantityLitres, decimal InTransitQuantityLitres,
    decimal CapacityLitres, decimal AvailableCapacityLitres, DateTimeOffset ReconciledAtUtc);
