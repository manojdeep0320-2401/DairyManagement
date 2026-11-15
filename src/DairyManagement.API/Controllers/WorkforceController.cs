using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.AccessWorkforce)]
[Route("api/v1")]
[DairyManagement.Core.Security.SaasFeature("WORKFORCE")]
public sealed class WorkforceController(IWorkerWorkforceService workforce) : ControllerBase
{
    [HttpGet("workers")]
    public Task<IActionResult> Workers([FromQuery] string? search, [FromQuery] bool? activeOnly,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchWorkersAsync(search, activeOnly, page, pageSize, ct)));

    [HttpPost("workers")]
    public Task<IActionResult> CreateWorker(CreateWorkerRequest request, CancellationToken ct)
        => Run(async () => { var result = await workforce.CreateWorkerAsync(request, ct); return CreatedAtAction(nameof(GetWorker), new { id = result.Worker.Id }, result); });

    [HttpGet("workers/{id:guid}")]
    public Task<IActionResult> GetWorker(Guid id, CancellationToken ct)
        => Run(async () => { var result = await workforce.GetWorkerAsync(id, ct); return result is null ? NotFound() : Ok(result); });

    [HttpPut("workers/{id:guid}")]
    public Task<IActionResult> UpdateWorker(Guid id, UpdateWorkerRequest request, CancellationToken ct)
        => Run(async () => { var result = await workforce.UpdateWorkerAsync(id, request, ct); return result is null ? NotFound() : Ok(result); });

    [HttpPost("workforce/workers/{id:guid}/worksites")]
    public Task<IActionResult> AssignWorksite(Guid id, WorkerWorksiteAssignmentRequest request, CancellationToken ct)
        => Run(async () => { if (id != request.WorkerId) return BadRequest(new { message = "Worker ID in route and body must match." }); return Ok(await workforce.AssignWorksiteAsync(request, ct)); });

    [HttpGet("workforce/dashboard")]
    public Task<IActionResult> Dashboard([FromQuery] DateOnly? businessDate, CancellationToken ct)
        => Run(async () => Ok(await workforce.GetDashboardAsync(businessDate ?? DateOnly.FromDateTime(DateTime.UtcNow), ct)));

    [HttpGet("workforce/settings")]
    public Task<IActionResult> Settings(CancellationToken ct)
        => Run(async () => Ok(await workforce.GetSettingsAsync(ct)));

    [HttpPut("workforce/settings")]
    public Task<IActionResult> UpdateSettings(TenantWorkforceSettingsRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.UpdateSettingsAsync(request, ct)));

    [HttpGet("workforce/shifts")]
    public Task<IActionResult> Shifts([FromQuery] bool? activeOnly, CancellationToken ct)
        => Run(async () => Ok(await workforce.GetShiftsAsync(activeOnly, ct)));

    [HttpPost("workforce/shifts")]
    public Task<IActionResult> CreateShift(CreateWorkShiftRequest request, CancellationToken ct)
        => Run(async () => { var result = await workforce.CreateShiftAsync(request, ct); return CreatedAtAction(nameof(Shifts), new { }, result); });

    [HttpGet("workforce/shift-assignments")]
    public Task<IActionResult> ShiftAssignments([FromQuery] Guid? workerId,
        [FromQuery] DateOnly? onDate, CancellationToken ct)
        => Run(async () => Ok(await workforce.GetShiftAssignmentsAsync(workerId, onDate, ct)));

    [HttpPost("workforce/shift-assignments")]
    public Task<IActionResult> AssignShift(WorkerShiftAssignmentRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.AssignShiftAsync(request, ct)));

    [HttpPost("workforce/attendance/check-in")]
    public Task<IActionResult> CheckIn([FromQuery] Guid? workerId, [FromQuery] Guid? shiftAssignmentId,
        [FromQuery] DateOnly? businessDate, RecordWorkerAttendanceEventRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CheckInAsync(workerId, shiftAssignmentId, businessDate, request, ct)));

    [HttpPost("workforce/attendance/{attendanceId:guid}/check-out")]
    public Task<IActionResult> CheckOut(Guid attendanceId, RecordWorkerAttendanceEventRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CheckOutAsync(attendanceId, request, ct)));

    [HttpGet("workforce/attendance")]
    public Task<IActionResult> Attendance([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? workerId, [FromQuery] Guid? centreId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchAttendanceAsync(from, to, workerId, centreId, page, pageSize, ct)));

    [HttpPost("workforce/attendance/finalize-absences")]
    public Task<IActionResult> FinalizeAbsences([FromQuery] DateOnly businessDate, CancellationToken ct)
        => Run(async () => Ok(new { finalized = await workforce.FinalizeAbsencesAsync(businessDate, ct) }));

    [HttpPost("workforce/attendance/{attendanceId:guid}/review")]
    public Task<IActionResult> ReviewAttendance(Guid attendanceId, ReviewWorkerAttendanceRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewAttendanceAsync(attendanceId, request, ct)));

    [HttpPost("workforce/attendance/{attendanceId:guid}/corrections")]
    public Task<IActionResult> RequestCorrection(Guid attendanceId, AttendanceCorrectionRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.RequestAttendanceCorrectionAsync(attendanceId, request, ct)));

    [HttpGet("workforce/attendance/corrections")]
    public Task<IActionResult> Corrections([FromQuery] bool? pendingOnly,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchAttendanceCorrectionsAsync(pendingOnly, page, pageSize, ct)));

    [HttpPost("workforce/attendance/corrections/{id:guid}/review")]
    public Task<IActionResult> ReviewCorrection(Guid id, ReviewAttendanceCorrectionRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewAttendanceCorrectionAsync(id, request, ct)));

    [HttpGet("workforce/leave-types")]
    public Task<IActionResult> LeaveTypes(CancellationToken ct)
        => Run(async () => Ok(await workforce.GetLeaveTypesAsync(ct)));

    [HttpPost("workforce/leave-types")]
    public Task<IActionResult> CreateLeaveType(CreateWorkerLeaveTypeRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CreateLeaveTypeAsync(request, ct)));

    [HttpPost("workforce/leaves")]
    public Task<IActionResult> RequestLeave(CreateWorkerLeaveRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.RequestLeaveAsync(request, ct)));

    [HttpGet("workforce/leaves")]
    public Task<IActionResult> Leaves([FromQuery] Guid? workerId, [FromQuery] WorkerLeaveRequestStatus? status,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchLeavesAsync(workerId, status, from, to, page, pageSize, ct)));

    [HttpPost("workforce/leaves/{id:guid}/approve")]
    public Task<IActionResult> ApproveLeave(Guid id, ReviewWorkerLeaveRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewLeaveAsync(id, request with { Approve = true }, ct)));

    [HttpPost("workforce/leaves/{id:guid}/reject")]
    public Task<IActionResult> RejectLeave(Guid id, ReviewWorkerLeaveRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewLeaveAsync(id, request with { Approve = false }, ct)));

    [HttpPost("workforce/leaves/{id:guid}/cancel")]
    public Task<IActionResult> CancelLeave(Guid id, [FromBody] string reason, CancellationToken ct)
        => Run(async () => { var row = await workforce.CancelLeaveAsync(id, reason, ct); return row is null ? NotFound() : Ok(row); });

    [HttpGet("workforce/workers/{workerId:guid}/leave-balance")]
    public Task<IActionResult> LeaveBalance(Guid workerId, [FromQuery] DateOnly? onDate, CancellationToken ct)
        => Run(async () => Ok(await workforce.GetLeaveBalanceAsync(workerId, onDate ?? DateOnly.FromDateTime(DateTime.UtcNow), ct)));

    [HttpGet("workforce/holidays")]
    public Task<IActionResult> Holidays([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
        => Run(async () => Ok(await workforce.GetHolidaysAsync(from, to, ct)));

    [HttpPost("workforce/holidays")]
    public Task<IActionResult> AddHoliday(CreateWorkerHolidayRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.AddHolidayAsync(request, ct)));

    [HttpPost("workforce/attendance/{attendanceId:guid}/overtime")]
    public Task<IActionResult> RequestOvertime(Guid attendanceId, [FromQuery] int minutes, [FromBody] string reason, CancellationToken ct)
        => Run(async () => Ok(await workforce.RequestOvertimeAsync(attendanceId, minutes, reason, ct)));

    [HttpPost("workforce/overtime/{id:guid}/review")]
    public Task<IActionResult> ReviewOvertime(Guid id, [FromQuery] bool approve, [FromQuery] int approvedMinutes,
        [FromBody] string reason, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewOvertimeAsync(id, approve, approvedMinutes, reason, ct)));

    [HttpGet("workforce/incentive-rules")]
    public Task<IActionResult> IncentiveRules(CancellationToken ct)
        => Run(async () => Ok(await workforce.GetIncentiveRulesAsync(ct)));

    [HttpPost("workforce/incentive-rules")]
    public Task<IActionResult> CreateIncentiveRule(CreateWorkerIncentiveRuleRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CreateIncentiveRuleAsync(request, ct)));

    [HttpPost("workforce/incentive-rules/{id:guid}/approve")]
    public Task<IActionResult> ApproveIncentiveRule(Guid id, [FromQuery] string reason,
        [FromQuery] string expectedRowVersion, CancellationToken ct)
        => Run(async () => Ok(await workforce.ApproveIncentiveRuleAsync(id, reason, expectedRowVersion, ct)));

    [HttpPost("workforce/incentives/calculate")]
    public Task<IActionResult> CalculateIncentives(CalculateWorkerIncentivesRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CalculateIncentivesAsync(request, ct)));

    [HttpGet("workforce/incentives")]
    public Task<IActionResult> Incentives([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? workerId, [FromQuery] WorkerIncentiveStatus? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchIncentivesAsync(from, to, workerId, status, page, pageSize, ct)));

    [HttpPost("workforce/incentives/{id:guid}/review")]
    public Task<IActionResult> ReviewIncentives(Guid id, ReviewWorkerIncentiveRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewIncentivesAsync(id, request, ct)));

    [HttpPost("workforce/incentives/{id:guid}/adjustments")]
    public Task<IActionResult> CreateIncentiveAdjustment(Guid id, CreateWorkerIncentiveAdjustmentRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CreateIncentiveAdjustmentAsync(id, request, ct)));

    [HttpPost("workforce/incentive-adjustments/{id:guid}/review")]
    public Task<IActionResult> ReviewIncentiveAdjustment(Guid id, [FromQuery] bool approve,
        [FromQuery] string reason, [FromQuery] string expectedRowVersion, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewIncentiveAdjustmentAsync(id, approve, reason, expectedRowVersion, ct)));

    [HttpPost("workforce/collections/{collectionId:guid}/incentive-exclusion")]
    public Task<IActionResult> RequestCollectionExclusion(Guid collectionId,
        WorkerCollectionIncentiveExclusionRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.RequestCollectionExclusionAsync(collectionId, request, ct)));

    [HttpPost("workforce/incentive-exclusions/{id:guid}/review")]
    public Task<IActionResult> ReviewCollectionExclusion(Guid id,
        ReviewWorkerCollectionExclusionRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewCollectionExclusionAsync(id, request, ct)));

    [HttpGet("workforce/incentive-exclusions")]
    public Task<IActionResult> CollectionExclusions([FromQuery] WorkerCollectionExclusionStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchCollectionExclusionsAsync(status, page, pageSize, ct)));

    [HttpPost("workforce/compensation")]
    public Task<IActionResult> SetCompensation(SetWorkerCompensationRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.SetCompensationAsync(request, ct)));

    [HttpGet("workforce/workers/{workerId:guid}/compensation")]
    public Task<IActionResult> CompensationHistory(Guid workerId, CancellationToken ct)
        => Run(async () => Ok(await workforce.GetCompensationHistoryAsync(workerId, ct)));

    [HttpGet("workforce/payroll")]
    public Task<IActionResult> Payroll([FromQuery] int? year, [FromQuery] int? month,
        [FromQuery] WorkerPayrollStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.SearchPayrollAsync(year, month, status, page, pageSize, ct)));

    [HttpGet("workforce/payroll/{id:guid}")]
    public Task<IActionResult> GetPayroll(Guid id, CancellationToken ct)
        => Run(async () => { var row = await workforce.GetPayrollAsync(id, ct); return row is null ? NotFound() : Ok(row); });

    [HttpPost("workforce/payroll/generate")]
    public Task<IActionResult> GeneratePayroll(GenerateWorkerPayrollRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.GeneratePayrollAsync(request, ct)));

    [HttpPost("workforce/payroll/{id:guid}/approve")]
    public Task<IActionResult> ApprovePayroll(Guid id, ApproveWorkerPayrollRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ApprovePayrollAsync(id, request, ct)));

    [HttpPost("workforce/payroll/{id:guid}/payments")]
    public Task<IActionResult> RecordPayment(Guid id, RecordWorkerPayrollPaymentRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.RecordPaymentAsync(id, request, ct)));

    [HttpPost("workforce/payments/{id:guid}/reverse")]
    public Task<IActionResult> ReversePayment(Guid id, [FromBody] string reason, CancellationToken ct)
        => Run(async () => { var row = await workforce.ReversePaymentAsync(id, reason, ct); return row is null ? NotFound() : Ok(row); });

    [HttpPost("workforce/payroll/{id:guid}/adjustments")]
    public Task<IActionResult> CreatePayrollAdjustment(Guid id, CreateWorkerPayrollAdjustmentRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.CreatePayrollAdjustmentAsync(id, request, ct)));

    [HttpPost("workforce/payroll-adjustments/{id:guid}/review")]
    public Task<IActionResult> ReviewPayrollAdjustment(Guid id, ReviewWorkerPayrollAdjustmentRequest request, CancellationToken ct)
        => Run(async () => Ok(await workforce.ReviewPayrollAdjustmentAsync(id, request, ct)));

    [HttpGet("workforce/payroll/{payrollId:guid}/workers/{workerId:guid}/payslip")]
    public async Task<IActionResult> Payslip(Guid payrollId, Guid workerId, CancellationToken ct)
    {
        try { return File(await workforce.GeneratePayslipPdfAsync(payrollId, workerId, ct), "application/pdf", $"payslip-{workerId:N}-{payrollId:N}.pdf"); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("workforce/reports/attendance")]
    public Task<IActionResult> AttendanceReport([FromQuery] DateOnly from,
        [FromQuery] DateOnly to, [FromQuery] Guid? centreId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.GetAttendanceReportAsync(from, to, centreId, page, pageSize, ct)));

    [HttpGet("workforce/reports/performance")]
    public Task<IActionResult> PerformanceReport([FromQuery] DateOnly from,
        [FromQuery] DateOnly to, [FromQuery] Guid? centreId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await workforce.GetPerformanceReportAsync(from, to, centreId, page, pageSize, ct)));

    [HttpGet("workforce/reports/export")]
    public async Task<IActionResult> Export([FromQuery] string report, [FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? centreId, [FromQuery] string format, CancellationToken ct)
    {
        try { var file = await workforce.ExportReportAsync(report, from, to, centreId, format, ct); return File(file.Content, file.ContentType, file.FileName); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (DbUpdateConcurrencyException ex) { return Conflict(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}

