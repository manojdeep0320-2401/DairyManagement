using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.AccessWorkforce)]
[DairyManagement.Core.Security.SaasFeature("WORKFORCE")]
public sealed class WorkforceController(IWorkerWorkforceService workforce, ApplicationDbContext db) : Controller
{
    private DateOnly TenantToday()
    {
        var zoneId = db.TenantMilkCollectionSettings.AsNoTracking().Select(x => x.TimeZoneId).FirstOrDefault() ?? "Asia/Kolkata";
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
        catch (InvalidTimeZoneException) { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            var today = TenantToday();
            return View(new WorkforceDashboardPageViewModel(await workforce.GetDashboardAsync(today, ct), today));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; var today = TenantToday(); return View(new WorkforceDashboardPageViewModel(
            new WorkerWorkforceDashboard(today, 0, 0, 0, 0, 0, 0, 0, 0, 0m, 0m), today)); }
    }

    public async Task<IActionResult> Workers(string? search, bool? activeOnly, int page = 1, CancellationToken ct = default)
    {
        try
        {
            ViewBag.CanManage = User.IsInRole(DairyRoles.Owner) || User.IsInRole(DairyRoles.Manager);
            return View(new WorkforceWorkersPageViewModel(await workforce.SearchWorkersAsync(search, activeOnly, page, 25, ct), search, activeOnly));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; return View(new WorkforceWorkersPageViewModel(new WorkerPage([], page, 25, 0), search, activeOnly)); }
    }

    [HttpGet]
    public IActionResult CreateWorker() => View(new WorkerCreateForm { JoiningDate = TenantToday() });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateWorker(WorkerCreateForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            var worker = await workforce.CreateWorkerAsync(form.ToRequest(), ct);
            TempData["Status"] = $"Worker {worker.Worker.WorkerCode} was added.";
            return RedirectToAction(nameof(WorkerDetails), new { id = worker.Worker.Id });
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> WorkerDetails(Guid id, CancellationToken ct)
    {
        try { ViewBag.CanManage = User.IsInRole(DairyRoles.Owner) || User.IsInRole(DairyRoles.Manager); var result = await workforce.GetWorkerAsync(id, ct); return result is null ? NotFound() : View(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> EditWorker(Guid id, CancellationToken ct)
    {
        try
        {
            var details = await workforce.GetWorkerAsync(id, ct);
            if (details is null) return NotFound();
            ViewBag.WorkerId = id;
            var w = details.Worker;
            return View(new WorkerUpdateForm { FullName = w.FullName, MobileNumber = w.MobileNumber, Email = w.Email,
                WorkerType = w.WorkerType, PrimaryCentreId = w.PrimaryCentreId, EmploymentStatus = w.EmploymentStatus,
                ExpectedRowVersion = details.RowVersion });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditWorker(Guid id, WorkerUpdateForm form, CancellationToken ct)
    {
        ViewBag.WorkerId = id;
        if (!ModelState.IsValid) return View(form);
        try
        {
            var result = await workforce.UpdateWorkerAsync(id, form.ToRequest(), ct);
            if (result is null) return NotFound();
            TempData["Status"] = "Worker profile updated.";
            return RedirectToAction(nameof(WorkerDetails), new { id });
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (DbUpdateConcurrencyException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignWorksite(WorksiteAssignmentForm form, CancellationToken ct)
    {
        try { await workforce.AssignWorksiteAsync(form.ToRequest(), ct); TempData["Status"] = "Worksite assignment saved; assignment history is retained."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(WorkerDetails), new { id = form.WorkerId });
    }

    public async Task<IActionResult> Shifts(CancellationToken ct)
    {
        try
        {
            var workers = await workforce.SearchWorkersAsync(null, true, 1, 200, ct);
            return View(new WorkforceShiftsPageViewModel(await workforce.GetShiftsAsync(null, ct),
                await workforce.GetShiftAssignmentsAsync(null, null, ct), workers.Items));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateShift(WorkShiftForm form, CancellationToken ct)
    {
        try { await workforce.CreateShiftAsync(form.ToRequest(), ct); TempData["Status"] = "Shift created."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Shifts));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignShift(WorkerShiftAssignForm form, CancellationToken ct)
    {
        try { await workforce.AssignShiftAsync(form.ToRequest(), ct); TempData["Status"] = "Shift assignment saved."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Shifts));
    }

    public async Task<IActionResult> Attendance(DateOnly? from, DateOnly? to, Guid? workerId, Guid? centreId, CancellationToken ct)
    {
        var end = to ?? TenantToday(); var start = from ?? end;
        try
        {
            var workers = await workforce.SearchWorkersAsync(null, true, 1, 200, ct);
            var assignments = await workforce.GetShiftAssignmentsAsync(workerId, end, ct);
            return View(new WorkforceAttendancePageViewModel(await workforce.SearchAttendanceAsync(start, end, workerId, centreId, 1, 100, ct),
                workers.Items, assignments, start, end));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(AttendanceCaptureForm form, CancellationToken ct)
    {
        try
        {
            await workforce.CheckInAsync(form.WorkerId, form.ShiftAssignmentId, form.BusinessDate, form.ToRequest(), ct);
            TempData["Status"] = "Check-in recorded and awaiting attendance review.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Attendance), new { workerId = form.WorkerId, from = form.BusinessDate, to = form.BusinessDate });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckOut(Guid attendanceId, AttendanceCaptureForm form, CancellationToken ct)
    {
        try { await workforce.CheckOutAsync(attendanceId, form.ToRequest(), ct); TempData["Status"] = "Check-out recorded; attendance awaits review."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Attendance));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FinalizeAbsences(DateOnly businessDate, CancellationToken ct)
    {
        try { var count = await workforce.FinalizeAbsencesAsync(businessDate, ct); TempData["Status"] = $"Finalized {count} absent shift(s)."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Attendance), new { from = businessDate, to = businessDate });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAttendance(Guid attendanceId, WorkerAttendanceStatus status, string? remarks,
        string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ReviewAttendanceAsync(attendanceId, new ReviewWorkerAttendanceRequest(status, remarks, expectedRowVersion), ct); TempData["Status"] = "Attendance finalized."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Attendance));
    }

    public async Task<IActionResult> Corrections(CancellationToken ct)
    {
        try { return View(new WorkforceCorrectionsPageViewModel(await workforce.SearchAttendanceCorrectionsAsync(true, 1, 100, ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestCorrection(Guid attendanceId, AttendanceCorrectionRequest request, CancellationToken ct)
    {
        try { await workforce.RequestAttendanceCorrectionAsync(attendanceId, request, ct); TempData["Status"] = "Correction request submitted for approval."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Attendance));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewCorrection(Guid id, bool approve, string reason, bool payrollImpactReviewed,
        string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ReviewAttendanceCorrectionAsync(id, new ReviewAttendanceCorrectionRequest(approve, reason, payrollImpactReviewed, expectedRowVersion), ct); TempData["Status"] = approve ? "Correction approved." : "Correction rejected."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Corrections));
    }

    public async Task<IActionResult> Leaves(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var end = to ?? TenantToday(); var start = from ?? new DateOnly(end.Year, 1, 1);
        try
        {
            var workers = await workforce.SearchWorkersAsync(null, true, 1, 200, ct);
            return View(new WorkforceLeavesPageViewModel(await workforce.GetLeaveTypesAsync(ct),
                await workforce.SearchLeavesAsync(null, null, start, end, 1, 100, ct),
                await workforce.GetHolidaysAsync(start, end, ct), workers.Items, start, end));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLeaveType(LeaveTypeForm form, CancellationToken ct)
    {
        try { await workforce.CreateLeaveTypeAsync(form.ToRequest(), ct); TempData["Status"] = "Leave type saved."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Leaves));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestLeave(LeaveRequestForm form, CancellationToken ct)
    {
        try { await workforce.RequestLeaveAsync(form.ToRequest(), ct); TempData["Status"] = "Leave request submitted."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Leaves));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewLeave(Guid id, bool approve, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ReviewLeaveAsync(id, new ReviewWorkerLeaveRequest(approve, reason, expectedRowVersion), ct); TempData["Status"] = approve ? "Leave approved." : "Leave rejected."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Leaves));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddHoliday(DateOnly businessDate, string name, bool isPaid, Guid? centreId, CancellationToken ct)
    {
        try { await workforce.AddHolidayAsync(new CreateWorkerHolidayRequest(businessDate, name, isPaid, centreId), ct); TempData["Status"] = "Holiday added."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Leaves));
    }

    public async Task<IActionResult> Incentives(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var end = to ?? TenantToday(); var start = from ?? new DateOnly(end.Year, end.Month, 1);
        try
        {
            var workers = await workforce.SearchWorkersAsync(null, true, 1, 200, ct);
            return View(new WorkforceIncentivesPageViewModel(await workforce.GetIncentiveRulesAsync(ct),
                await workforce.SearchIncentivesAsync(start, end, null, null, 1, 100, ct), workers.Items,
                await workforce.SearchCollectionExclusionsAsync(null, 1, 100, ct), start, end));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateIncentiveRule(WorkerIncentiveRuleForm form, CancellationToken ct)
    {
        try { await workforce.CreateIncentiveRuleAsync(form.ToRequest(), ct); TempData["Status"] = "Incentive rule created as a draft."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveIncentiveRule(Guid id, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ApproveIncentiveRuleAsync(id, reason, expectedRowVersion, ct); TempData["Status"] = "Incentive rule approved."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CalculateIncentives(IncentiveCalculationForm form, CancellationToken ct)
    {
        try { await workforce.CalculateIncentivesAsync(form.ToRequest(), ct); TempData["Status"] = "Incentive calculation saved for approval."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives), new { from = form.PeriodStart, to = form.PeriodEnd });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewIncentives(Guid id, bool approve, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ReviewIncentivesAsync(id, new ReviewWorkerIncentiveRequest(approve, reason, expectedRowVersion), ct); TempData["Status"] = approve ? "Incentive approved." : "Incentive rejected."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateIncentiveAdjustment(Guid id, decimal amountDelta, string reason, CancellationToken ct)
    {
        try { await workforce.CreateIncentiveAdjustmentAsync(id, new CreateWorkerIncentiveAdjustmentRequest(amountDelta, reason), ct); TempData["Status"] = "Incentive adjustment submitted for approval."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewIncentiveAdjustment(Guid id, bool approve, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ReviewIncentiveAdjustmentAsync(id, approve, reason, expectedRowVersion, ct); TempData["Status"] = approve ? "Incentive adjustment approved." : "Incentive adjustment rejected."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestCollectionExclusion(Guid collectionId, string reason, CancellationToken ct)
    {
        try { await workforce.RequestCollectionExclusionAsync(collectionId, new WorkerCollectionIncentiveExclusionRequest(reason), ct); TempData["Status"] = "Collection incentive exclusion sent for approval."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewCollectionExclusion(Guid id, bool approve, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ReviewCollectionExclusionAsync(id, new ReviewWorkerCollectionExclusionRequest(approve, reason, expectedRowVersion), ct); TempData["Status"] = approve ? "Collection exclusion approved." : "Collection exclusion rejected."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Incentives));
    }

    public async Task<IActionResult> Compensation(Guid? workerId, CancellationToken ct)
    {
        try
        {
            var workers = await workforce.SearchWorkersAsync(null, true, 1, 200, ct);
            if (!workerId.HasValue && (User.IsInRole(DairyRoles.Worker) || User.IsInRole(DairyRoles.Collector)))
                workerId = workers.Items.FirstOrDefault()?.Id;
            var rates = workerId.HasValue ? await workforce.GetCompensationHistoryAsync(workerId.Value, ct) : [];
            return View(new WorkforceCompensationPageViewModel(workers.Items, rates, workerId));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCompensation(WorkerCompensationForm form, CancellationToken ct)
    {
        try { await workforce.SetCompensationAsync(form.ToRequest(), ct); TempData["Status"] = "Compensation rate added to the effective-dated history."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Compensation), new { workerId = form.WorkerId });
    }

    public async Task<IActionResult> Payroll(CancellationToken ct)
    {
        try { var now = TenantToday(); return View(new WorkforcePayrollPageViewModel(await workforce.SearchPayrollAsync(null, null, null, 1, 100, ct), now.Year, now.Month)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GeneratePayroll(PayrollGenerateForm form, CancellationToken ct)
    {
        try { var period = await workforce.GeneratePayrollAsync(form.ToRequest(), ct); TempData["Status"] = "Payroll draft generated."; return RedirectToAction(nameof(PayrollDetails), new { id = period.Id }); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Payroll));
    }

    [HttpGet]
    public async Task<IActionResult> PayrollDetails(Guid id, CancellationToken ct)
    {
        try { var row = await workforce.GetPayrollAsync(id, ct); return row is null ? NotFound() : View(row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePayroll(Guid id, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await workforce.ApprovePayrollAsync(id, new ApproveWorkerPayrollRequest(reason, expectedRowVersion), ct); TempData["Status"] = "Payroll approved and locked."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(PayrollDetails), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordPayment(Guid id, Guid workerId, decimal amount, WorkerPaymentMethod method,
        string? paymentReference, DateOnly paymentDate, Guid idempotencyKey, CancellationToken ct)
    {
        try
        {
            await workforce.RecordPaymentAsync(id, new RecordWorkerPayrollPaymentRequest(idempotencyKey, workerId, amount,
                method, paymentReference, paymentDate), ct);
            TempData["Status"] = "Manual worker payment recorded.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(PayrollDetails), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReversePayment(Guid id, Guid payrollPeriodId, string reason, CancellationToken ct)
    {
        try
        {
            var payment = await workforce.ReversePaymentAsync(id, reason, ct);
            if (payment is null) return NotFound();
            TempData["Status"] = "Worker payment reversed with an audit record.";
            return RedirectToAction(nameof(PayrollDetails), new { id = payment.PayrollPeriodId });
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(PayrollDetails), new { id = payrollPeriodId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePayrollAdjustment(Guid id, Guid workerId,
        WorkerPayrollAdjustmentKind kind, decimal amount, string reason, CancellationToken ct)
    {
        try
        {
            await workforce.CreatePayrollAdjustmentAsync(id,
                new CreateWorkerPayrollAdjustmentRequest(workerId, kind, amount, reason), ct);
            TempData["Status"] = "Payroll adjustment submitted for approval.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(PayrollDetails), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewPayrollAdjustment(Guid id, bool approve, string reason,
        string expectedRowVersion, CancellationToken ct)
    {
        try
        {
            var adjustment = await workforce.ReviewPayrollAdjustmentAsync(id,
                new ReviewWorkerPayrollAdjustmentRequest(approve, reason, expectedRowVersion), ct);
            TempData["Status"] = approve ? "Payroll adjustment approved." : "Payroll adjustment rejected.";
            return RedirectToAction(nameof(PayrollDetails), new { id = adjustment.PayrollPeriodId });
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateConcurrencyException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Payroll));
    }

    [HttpGet]
    public async Task<IActionResult> Payslip(Guid payrollPeriodId, Guid workerId, CancellationToken ct)
    {
        try { return File(await workforce.GeneratePayslipPdfAsync(payrollPeriodId, workerId, ct), "application/pdf", $"payslip-{workerId:N}.pdf"); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(PayrollDetails), new { id = payrollPeriodId }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public IActionResult Reports(DateOnly? from, DateOnly? to)
    {
        var end = to ?? TenantToday(); var start = from ?? new DateOnly(end.Year, end.Month, 1);
        return View(new WorkforceReportsPageViewModel(start, end));
    }

    public async Task<IActionResult> ExportReport(string report, DateOnly from, DateOnly to, string format, Guid? centreId, CancellationToken ct)
    {
        try { var file = await workforce.ExportReportAsync(report, from, to, centreId, format, ct); return File(file.Content, file.ContentType, file.FileName); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Reports), new { from, to }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        try { return View(await workforce.GetSettingsAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSettings(TenantWorkforceSettingsRequest request, CancellationToken ct)
    {
        try { await workforce.UpdateSettingsAsync(request, ct); TempData["Status"] = "Workforce policy settings updated."; }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Settings));
    }
}
