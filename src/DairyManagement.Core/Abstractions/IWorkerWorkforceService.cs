using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IWorkerWorkforceService
{
    Task<WorkerPage> SearchWorkersAsync(string? search, bool? activeOnly, int page, int pageSize, CancellationToken ct);
    Task<WorkerDetails?> GetWorkerAsync(Guid workerId, CancellationToken ct);
    Task<WorkerDetails> CreateWorkerAsync(CreateWorkerRequest request, CancellationToken ct);
    Task<WorkerDetails?> UpdateWorkerAsync(Guid workerId, UpdateWorkerRequest request, CancellationToken ct);
    Task<WorkerWorksiteAssignmentDetails> AssignWorksiteAsync(WorkerWorksiteAssignmentRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkShiftDetails>> GetShiftsAsync(bool? activeOnly, CancellationToken ct);
    Task<WorkShiftDetails> CreateShiftAsync(CreateWorkShiftRequest request, CancellationToken ct);
    Task<WorkerShiftAssignmentDetails> AssignShiftAsync(WorkerShiftAssignmentRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerShiftAssignmentDetails>> GetShiftAssignmentsAsync(Guid? workerId, DateOnly? onDate, CancellationToken ct);
    Task<TenantWorkforceSettingsDetails> GetSettingsAsync(CancellationToken ct);
    Task<TenantWorkforceSettingsDetails> UpdateSettingsAsync(TenantWorkforceSettingsRequest request, CancellationToken ct);
    Task<WorkerAttendanceDetails> CheckInAsync(Guid? workerId, Guid? shiftAssignmentId, DateOnly? businessDate,
        RecordWorkerAttendanceEventRequest request, CancellationToken ct);
    Task<WorkerAttendanceDetails> CheckOutAsync(Guid attendanceId, RecordWorkerAttendanceEventRequest request, CancellationToken ct);
    Task<int> FinalizeAbsencesAsync(DateOnly businessDate, CancellationToken ct);
    Task<WorkerAttendanceDetails> ReviewAttendanceAsync(Guid attendanceId, ReviewWorkerAttendanceRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerAttendanceDetails>> SearchAttendanceAsync(DateOnly from, DateOnly to,
        Guid? workerId, Guid? centreId, int page, int pageSize, CancellationToken ct);
    Task<AttendanceCorrectionDetails> RequestAttendanceCorrectionAsync(Guid attendanceId,
        AttendanceCorrectionRequest request, CancellationToken ct);
    Task<AttendanceCorrectionDetails> ReviewAttendanceCorrectionAsync(Guid correctionId,
        ReviewAttendanceCorrectionRequest request, CancellationToken ct);
    Task<IReadOnlyList<AttendanceCorrectionDetails>> SearchAttendanceCorrectionsAsync(bool? pendingOnly, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<WorkerLeaveTypeDetails>> GetLeaveTypesAsync(CancellationToken ct);
    Task<WorkerLeaveTypeDetails> CreateLeaveTypeAsync(CreateWorkerLeaveTypeRequest request, CancellationToken ct);
    Task<WorkerLeaveDetails> RequestLeaveAsync(CreateWorkerLeaveRequest request, CancellationToken ct);
    Task<WorkerLeaveDetails> ReviewLeaveAsync(Guid leaveRequestId, ReviewWorkerLeaveRequest request, CancellationToken ct);
    Task<WorkerLeaveDetails?> CancelLeaveAsync(Guid leaveRequestId, string reason, CancellationToken ct);
    Task<IReadOnlyList<WorkerLeaveDetails>> SearchLeavesAsync(Guid? workerId, WorkerLeaveRequestStatus? status,
        DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct);
    Task<WorkerLeaveBalanceDetails> GetLeaveBalanceAsync(Guid workerId, DateOnly onDate, CancellationToken ct);
    Task<WorkerHolidayDetails> AddHolidayAsync(CreateWorkerHolidayRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerHolidayDetails>> GetHolidaysAsync(DateOnly from, DateOnly to, CancellationToken ct);
    Task<WorkerOvertimeDetails> RequestOvertimeAsync(Guid attendanceId, int minutes, string reason, CancellationToken ct);
    Task<WorkerOvertimeDetails> ReviewOvertimeAsync(Guid requestId, bool approve, int approvedMinutes, string reason, CancellationToken ct);
    Task<WorkerIncentiveRuleDetails> CreateIncentiveRuleAsync(CreateWorkerIncentiveRuleRequest request, CancellationToken ct);
    Task<WorkerIncentiveRuleDetails> ApproveIncentiveRuleAsync(Guid ruleId, string reason, string expectedRowVersion, CancellationToken ct);
    Task<IReadOnlyList<WorkerIncentiveRuleDetails>> GetIncentiveRulesAsync(CancellationToken ct);
    Task<WorkerIncentiveCalculationDetails> CalculateIncentivesAsync(CalculateWorkerIncentivesRequest request, CancellationToken ct);
    Task<WorkerIncentiveCalculationDetails> ReviewIncentivesAsync(Guid calculationId, ReviewWorkerIncentiveRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerIncentiveCalculationDetails>> SearchIncentivesAsync(DateOnly from, DateOnly to,
        Guid? workerId, WorkerIncentiveStatus? status, int page, int pageSize, CancellationToken ct);
    Task<WorkerCompensationRateDetails> SetCompensationAsync(SetWorkerCompensationRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerCompensationRateDetails>> GetCompensationHistoryAsync(Guid workerId, CancellationToken ct);
    Task<WorkerPayrollDetails> GeneratePayrollAsync(GenerateWorkerPayrollRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerPayrollDetails>> SearchPayrollAsync(int? year, int? month, WorkerPayrollStatus? status, int page, int pageSize, CancellationToken ct);
    Task<WorkerPayrollDetails?> GetPayrollAsync(Guid payrollPeriodId, CancellationToken ct);
    Task<WorkerPayrollDetails> ApprovePayrollAsync(Guid payrollPeriodId, ApproveWorkerPayrollRequest request, CancellationToken ct);
    Task<WorkerPayrollPaymentDetails> RecordPaymentAsync(Guid payrollPeriodId, RecordWorkerPayrollPaymentRequest request, CancellationToken ct);
    Task<WorkerPayrollPaymentDetails?> ReversePaymentAsync(Guid paymentId, string reason, CancellationToken ct);
    Task<WorkerPayrollAdjustmentDetails> CreatePayrollAdjustmentAsync(Guid payrollPeriodId, CreateWorkerPayrollAdjustmentRequest request, CancellationToken ct);
    Task<WorkerPayrollAdjustmentDetails> ReviewPayrollAdjustmentAsync(Guid adjustmentId, ReviewWorkerPayrollAdjustmentRequest request, CancellationToken ct);
    Task<WorkerIncentiveAdjustmentDetails> CreateIncentiveAdjustmentAsync(Guid calculationId, CreateWorkerIncentiveAdjustmentRequest request, CancellationToken ct);
    Task<WorkerIncentiveAdjustmentDetails> ReviewIncentiveAdjustmentAsync(Guid adjustmentId, bool approve, string reason,
        string expectedRowVersion, CancellationToken ct);
    Task<WorkerCollectionIncentiveExclusionDetails> RequestCollectionExclusionAsync(Guid collectionId, WorkerCollectionIncentiveExclusionRequest request, CancellationToken ct);
    Task<WorkerCollectionIncentiveExclusionDetails> ReviewCollectionExclusionAsync(Guid exclusionId, ReviewWorkerCollectionExclusionRequest request, CancellationToken ct);
    Task<IReadOnlyList<WorkerCollectionIncentiveExclusionDetails>> SearchCollectionExclusionsAsync(WorkerCollectionExclusionStatus? status, int page, int pageSize, CancellationToken ct);
    Task<byte[]> GeneratePayslipPdfAsync(Guid payrollPeriodId, Guid workerId, CancellationToken ct);
    Task<IReadOnlyList<WorkerAttendanceReportRow>> GetAttendanceReportAsync(DateOnly from, DateOnly to,
        Guid? centreId, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<WorkerPerformanceReportRow>> GetPerformanceReportAsync(DateOnly from, DateOnly to,
        Guid? centreId, int page, int pageSize, CancellationToken ct);
    Task<ReportFile> ExportReportAsync(string report, DateOnly from, DateOnly to, Guid? centreId,
        string format, CancellationToken ct);
    Task<WorkerWorkforceDashboard> GetDashboardAsync(DateOnly businessDate, CancellationToken ct);
}
