namespace DairyManagement.Core.Entities;

public enum WorkerType { Collector = 1, Driver = 2, ChillingOperator = 3, QualityOperator = 4, Supervisor = 5, Accountant = 6, Other = 7 }
public enum WorkerEmploymentStatus { Active = 1, OnLeave = 2, Inactive = 3, Terminated = 4 }
public enum WorkerAttendanceStatus { Present = 1, Absent = 2, HalfDay = 3, OnLeave = 4, Holiday = 5, WeeklyOff = 6, PendingReview = 7 }
public enum WorkerAttendanceMethod { Manual = 1, Gps = 2 }
public enum WorkerAttendanceEventType { CheckIn = 1, CheckOut = 2, Correction = 3 }
public enum WorkerAttendanceCorrectionStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }
public enum WorkerLocationPermissionStatus { NotRequested = 1, Granted = 2, Denied = 3, Unavailable = 4, Stale = 5, Inaccurate = 6 }
public enum WorkerGpsPolicy { Optional = 1, RequireWhenAvailable = 2, Strict = 3 }
public enum WorkerAssignmentKind { Centre = 1, Route = 2 }
public enum WorkerLeaveRequestStatus { PendingApproval = 1, Approved = 2, Rejected = 3, Cancelled = 4 }
public enum WorkerLeaveDuration { FullDay = 1, HalfDay = 2 }
public enum WorkerOvertimeStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }
public enum WorkerIncentiveStatus { Draft = 1, PendingApproval = 2, Approved = 3, Reversed = 4 }
public enum WorkerIncentiveRuleStatus { Draft = 1, Approved = 2, Retired = 3 }
public enum WorkerCompensationType { MonthlySalary = 1, DailyWage = 2 }
public enum WorkerPayrollStatus { Draft = 1, PendingApproval = 2, Approved = 3, PartiallyPaid = 4, Paid = 5, Cancelled = 6 }
public enum WorkerPaymentMethod { Cash = 1, Upi = 2, BankTransfer = 3, Other = 4 }
public enum WorkerPaymentStatus { Posted = 1, Reversed = 2 }
public enum WorkerCollectionExclusionStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }
public enum WorkerPayrollAdjustmentStatus { PendingApproval = 1, Approved = 2, Rejected = 3, Posted = 4 }
public enum WorkerPayrollAdjustmentKind { Allowance = 1, Deduction = 2, PostPayrollCorrection = 3 }

public sealed class Worker : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string WorkerCode { get; set; }
    public required string FullName { get; set; }
    public required string MobileNumber { get; set; }
    public string? Email { get; set; }
    public WorkerType WorkerType { get; set; }
    public string? ApplicationUserId { get; set; }
    public Guid? CollectorId { get; set; }
    public Guid? PrimaryCentreId { get; set; }
    public DateOnly JoiningDate { get; set; }
    public DateOnly? LeavingDate { get; set; }
    public WorkerEmploymentStatus EmploymentStatus { get; set; } = WorkerEmploymentStatus.Active;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerWorksiteAssignment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public WorkerAssignmentKind Kind { get; set; }
    public Guid? CentreId { get; set; }
    public Guid? RouteId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public required string AssignedBy { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkShift : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string ShiftCode { get; set; }
    public required string ShiftName { get; set; }
    public TimeOnly StartLocalTime { get; set; }
    public TimeOnly EndLocalTime { get; set; }
    public bool IsOvernight { get; set; }
    public int GracePeriodMinutes { get; set; } = 10;
    public bool IsActive { get; set; } = true;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerShiftAssignment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid ShiftId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool AllowMultipleShifts { get; set; }
    public required string AssignedBy { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerShiftOccurrence : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid ShiftAssignmentId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset EndsAtUtc { get; set; }
    public bool IsAbsenceFinalized { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantWorkforceSettings : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public WorkerGpsPolicy GpsPolicy { get; set; } = WorkerGpsPolicy.Optional;
    public bool AllowManualFallbackWhenGpsUnavailable { get; set; } = true;
    public decimal MaximumGpsAccuracyMeters { get; set; } = 100m;
    public int MaximumGpsAgeMinutes { get; set; } = 5;
    public decimal? WorksiteGeofenceRadiusMeters { get; set; }
    public int AbsenceCutoffAfterShiftEndMinutes { get; set; } = 120;
    public int GpsRetentionDays { get; set; } = 90;
    public decimal HalfDayMinimumWorkedRatio { get; set; } = 0.5m;
    public decimal OvertimeHourlyRateMultiplier { get; set; } = 1m;
    public int OvertimeRoundingMinutes { get; set; } = 15;
    /// <summary>Seven characters, Monday through Sunday; 1 means scheduled workday.</summary>
    public string WorkingDaysMask { get; set; } = "1111110";
    public bool PaidHolidaysCountAsPayableDay { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerAttendance : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid ShiftOccurrenceId { get; set; }
    public WorkerAttendanceStatus Status { get; set; } = WorkerAttendanceStatus.PendingReview;
    public WorkerAttendanceMethod? CheckInMethod { get; set; }
    public WorkerAttendanceMethod? CheckOutMethod { get; set; }
    public DateTimeOffset? CheckInAtUtc { get; set; }
    public DateTimeOffset? CheckOutAtUtc { get; set; }
    public int? WorkedMinutes { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyDepartureMinutes { get; set; }
    public int OvertimeMinutes { get; set; }
    public string? Remarks { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerAttendanceEvent : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid AttendanceId { get; set; }
    public WorkerAttendanceEventType EventType { get; set; }
    public WorkerAttendanceMethod Method { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClientReportedAtUtc { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? AccuracyMeters { get; set; }
    public DateTimeOffset? LocationCapturedAtUtc { get; set; }
    public WorkerLocationPermissionStatus LocationPermissionStatus { get; set; }
    public string? DeviceId { get; set; }
    public string? Remarks { get; set; }
    public string PerformedBy { get; set; } = "";
}

/// <summary>Audits removal of expired worker location fields while keeping the attendance event itself immutable.</summary>
public sealed class WorkerAttendanceLocationScrubAudit : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid AttendanceEventId { get; set; }
    public int RetentionDays { get; set; }
    public DateTimeOffset ScrubbedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string ScrubbedBy { get; set; } = "System";
}

public sealed class WorkerAttendanceCorrectionRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid AttendanceId { get; set; }
    public required string OriginalSnapshotJson { get; set; }
    public required string ProposedSnapshotJson { get; set; }
    public required string Reason { get; set; }
    public WorkerAttendanceCorrectionStatus Status { get; set; } = WorkerAttendanceCorrectionStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public bool RequiresPayrollAdjustment { get; set; }
    public byte[] ExpectedAttendanceRowVersion { get; set; } = [];
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerLeaveType : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public bool IsPaid { get; set; }
    public decimal AnnualEntitlementDays { get; set; }
    public bool AllowHalfDay { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WorkerLeaveRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public WorkerLeaveDuration Duration { get; set; }
    public decimal RequestedDays { get; set; }
    public required string Reason { get; set; }
    public WorkerLeaveRequestStatus Status { get; set; } = WorkerLeaveRequestStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerLeaveBalanceEntry : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public decimal DaysDelta { get; set; }
    public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    public required string Reason { get; set; }
    public required string PostedBy { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WorkerHoliday : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public required string Name { get; set; }
    public bool IsPaid { get; set; }
    public string? CentreScopeJson { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WorkerOvertimeRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid AttendanceId { get; set; }
    public int RequestedMinutes { get; set; }
    public int ApprovedMinutes { get; set; }
    public WorkerOvertimeStatus Status { get; set; } = WorkerOvertimeStatus.PendingApproval;
    public required string Reason { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerIncentiveRule : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string RuleCode { get; set; }
    public required string Name { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal RatePerAcceptedLitre { get; set; }
    public bool IncludeUntestedCollections { get; set; }
    public WorkerIncentiveRuleStatus Status { get; set; } = WorkerIncentiveRuleStatus.Draft;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerIncentiveCalculation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid RuleId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public WorkerIncentiveStatus Status { get; set; } = WorkerIncentiveStatus.PendingApproval;
    public decimal AcceptedLitres { get; set; }
    public decimal Amount { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerIncentiveCalculationLine : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid CalculationId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid? QualityDecisionId { get; set; }
    public decimal EligibleLitres { get; set; }
    public decimal RatePerLitre { get; set; }
    public decimal Amount { get; set; }
    public string SnapshotJson { get; set; } = "{}";
}

/// <summary>Owner-reviewed exclusion for a collection with no native cancellation state in the original milk ledger.</summary>
public sealed class WorkerCollectionIncentiveExclusion : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public WorkerCollectionExclusionStatus Status { get; set; } = WorkerCollectionExclusionStatus.PendingApproval;
    public required string Reason { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerIncentiveAdjustment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid CalculationId { get; set; }
    public decimal AmountDelta { get; set; }
    public required string Reason { get; set; }
    public WorkerPayrollAdjustmentStatus Status { get; set; } = WorkerPayrollAdjustmentStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerCompensationRateHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid WorkerId { get; set; }
    public WorkerCompensationType Type { get; set; }
    public decimal RateAmount { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public required string CurrencyCode { get; set; } = "INR";
    public required string ChangeReason { get; set; }
    public required string ChangedBy { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WorkerPayrollPeriod : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public WorkerPayrollStatus Status { get; set; } = WorkerPayrollStatus.Draft;
    public Guid IdempotencyKey { get; set; }
    public decimal TotalGross { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNet { get; set; }
    public decimal TotalPaid { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Append-only approval decision for an immutable payroll snapshot.</summary>
public sealed class WorkerPayrollApproval : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PayrollPeriodId { get; set; }
    public required string ApprovedBy { get; set; }
    public DateTimeOffset ApprovedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string Reason { get; set; }
    public string SnapshotHash { get; set; } = "";
}

public sealed class WorkerPayrollLine : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PayrollPeriodId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid CompensationRateId { get; set; }
    public WorkerCompensationType CompensationType { get; set; }
    public decimal BaseRate { get; set; }
    public decimal ScheduledDays { get; set; }
    public decimal PayableDays { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public int ApprovedOvertimeMinutes { get; set; }
    public decimal OvertimeAmount { get; set; }
    public decimal IncentiveAmount { get; set; }
    public decimal Allowances { get; set; }
    public decimal Deductions { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal NetAmount { get; set; }
    public required string CalculationSnapshotJson { get; set; }
}

public sealed class WorkerPayrollAdjustment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PayrollPeriodId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid? SourceCorrectionId { get; set; }
    public WorkerPayrollAdjustmentKind Kind { get; set; }
    public decimal AmountDelta { get; set; }
    public required string Reason { get; set; }
    public WorkerPayrollAdjustmentStatus Status { get; set; } = WorkerPayrollAdjustmentStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkerPayrollPayment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PayrollPeriodId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public decimal Amount { get; set; }
    public WorkerPaymentMethod Method { get; set; }
    public string? PaymentReference { get; set; }
    public DateOnly PaymentDate { get; set; }
    public WorkerPaymentStatus Status { get; set; } = WorkerPaymentStatus.Posted;
    public required string RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReversalReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
