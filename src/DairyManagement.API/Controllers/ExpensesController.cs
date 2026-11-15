using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageExpenses)]
[Route("api/v1/expenses")]
[DairyManagement.Core.Security.SaasFeature("EXPENSE_MANAGEMENT")]
public sealed class ExpensesController(IExpenseManagementService expenses) : ControllerBase
{
    [HttpGet] public Task<IActionResult> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? categoryId,
        [FromQuery] Guid? centreId, [FromQuery] Guid? routeId, [FromQuery] Guid? vehicleId, [FromQuery] DairyExpenseStatus? status,
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(async () => Ok(await expenses.SearchExpensesAsync(from, to, categoryId, centreId, routeId, vehicleId, status, search, page, pageSize, ct)));

    [HttpGet("dashboard")] public Task<IActionResult> Dashboard(CancellationToken ct)
        => Run(async () => Ok(await expenses.GetDashboardAsync(ct)));
    [HttpGet("{id:guid}")] public Task<IActionResult> Get(Guid id, CancellationToken ct)
        => Run(async () => { var row = await expenses.GetExpenseAsync(id, ct); return row is null ? NotFound() : Ok(row); });
    [HttpPost] public Task<IActionResult> Create(CreateDairyExpenseRequest request, CancellationToken ct)
        => Run(async () => { var row = await expenses.CreateExpenseAsync(request, ct); return CreatedAtAction(nameof(Get), new { id = row.Id }, row); });
    [HttpPut("{id:guid}")] public Task<IActionResult> Update(Guid id, UpdateDairyExpenseRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.UpdateDraftExpenseAsync(id, request, ct)));
    [HttpPost("{id:guid}/submit")] public Task<IActionResult> Submit(Guid id, SubmitExpenseRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.SubmitExpenseAsync(id, request, ct)));
    [HttpPost("{id:guid}/approve")] public Task<IActionResult> Approve(Guid id, ApproveExpenseRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.ApproveExpenseAsync(id, request, ct)));
    [HttpPost("{id:guid}/reject")] public Task<IActionResult> Reject(Guid id, RejectExpenseRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.RejectExpenseAsync(id, request, ct)));

    [HttpPost("{id:guid}/payments")] public Task<IActionResult> RecordPayment(Guid id, RecordExpensePaymentRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.RecordPaymentAsync(id, request, ct)));
    [HttpGet("{id:guid}/payments")] public Task<IActionResult> Payments(Guid id, CancellationToken ct)
        => Run(async () => { var row = await expenses.GetExpenseAsync(id, ct); return row is null ? NotFound() : Ok(row.Payments); });
    [HttpPost("payments/{paymentId:guid}/reverse")] public Task<IActionResult> ReversePayment(Guid paymentId, ReverseExpensePaymentRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.ReversePaymentAsync(paymentId, request, ct)));
    [HttpPost("{id:guid}/adjustments")] public Task<IActionResult> Adjustment(Guid id, CreateExpenseAdjustmentRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateAdjustmentAsync(id, request, ct)));
    [HttpPost("adjustments/{id:guid}/review")] public Task<IActionResult> ReviewAdjustment(Guid id, ReviewExpenseAdjustmentRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.ReviewAdjustmentAsync(id, request, ct)));

    [HttpPost("{id:guid}/attachments"), RequestSizeLimit(10 * 1024 * 1024 + 65536)]
    public async Task<IActionResult> Upload(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null) return BadRequest(new { message = "Choose a receipt file." });
        try { await using var stream = file.OpenReadStream(); return Ok(await expenses.AddAttachmentAsync(id, file.FileName, file.ContentType, stream, file.Length, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (DbUpdateConcurrencyException ex) { return Conflict(new { message = ex.Message }); }
    }
    [HttpGet("attachments/{id:guid}")] public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        try { var file = await expenses.GetAttachmentAsync(id, ct); return file is null ? NotFound() : File(file.Content, file.ContentType, file.FileName); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("categories")] public Task<IActionResult> Categories(CancellationToken ct)
        => Run(async () => Ok(await expenses.GetCategoriesAsync(ct)));
    [HttpPost("categories")] public Task<IActionResult> CreateCategory(CreateExpenseCategoryRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateCategoryAsync(request, ct)));
    [HttpPut("categories/{id:guid}")] public Task<IActionResult> UpdateCategory(Guid id, UpdateExpenseCategoryRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.UpdateCategoryAsync(id, request, ct)));
    [HttpGet("vendors")] public Task<IActionResult> Vendors([FromQuery] string? search, CancellationToken ct)
        => Run(async () => Ok(await expenses.GetVendorsAsync(search, ct)));
    [HttpPost("vendors")] public Task<IActionResult> CreateVendor(CreateExpenseVendorRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateVendorAsync(request, ct)));
    [HttpGet("vehicles")] public Task<IActionResult> Vehicles(CancellationToken ct)
        => Run(async () => Ok(await expenses.GetVehiclesAsync(ct)));
    [HttpPost("vehicles")] public Task<IActionResult> CreateVehicle(CreateExpenseVehicleRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateVehicleAsync(request, ct)));

    [HttpGet("settings")] public Task<IActionResult> Settings(CancellationToken ct)
        => Run(async () => Ok(await expenses.GetSettingsAsync(ct)));
    [HttpPut("settings")] public Task<IActionResult> UpdateSettings(UpdateTenantExpenseSettingsRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.UpdateSettingsAsync(request, ct)));
    [HttpGet("receipt-policies")] public Task<IActionResult> ReceiptPolicies(CancellationToken ct)
        => Run(async () => Ok(await expenses.GetReceiptPoliciesAsync(ct)));
    [HttpPost("receipt-policies")] public Task<IActionResult> CreateReceiptPolicy(CreateExpenseReceiptPolicyRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateReceiptPolicyAsync(request, ct)));

    [HttpGet("recurring")] public Task<IActionResult> Recurring(CancellationToken ct)
        => Run(async () => Ok(await expenses.GetRecurringSchedulesAsync(ct)));
    [HttpPost("recurring")] public Task<IActionResult> CreateRecurring(CreateRecurringExpenseRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateRecurringScheduleAsync(request, ct)));
    [HttpPatch("recurring/{id:guid}/paused")] public Task<IActionResult> PauseRecurring(Guid id, [FromBody] PauseRecurringRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.SetRecurringSchedulePausedAsync(id, request.Paused, request.ExpectedRowVersion, ct)));

    [HttpGet("budgets/{year:int}/{month:int}")] public Task<IActionResult> Budget(int year, int month, CancellationToken ct)
        => Run(async () => { var row = await expenses.GetBudgetAsync(year, month, ct); return row is null ? NotFound() : Ok(row); });
    [HttpPost("budgets")] public Task<IActionResult> CreateBudget(UpdateExpenseBudgetRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.CreateOrReviseBudgetAsync(request, ct)));
    [HttpPost("budgets/{id:guid}/approve")] public Task<IActionResult> ApproveBudget(Guid id, [FromBody] ApproveExpenseBudgetRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.ApproveBudgetAsync(id, request.Reason, request.ExpectedRowVersion, ct)));

    [HttpGet("reports/summary")] public Task<IActionResult> Summary([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? centreId, CancellationToken ct)
        => Run(async () => Ok(await expenses.GetSummaryReportAsync(from, to, centreId, ct)));
    [HttpGet("reports/categories")] public Task<IActionResult> CategoryReport([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
        => Run(async () => Ok(await expenses.GetCategoryReportAsync(from, to, ct)));
    [HttpGet("reports/export.csv")] public async Task<IActionResult> ExportCsv([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        try { return File(await expenses.ExportExpensesCsvAsync(from, to, ct), "text/csv; charset=utf-8", $"dairy-expenses-{from:yyyyMMdd}-{to:yyyyMMdd}.csv"); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }
    [HttpGet("reports/cost-per-litre")] public Task<IActionResult> CostPerLitre([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? centreId, CancellationToken ct)
        => Run(async () => Ok(await expenses.GetSummaryReportAsync(from, to, centreId, ct)));
    [HttpPost("reports/finalize")] public Task<IActionResult> FinalizeReport(FinalizeExpenseReportRequest request, CancellationToken ct)
        => Run(async () => Ok(await expenses.FinalizeReportAsync(request, ct)));

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (DbUpdateConcurrencyException ex) { return Conflict(new { message = ex.Message }); }
    }
}

public sealed record PauseRecurringRequest(bool Paused, string ExpectedRowVersion);
public sealed record ApproveExpenseBudgetRequest(string Reason, string ExpectedRowVersion);
