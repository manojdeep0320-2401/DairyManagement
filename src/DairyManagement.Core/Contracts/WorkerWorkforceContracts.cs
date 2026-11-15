using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CreateWorkerRequest(
    [Required, StringLength(32, MinimumLength = 2)] string WorkerCode,
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [Required, StringLength(32)] string MobileNumber,
    [EmailAddress, StringLength(256)] string? Email,
    WorkerType WorkerType,
    string? ApplicationUserId,
    Guid? CollectorId,
    Guid? PrimaryCentreId,
    DateOnly JoiningDate);

public sealed record UpdateWorkerRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [Required, StringLength(32)] string MobileNumber,
    [EmailAddress, StringLength(256)] string? Email,
    WorkerType WorkerType,
    Guid? PrimaryCentreId,
    WorkerEmploymentStatus EmploymentStatus,
    DateOnly? LeavingDate,
    [Required] string ExpectedRowVersion);

public sealed record WorkerListItem(Guid Id, string WorkerCode, string FullName, string MobileNumber, string? Email,
    WorkerType WorkerType, WorkerEmploymentStatus EmploymentStatus, Guid? CollectorId, string? IdentityUserId,
    Guid? PrimaryCentreId, string? PrimaryCentreCode, DateOnly JoiningDate);
public sealed record WorkerPage(IReadOnlyList<WorkerListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record WorkerDetails(WorkerListItem Worker, string RowVersion, IReadOnlyList<WorkerWorksiteAssignmentDetails> Assignments,
    IReadOnlyList<WorkerCompensationRateDetails> CompensationHistory);

public sealed record WorkerWorksiteAssignmentRequest(Guid WorkerId, WorkerAssignmentKind Kind, Guid? CentreId, Guid? RouteId,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo);
public sealed record WorkerWorksiteAssignmentDetails(Guid Id, Guid WorkerId, WorkerAssignmentKind Kind, Guid? CentreId,
    string? CentreCode, Guid? RouteId, string? RouteCode, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string AssignedBy, DateTimeOffset AssignedAtUtc, string RowVersion);

public sealed record CreateWorkShiftRequest([Required, StringLength(24)] string ShiftCode,
    [Required, StringLength(100)] string ShiftName, TimeOnly StartLocalTime, TimeOnly EndLocalTime,
    bool IsOvernight, [Range(0, 360)] int GracePeriodMinutes);
public sealed record WorkShiftDetails(Guid Id, string ShiftCode, string ShiftName, TimeOnly StartLocalTime,
    TimeOnly EndLocalTime, bool IsOvernight, int GracePeriodMinutes, bool IsActive, string RowVersion);
public sealed record WorkerShiftAssignmentRequest(Guid WorkerId, Guid ShiftId, DateOnly EffectiveFrom,
    DateOnly? EffectiveTo, bool AllowMultipleShifts);
public sealed record WorkerShiftAssignmentDetails(Guid Id, Guid WorkerId, string WorkerName, Guid ShiftId,
    string ShiftName, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool AllowMultipleShifts, string RowVersion);

public sealed record TenantWorkforceSettingsRequest(WorkerGpsPolicy GpsPolicy, bool AllowManualFallbackWhenGpsUnavailable,
    [Range(typeof(decimal), "1", "5000")] decimal MaximumGpsAccuracyMeters,
    [Range(1, 1440)] int MaximumGpsAgeMinutes,
    [Range(typeof(decimal), "1", "10000")] decimal? WorksiteGeofenceRadiusMeters,
    [Range(0, 1440)] int AbsenceCutoffAfterShiftEndMinutes,
    [Range(1, 3650)] int GpsRetentionDays,
    [Range(typeof(decimal), "0.1", "0.9")] decimal HalfDayMinimumWorkedRatio,
    [Range(typeof(decimal), "0.1", "5")] decimal OvertimeHourlyRateMultiplier,
    [Range(1, 60)] int OvertimeRoundingMinutes, string WorkingDaysMask = "1111110",
    bool PaidHolidaysCountAsPayableDay = true);
public sealed record TenantWorkforceSettingsDetails(WorkerGpsPolicy GpsPolicy, bool AllowManualFallbackWhenGpsUnavailable,
    decimal MaximumGpsAccuracyMeters, int MaximumGpsAgeMinutes, decimal? WorksiteGeofenceRadiusMeters,
    int AbsenceCutoffAfterShiftEndMinutes, int GpsRetentionDays, decimal HalfDayMinimumWorkedRatio,
    decimal OvertimeHourlyRateMultiplier, int OvertimeRoundingMinutes, DateTimeOffset UpdatedAtUtc, string UpdatedBy,
    string WorkingDaysMask = "1111110", bool PaidHolidaysCountAsPayableDay = true);

public sealed record RecordWorkerAttendanceEventRequest(Guid IdempotencyKey, WorkerAttendanceMethod Method,
    DateTimeOffset? ClientReportedAtUtc, decimal? Latitude, decimal? Longitude, decimal? AccuracyMeters,
    DateTimeOffset? LocationCapturedAtUtc, WorkerLocationPermissionStatus LocationPermissionStatus,
    [StringLength(100)] string? DeviceId, [StringLength(500)] string? Remarks);
public sealed record WorkerAttendanceDetails(Guid Id, Guid WorkerId, string WorkerCode, string WorkerName,
    Guid ShiftOccurrenceId, DateOnly BusinessDate, string ShiftName, DateTimeOffset ShiftStartsAtUtc,
    DateTimeOffset ShiftEndsAtUtc, DateTimeOffset? CheckInAtUtc, DateTimeOffset? CheckOutAtUtc,
    WorkerAttendanceStatus Status, WorkerAttendanceMethod? CheckInMethod, WorkerAttendanceMethod? CheckOutMethod,
    int? WorkedMinutes, int LateMinutes, int EarlyDepartureMinutes, int OvertimeMinutes,
    string? Remarks, string RowVersion, IReadOnlyList<WorkerAttendanceEventDetails> Events);
public sealed record WorkerAttendanceEventDetails(Guid Id, WorkerAttendanceEventType EventType,
    WorkerAttendanceMethod Method, DateTimeOffset ReceivedAtUtc, decimal? Latitude, decimal? Longitude,
    decimal? AccuracyMeters, DateTimeOffset? LocationCapturedAtUtc, WorkerLocationPermissionStatus PermissionStatus,
    string? DeviceId, string? Remarks);
public sealed record AttendanceCorrectionRequest(DateTimeOffset? ProposedCheckInAtUtc, DateTimeOffset? ProposedCheckOutAtUtc,
    WorkerAttendanceStatus ProposedStatus, [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedRowVersion);
public sealed record AttendanceCorrectionDetails(Guid Id, Guid AttendanceId, string WorkerName,
    string OriginalSnapshotJson, string ProposedSnapshotJson, string Reason, WorkerAttendanceCorrectionStatus Status,
    string RequestedBy, DateTimeOffset RequestedAtUtc, string? ReviewedBy, DateTimeOffset? ReviewedAtUtc,
    string? ReviewReason, bool RequiresPayrollAdjustment, string RowVersion);
public sealed record ReviewAttendanceCorrectionRequest(bool Approve,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, bool PayrollImpactReviewed,
    [Required] string ExpectedRowVersion);
public sealed record ReviewWorkerAttendanceRequest(WorkerAttendanceStatus Status,
    [StringLength(500)] string? Remarks, [Required] string ExpectedRowVersion);

public sealed record CreateWorkerLeaveTypeRequest([Required, StringLength(24)] string Code,
    [Required, StringLength(100)] string Name, bool IsPaid, [Range(0, 366)] decimal AnnualEntitlementDays,
    bool AllowHalfDay, DateOnly EffectiveFrom, DateOnly? EffectiveTo);
public sealed record WorkerLeaveTypeDetails(Guid Id, string Code, string Name, bool IsPaid,
    decimal AnnualEntitlementDays, bool AllowHalfDay, bool IsActive, DateOnly EffectiveFrom, DateOnly? EffectiveTo);
public sealed record CreateWorkerLeaveRequest(Guid WorkerId, Guid LeaveTypeId, DateOnly StartDate, DateOnly EndDate,
    WorkerLeaveDuration Duration, [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record WorkerLeaveDetails(Guid Id, Guid WorkerId, string WorkerName, Guid LeaveTypeId,
    string LeaveTypeName, DateOnly StartDate, DateOnly EndDate, WorkerLeaveDuration Duration, decimal RequestedDays,
    bool IsPaid, WorkerLeaveRequestStatus Status, string Reason, string RequestedBy, DateTimeOffset RequestedAtUtc,
    string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string? ReviewReason, string RowVersion);
public sealed record ReviewWorkerLeaveRequest(bool Approve,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, [Required] string ExpectedRowVersion);
public sealed record CreateWorkerHolidayRequest(DateOnly BusinessDate, [Required, StringLength(100)] string Name,
    bool IsPaid, Guid? CentreId);

public sealed record CreateWorkerIncentiveRuleRequest([Required, StringLength(24)] string RuleCode,
    [Required, StringLength(120)] string Name, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    [Range(typeof(decimal), "0", "999999999.99")] decimal RatePerAcceptedLitre, bool IncludeUntestedCollections);
public sealed record WorkerIncentiveRuleDetails(Guid Id, string RuleCode, string Name, DateOnly EffectiveFrom,
    DateOnly? EffectiveTo, decimal RatePerAcceptedLitre, bool IncludeUntestedCollections,
    WorkerIncentiveRuleStatus Status, string? ApprovedBy, DateTimeOffset? ApprovedAtUtc, string RowVersion);
public sealed record CalculateWorkerIncentivesRequest(Guid WorkerId, DateOnly PeriodStart, DateOnly PeriodEnd,
    Guid IdempotencyKey);
public sealed record WorkerIncentiveCalculationDetails(Guid Id, Guid WorkerId, string WorkerName, Guid RuleId,
    string RuleCode, DateOnly PeriodStart, DateOnly PeriodEnd, WorkerIncentiveStatus Status,
    decimal AcceptedLitres, decimal Amount, string? ApprovedBy, DateTimeOffset? ApprovedAtUtc,
    string RowVersion, IReadOnlyList<WorkerIncentiveLineDetails> Lines,
    IReadOnlyList<WorkerIncentiveAdjustmentDetails>? Adjustments = null);
public sealed record WorkerIncentiveLineDetails(Guid MilkCollectionId, Guid? QualityDecisionId,
    decimal EligibleLitres, decimal RatePerLitre, decimal Amount);
public sealed record ReviewWorkerIncentiveRequest(bool Approve,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, [Required] string ExpectedRowVersion);

public sealed record SetWorkerCompensationRequest(Guid WorkerId, WorkerCompensationType Type,
    [Range(typeof(decimal), "0.01", "999999999.99")] decimal RateAmount,
    DateOnly EffectiveFrom, [Required, StringLength(500, MinimumLength = 3)] string ChangeReason);
public sealed record WorkerCompensationRateDetails(Guid Id, Guid WorkerId, WorkerCompensationType Type,
    decimal RateAmount, string CurrencyCode, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string ChangedBy, DateTimeOffset ChangedAtUtc);
public sealed record GenerateWorkerPayrollRequest(int Year, int Month, Guid IdempotencyKey);
public sealed record WorkerPayrollLineDetails(Guid WorkerId, string WorkerCode, string WorkerName,
    WorkerCompensationType CompensationType, decimal BaseRate, decimal ScheduledDays, decimal PayableDays,
    decimal PaidLeaveDays, decimal UnpaidLeaveDays, int ApprovedOvertimeMinutes, decimal OvertimeAmount,
    decimal IncentiveAmount, decimal Allowances, decimal Deductions, decimal GrossAmount, decimal NetAmount);
public sealed record WorkerPayrollDetails(Guid Id, int Year, int Month, DateOnly PeriodStart, DateOnly PeriodEnd,
    WorkerPayrollStatus Status, decimal TotalGross, decimal TotalDeductions, decimal TotalNet, decimal TotalPaid,
    string CreatedBy, DateTimeOffset CreatedAtUtc, string? ApprovedBy, DateTimeOffset? ApprovedAtUtc,
    string RowVersion, IReadOnlyList<WorkerPayrollLineDetails> Lines,
    IReadOnlyList<WorkerPayrollPaymentDetails>? Payments = null,
    IReadOnlyList<WorkerPayrollAdjustmentDetails>? Adjustments = null);
public sealed record ApproveWorkerPayrollRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedRowVersion);
public sealed record RecordWorkerPayrollPaymentRequest(Guid IdempotencyKey, Guid WorkerId,
    [Range(typeof(decimal), "0.01", "999999999.99")] decimal Amount, WorkerPaymentMethod Method,
    [StringLength(120)] string? PaymentReference, DateOnly PaymentDate);
public sealed record WorkerPayrollPaymentDetails(Guid Id, Guid PayrollPeriodId, Guid WorkerId,
    decimal Amount, WorkerPaymentMethod Method, string? PaymentReference, DateOnly PaymentDate,
    WorkerPaymentStatus Status, string RecordedBy, DateTimeOffset RecordedAtUtc, string? ReversalReason = null);
public sealed record WorkerAttendanceReportRow(Guid WorkerId, string WorkerCode, string WorkerName,
    string? CentreCode, string? RouteCode, int PresentDays, int HalfDays, int AbsentDays,
    int LeaveDays, int LateCount, int TotalLateMinutes, int OvertimeMinutes);
public sealed record WorkerPerformanceReportRow(Guid WorkerId, string WorkerCode, string WorkerName,
    string? RouteCode, string? CentreCode, int CollectionCount, int UniqueFarmers,
    decimal CollectedLitres, decimal QualityAcceptedLitres, int CorrectionCount);

public sealed record WorkerLeaveBalanceDetails(Guid WorkerId, Guid LeaveTypeId, string LeaveTypeName,
    int Year, decimal AnnualEntitlementDays, decimal UsedDays, decimal PendingDays, decimal RemainingDays);
public sealed record WorkerHolidayDetails(Guid Id, DateOnly BusinessDate, string Name, bool IsPaid, Guid? CentreId);
public sealed record WorkerWorkforceDashboard(DateOnly BusinessDate, int ActiveWorkers, int ScheduledWorkers,
    int CheckedIn, int CheckedOut, int Absent, int PendingReview, int PendingLeaveRequests,
    int PendingCorrections, decimal ApprovedIncentivesThisMonth, decimal PayrollOutstanding);
public sealed record CreateWorkerPayrollAdjustmentRequest(Guid WorkerId, WorkerPayrollAdjustmentKind Kind,
    [Range(typeof(decimal), "0.01", "999999999.99")] decimal Amount,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record WorkerPayrollAdjustmentDetails(Guid Id, Guid PayrollPeriodId, Guid WorkerId,
    WorkerPayrollAdjustmentKind Kind, decimal AmountDelta, string Reason, WorkerPayrollAdjustmentStatus Status,
    string RequestedBy, DateTimeOffset RequestedAtUtc, string? ApprovedBy, DateTimeOffset? ApprovedAtUtc,
    string RowVersion = "");
public sealed record ReviewWorkerPayrollAdjustmentRequest(bool Approve,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, [Required] string ExpectedRowVersion);
public sealed record CreateWorkerIncentiveAdjustmentRequest(decimal AmountDelta,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record WorkerOvertimeDetails(Guid Id, Guid AttendanceId, int RequestedMinutes, int ApprovedMinutes,
    WorkerOvertimeStatus Status, string Reason, string RequestedBy, DateTimeOffset RequestedAtUtc,
    string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string? ReviewReason, string RowVersion);
public sealed record WorkerIncentiveAdjustmentDetails(Guid Id, Guid CalculationId, decimal AmountDelta,
    string Reason, WorkerPayrollAdjustmentStatus Status, string RequestedBy, DateTimeOffset RequestedAtUtc,
    string? ApprovedBy, DateTimeOffset? ApprovedAtUtc, string RowVersion = "");
public sealed record WorkerCollectionIncentiveExclusionRequest([Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record ReviewWorkerCollectionExclusionRequest(bool Approve,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, [Required] string ExpectedRowVersion);
public sealed record WorkerCollectionIncentiveExclusionDetails(Guid Id, Guid MilkCollectionId,
    WorkerCollectionExclusionStatus Status, string Reason, string RequestedBy, DateTimeOffset RequestedAtUtc,
    string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string? ReviewReason, string RowVersion);
