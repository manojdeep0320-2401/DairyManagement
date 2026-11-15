using DairyManagement.Core.Contracts;

namespace DairyManagement.Web.ViewModels;

public sealed record WorkforceDashboardPageViewModel(WorkerWorkforceDashboard Dashboard, DateOnly BusinessDate);
public sealed record WorkforceWorkersPageViewModel(WorkerPage Page, string? Search, bool? ActiveOnly);
public sealed record WorkforceShiftsPageViewModel(IReadOnlyList<WorkShiftDetails> Shifts,
    IReadOnlyList<WorkerShiftAssignmentDetails> Assignments, IReadOnlyList<WorkerListItem> Workers);
public sealed record WorkforceAttendancePageViewModel(IReadOnlyList<WorkerAttendanceDetails> Attendance,
    IReadOnlyList<WorkerListItem> Workers, IReadOnlyList<WorkerShiftAssignmentDetails> Assignments,
    DateOnly From, DateOnly To);
public sealed record WorkforceCorrectionsPageViewModel(IReadOnlyList<AttendanceCorrectionDetails> Corrections);
public sealed record WorkforceLeavesPageViewModel(IReadOnlyList<WorkerLeaveTypeDetails> Types,
    IReadOnlyList<WorkerLeaveDetails> Requests, IReadOnlyList<WorkerHolidayDetails> Holidays,
    IReadOnlyList<WorkerListItem> Workers, DateOnly From, DateOnly To);
public sealed record WorkforceIncentivesPageViewModel(IReadOnlyList<WorkerIncentiveRuleDetails> Rules,
    IReadOnlyList<WorkerIncentiveCalculationDetails> Calculations, IReadOnlyList<WorkerListItem> Workers,
    IReadOnlyList<WorkerCollectionIncentiveExclusionDetails> Exclusions, DateOnly From, DateOnly To);
public sealed record WorkforceCompensationPageViewModel(IReadOnlyList<WorkerListItem> Workers,
    IReadOnlyList<WorkerCompensationRateDetails> Rates, Guid? WorkerId);
public sealed record WorkforcePayrollPageViewModel(IReadOnlyList<WorkerPayrollDetails> Periods, int Year, int Month);
public sealed record WorkforceReportsPageViewModel(DateOnly From, DateOnly To);

public sealed class WorkerCreateForm
{
    public string WorkerCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string MobileNumber { get; set; } = "";
    public string? Email { get; set; }
    public DairyManagement.Core.Entities.WorkerType WorkerType { get; set; }
    public string? ApplicationUserId { get; set; }
    public Guid? CollectorId { get; set; }
    public Guid? PrimaryCentreId { get; set; }
    public DateOnly JoiningDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public CreateWorkerRequest ToRequest() => new(WorkerCode, FullName, MobileNumber, Email, WorkerType,
        ApplicationUserId, CollectorId, PrimaryCentreId, JoiningDate);
}

public sealed class WorkerUpdateForm
{
    public string FullName { get; set; } = "";
    public string MobileNumber { get; set; } = "";
    public string? Email { get; set; }
    public DairyManagement.Core.Entities.WorkerType WorkerType { get; set; }
    public Guid? PrimaryCentreId { get; set; }
    public DairyManagement.Core.Entities.WorkerEmploymentStatus EmploymentStatus { get; set; }
    public DateOnly? LeavingDate { get; set; }
    public string ExpectedRowVersion { get; set; } = "";
    public UpdateWorkerRequest ToRequest() => new(FullName, MobileNumber, Email, WorkerType, PrimaryCentreId,
        EmploymentStatus, LeavingDate, ExpectedRowVersion);
}

public sealed class WorksiteAssignmentForm
{
    public Guid WorkerId { get; set; }
    public DairyManagement.Core.Entities.WorkerAssignmentKind Kind { get; set; }
    public Guid? CentreId { get; set; }
    public Guid? RouteId { get; set; }
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EffectiveTo { get; set; }
    public WorkerWorksiteAssignmentRequest ToRequest() => new(WorkerId, Kind, CentreId, RouteId, EffectiveFrom, EffectiveTo);
}

public sealed class WorkShiftForm
{
    public string ShiftCode { get; set; } = "";
    public string ShiftName { get; set; } = "";
    public TimeOnly StartLocalTime { get; set; } = new(6, 0);
    public TimeOnly EndLocalTime { get; set; } = new(14, 0);
    public bool IsOvernight { get; set; }
    public int GracePeriodMinutes { get; set; } = 10;
    public CreateWorkShiftRequest ToRequest() => new(ShiftCode, ShiftName, StartLocalTime, EndLocalTime, IsOvernight, GracePeriodMinutes);
}

public sealed class WorkerShiftAssignForm
{
    public Guid WorkerId { get; set; }
    public Guid ShiftId { get; set; }
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EffectiveTo { get; set; }
    public bool AllowMultipleShifts { get; set; }
    public WorkerShiftAssignmentRequest ToRequest() => new(WorkerId, ShiftId, EffectiveFrom, EffectiveTo, AllowMultipleShifts);
}

public sealed class AttendanceCaptureForm
{
    public Guid? WorkerId { get; set; }
    public Guid? ShiftAssignmentId { get; set; }
    public DateOnly? BusinessDate { get; set; }
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public DairyManagement.Core.Entities.WorkerAttendanceMethod Method { get; set; } = DairyManagement.Core.Entities.WorkerAttendanceMethod.Manual;
    public DateTimeOffset? ClientReportedAtUtc { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? AccuracyMeters { get; set; }
    public DateTimeOffset? LocationCapturedAtUtc { get; set; }
    public DairyManagement.Core.Entities.WorkerLocationPermissionStatus LocationPermissionStatus { get; set; } = DairyManagement.Core.Entities.WorkerLocationPermissionStatus.NotRequested;
    public string? DeviceId { get; set; }
    public string? Remarks { get; set; }
    public RecordWorkerAttendanceEventRequest ToRequest() => new(IdempotencyKey, Method, ClientReportedAtUtc,
        Latitude, Longitude, AccuracyMeters, LocationCapturedAtUtc, LocationPermissionStatus, DeviceId, Remarks);
}

public sealed class LeaveRequestForm
{
    public Guid WorkerId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly EndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DairyManagement.Core.Entities.WorkerLeaveDuration Duration { get; set; }
    public string Reason { get; set; } = "";
    public CreateWorkerLeaveRequest ToRequest() => new(WorkerId, LeaveTypeId, StartDate, EndDate, Duration, Reason);
}

public sealed class LeaveTypeForm
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsPaid { get; set; }
    public decimal AnnualEntitlementDays { get; set; }
    public bool AllowHalfDay { get; set; } = true;
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EffectiveTo { get; set; }
    public CreateWorkerLeaveTypeRequest ToRequest() => new(Code, Name, IsPaid, AnnualEntitlementDays, AllowHalfDay, EffectiveFrom, EffectiveTo);
}

public sealed class WorkerIncentiveRuleForm
{
    public string RuleCode { get; set; } = "";
    public string Name { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EffectiveTo { get; set; }
    public decimal RatePerAcceptedLitre { get; set; }
    public bool IncludeUntestedCollections { get; set; }
    public CreateWorkerIncentiveRuleRequest ToRequest() => new(RuleCode, Name, EffectiveFrom, EffectiveTo, RatePerAcceptedLitre, IncludeUntestedCollections);
}

public sealed class IncentiveCalculationForm
{
    public Guid WorkerId { get; set; }
    public DateOnly PeriodStart { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(-7));
    public DateOnly PeriodEnd { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public CalculateWorkerIncentivesRequest ToRequest() => new(WorkerId, PeriodStart, PeriodEnd, IdempotencyKey);
}

public sealed class WorkerCompensationForm
{
    public Guid WorkerId { get; set; }
    public DairyManagement.Core.Entities.WorkerCompensationType Type { get; set; }
    public decimal RateAmount { get; set; }
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string ChangeReason { get; set; } = "";
    public SetWorkerCompensationRequest ToRequest() => new(WorkerId, Type, RateAmount, EffectiveFrom, ChangeReason);
}

public sealed class PayrollGenerateForm
{
    public int Year { get; set; } = DateTime.Today.Year;
    public int Month { get; set; } = DateTime.Today.Month;
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public GenerateWorkerPayrollRequest ToRequest() => new(Year, Month, IdempotencyKey);
}
