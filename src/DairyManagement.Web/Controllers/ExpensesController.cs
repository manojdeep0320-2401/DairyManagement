using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageExpenses)]
[DairyManagement.Core.Security.SaasFeature("EXPENSE_MANAGEMENT")]
public sealed class ExpensesController(IExpenseManagementService expenses, ApplicationDbContext db, ITenantContext tenantContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, DairyExpenseStatus? status, string? search, int page = 1, CancellationToken ct = default)
    {
        try
        {
            var vm = new ExpenseListViewModel { From = from, To = to, Status = status, Search = search, PageNumber = page,
                Dashboard = await expenses.GetDashboardAsync(ct),
                Page = await expenses.SearchExpensesAsync(from, to, null, null, null, null, status, search, page, 25, ct) };
            return View(vm);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        try { await PopulateSelectListsAsync(ct); ViewBag.FormAction = nameof(Create); return View("Create", new ExpenseCreateViewModel()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Create(ExpenseCreateViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { await PopulateSelectListsAsync(ct); ViewBag.FormAction = nameof(Create); return View("Create", model); }
        try
        {
            var total = model.AmountBeforeTax + model.TaxAmount;
            var row = await expenses.CreateExpenseAsync(new(Guid.NewGuid(), model.ExpenseDate, model.CategoryId, model.VendorId,
                model.Description, model.AmountBeforeTax, model.TaxAmount,
                [new ExpenseAllocationRequest(model.CentreId, model.RouteId, model.VehicleId, total)]), ct);
            TempData["Status"] = $"Draft expense {row.ExpenseNumber} created."; return RedirectToAction(nameof(Details), new { id = row.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); await PopulateSelectListsAsync(ct); ViewBag.FormAction = nameof(Create); return View("Create", model); }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        try
        {
            var row = await expenses.GetExpenseAsync(id, ct);
            if (row is null) return NotFound();
            if (row.Status != DairyExpenseStatus.Draft || row.RowVersion is null) return BadRequest("Only draft expenses can be edited.");
            await PopulateSelectListsAsync(ct); ViewBag.FormAction = nameof(Edit);
            return View("Create", new ExpenseCreateViewModel { Id = row.Id, ExpectedRowVersion = row.RowVersion, ExpenseDate = row.ExpenseDate,
                CategoryId = row.CategoryId, VendorId = row.VendorId, Description = row.Description,
                AmountBeforeTax = row.AmountBeforeTax, TaxAmount = row.TaxAmount,
                CentreId = row.Allocations.FirstOrDefault()?.CentreId, RouteId = row.Allocations.FirstOrDefault()?.RouteId,
                VehicleId = row.Allocations.FirstOrDefault()?.VehicleId });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, ExpenseCreateViewModel model, CancellationToken ct)
    {
        model.Id = id;
        if (!ModelState.IsValid) { await PopulateSelectListsAsync(ct); ViewBag.FormAction = nameof(Edit); return View("Create", model); }
        try
        {
            var current = await expenses.GetExpenseAsync(id, ct) ?? throw new OperationalOperationException("Expense not found.");
            var total = model.AmountBeforeTax + model.TaxAmount;
            var source = current.Allocations;
            var allocations = new List<ExpenseAllocationRequest>();
            var distributed = 0m;
            for (var i = 0; i < source.Count; i++)
            {
                var amount = i == source.Count - 1 ? total - distributed
                    : decimal.Round(total * source[i].AllocatedAmount / current.TotalAmount, 2, MidpointRounding.AwayFromZero);
                distributed += amount;
                allocations.Add(new(source[i].CentreId, source[i].RouteId, source[i].VehicleId, amount));
            }
            if (allocations.Count == 0) allocations.Add(new(null, null, null, total));
            await expenses.UpdateDraftExpenseAsync(id, new(model.ExpenseDate, model.CategoryId, model.VendorId, model.Description,
                model.AmountBeforeTax, model.TaxAmount, allocations, model.ExpectedRowVersion ?? ""), ct);
            TempData["Status"] = "Draft expense updated."; return RedirectToAction(nameof(Details), new { id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); await PopulateSelectListsAsync(ct); ViewBag.FormAction = nameof(Edit); return View("Create", model); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        try { var row = await expenses.GetExpenseAsync(id, ct); return row is null ? NotFound() : View(row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Submit(Guid id, string expectedRowVersion, CancellationToken ct)
        => await MutateAsync(async () => await expenses.SubmitExpenseAsync(id, new(expectedRowVersion), ct), id, "Expense submitted for approval.");

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, string expectedRowVersion, string? reason, CancellationToken ct)
        => await MutateAsync(async () => await expenses.ApproveExpenseAsync(id, new(reason, expectedRowVersion), ct), id, "Expense approved.");

    [HttpPost]
    public async Task<IActionResult> Reject(Guid id, string expectedRowVersion, string reason, CancellationToken ct)
        => await MutateAsync(async () => await expenses.RejectExpenseAsync(id, new(reason, expectedRowVersion), ct), id, "Expense rejected.");

    [HttpPost]
    public async Task<IActionResult> RecordPayment(Guid id, RecordExpensePaymentRequest request, CancellationToken ct)
    {
        var keyed = request with { IdempotencyKey = request.IdempotencyKey == Guid.Empty ? Guid.NewGuid() : request.IdempotencyKey };
        try { await expenses.RecordPaymentAsync(id, keyed, ct); TempData["Status"] = "Payment recorded."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ReversePayment(Guid id, Guid paymentId, ReverseExpensePaymentRequest request, CancellationToken ct)
    {
        var keyed = request with { IdempotencyKey = request.IdempotencyKey == Guid.Empty ? Guid.NewGuid() : request.IdempotencyKey };
        try { await expenses.ReversePaymentAsync(paymentId, keyed, ct); TempData["Status"] = "Payment reversal recorded."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> CreateAdjustment(Guid id, CreateExpenseAdjustmentRequest request, CancellationToken ct)
    {
        try { await expenses.CreateAdjustmentAsync(id, request, ct); TempData["Status"] = "Correction request submitted for review."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024 + 65536)]
    public async Task<IActionResult> Upload(Guid id, IFormFile file, CancellationToken ct)
    {
        try
        {
            if (file is null) throw new OperationalOperationException("Choose a receipt file.");
            await using var content = file.OpenReadStream(); await expenses.AddAttachmentAsync(id, file.FileName, file.ContentType, content, file.Length, ct);
            TempData["Status"] = "Receipt uploaded and scan status recorded.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Download(Guid attachmentId, CancellationToken ct)
    {
        try { var file = await expenses.GetAttachmentAsync(attachmentId, ct); return file is null ? NotFound() : File(file.Content, file.ContentType, file.FileName); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Categories(CancellationToken ct)
    {
        try { return View(await expenses.GetCategoriesAsync(ct)); } catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        try { return View(new ExpenseSettingsViewModel { Settings = await expenses.GetSettingsAsync(ct), Policies = await expenses.GetReceiptPoliciesAsync(ct), Categories = await expenses.GetCategoriesAsync(ct) }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> UpdateSettings(UpdateTenantExpenseSettingsRequest request, CancellationToken ct)
    {
        try { await expenses.UpdateSettingsAsync(request, ct); TempData["Status"] = "Expense settings updated."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost]
    public async Task<IActionResult> CreateReceiptPolicy(CreateExpenseReceiptPolicyRequest request, CancellationToken ct)
    {
        try { await expenses.CreateReceiptPolicyAsync(request, ct); TempData["Status"] = "Receipt policy version added."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Settings));
    }

    [HttpGet]
    public async Task<IActionResult> Vehicles(CancellationToken ct)
    {
        try { return View(await expenses.GetVehiclesAsync(ct)); } catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateVehicle(CreateExpenseVehicleRequest request, CancellationToken ct)
    {
        try { await expenses.CreateVehicleAsync(request, ct); TempData["Status"] = "Vehicle added."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Vehicles));
    }

    [HttpPost]
    public async Task<IActionResult> CreateCategory(CreateExpenseCategoryRequest request, CancellationToken ct)
    {
        try { await expenses.CreateCategoryAsync(request, ct); TempData["Status"] = "Expense category created."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet]
    public async Task<IActionResult> Recurring(CancellationToken ct)
    {
        try { ViewBag.Categories = await expenses.GetCategoriesAsync(ct); ViewBag.Vendors = await expenses.GetVendorsAsync(null, ct); ViewBag.Vehicles = await expenses.GetVehiclesAsync(ct); return View(await expenses.GetRecurringSchedulesAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateRecurring(CreateRecurringExpenseRequest request, CancellationToken ct)
    {
        try { await expenses.CreateRecurringScheduleAsync(request, ct); TempData["Status"] = "Recurring schedule created; generated entries remain drafts."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Recurring));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleRecurring(Guid id, bool paused, string expectedRowVersion, CancellationToken ct)
    {
        try { await expenses.SetRecurringSchedulePausedAsync(id, paused, expectedRowVersion, ct); TempData["Status"] = paused ? "Schedule paused." : "Schedule resumed."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Recurring));
    }

    [HttpGet]
    public async Task<IActionResult> Budget(int? year, int? month, CancellationToken ct)
    {
        var now = DateTime.Today; var y = year ?? now.Year; var m = month ?? now.Month;
        try { ViewBag.Categories = await expenses.GetCategoriesAsync(ct); ViewBag.Centres = await CentreOptionsAsync(ct); ViewBag.Year = y; ViewBag.Month = m; return View(await expenses.GetBudgetAsync(y, m, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateBudget(UpdateExpenseBudgetRequest request, CancellationToken ct)
    {
        try { await expenses.CreateOrReviseBudgetAsync(request, ct); TempData["Status"] = "Budget saved as a draft revision."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Budget), new { year = request.Year, month = request.Month });
    }

    [HttpPost]
    public async Task<IActionResult> ApproveBudget(Guid id, string reason, string expectedRowVersion, int year, int month, CancellationToken ct)
    {
        try { await expenses.ApproveBudgetAsync(id, reason, expectedRowVersion, ct); TempData["Status"] = "Budget approved."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Budget), new { year, month });
    }

    [HttpGet]
    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to, Guid? centreId, CancellationToken ct)
    {
        var end = to ?? DateOnly.FromDateTime(DateTime.Today); var start = from ?? new DateOnly(end.Year, end.Month, 1);
        try
        {
            if (tenantContext.IsManager && !tenantContext.IsOwner && !centreId.HasValue)
                centreId = await db.ChillingCentreUserAssignments.AsNoTracking().Where(x => x.TenantId == tenantContext.TenantId
                    && x.UserId == tenantContext.UserId && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive)
                    .OrderBy(x => x.ChillingCentreId).Select(x => (Guid?)x.ChillingCentreId).FirstOrDefaultAsync(ct);
            if (tenantContext.IsManager && !tenantContext.IsOwner && !centreId.HasValue)
                throw new UnauthorizedAccessException("Assign this manager to a centre before opening centre-scoped expense reports.");
            var vm = new ExpenseReportViewModel { From = start, To = end, CentreId = centreId,
                Summary = await expenses.GetSummaryReportAsync(start, end, centreId, ct), Categories = await expenses.GetCategoryReportAsync(start, end, ct) };
            ViewBag.Centres = await CentreOptionsAsync(ct); return View(vm);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> FinalizeReport(FinalizeExpenseReportRequest request, CancellationToken ct)
    {
        try { await expenses.FinalizeReportAsync(request, ct); TempData["Status"] = "Report snapshot finalized. Later changes do not rewrite this snapshot."; }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Reports), new { from = request.FromDate, to = request.ToDate, centreId = request.CentreId });
    }

    [HttpGet]
    public async Task<IActionResult> Export(DateOnly from, DateOnly to, CancellationToken ct)
    {
        try { return File(await expenses.ExportExpensesCsvAsync(from, to, ct), "text/csv; charset=utf-8", $"dairy-expenses-{from:yyyyMMdd}-{to:yyyyMMdd}.csv"); }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Reports)); }
    }

    private async Task<IActionResult> MutateAsync(Func<Task<DairyExpenseDetails>> action, Guid id, string success)
    {
        try { await action(); TempData["Status"] = success; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (ex is OperationalOperationException or DbUpdateConcurrencyException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateSelectListsAsync(CancellationToken ct)
    {
        ViewBag.Categories = await expenses.GetCategoriesAsync(ct); ViewBag.Vendors = await expenses.GetVendorsAsync(null, ct);
        ViewBag.Centres = await CentreOptionsAsync(ct); ViewBag.Routes = await db.CollectionRoutes.AsNoTracking()
            .Where(x => x.TenantId == tenantContext.TenantId && x.IsActive).OrderBy(x => x.RouteName).Select(x => new SelectItem(x.Id, x.RouteName)).ToListAsync(ct);
        ViewBag.Vehicles = await expenses.GetVehiclesAsync(ct);
    }

    private async Task<List<SelectItem>> CentreOptionsAsync(CancellationToken ct)
    {
        var query = db.ChillingCentres.AsNoTracking().Where(x => x.TenantId == tenantContext.TenantId && x.IsActive);
        if (tenantContext.IsManager && !tenantContext.IsOwner)
        {
            var assigned = await db.ChillingCentreUserAssignments.AsNoTracking().Where(x => x.TenantId == tenantContext.TenantId
                    && x.UserId == tenantContext.UserId && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive)
                .Select(x => x.ChillingCentreId).Distinct().ToArrayAsync(ct);
            query = query.Where(x => assigned.Contains(x.Id));
        }
        return await query.OrderBy(x => x.CentreName).Select(x => new SelectItem(x.Id, x.CentreName)).ToListAsync(ct);
    }

    public sealed record SelectItem(Guid Id, string Name);
}
