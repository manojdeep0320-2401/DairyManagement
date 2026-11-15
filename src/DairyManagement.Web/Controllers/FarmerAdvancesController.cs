using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageFarmerAdvances)]
[DairyManagement.Core.Security.SaasFeature("FARMER_LEDGER")]
public sealed class FarmerAdvancesController(IFarmerAdvanceService advances) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, FarmerAdvanceStatus? status, Guid? farmerId, int page = 1)
    {
        try
        {
            ViewBag.Dashboard = await advances.GetDashboardAsync(HttpContext.RequestAborted);
            ViewBag.Search = search; ViewBag.Status = status; ViewBag.FarmerId = farmerId;
            return View(await advances.SearchAsync(search, status, farmerId, page, 25, HttpContext.RequestAborted));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public IActionResult Create(Guid farmerId)
    {
        ViewBag.FarmerId = farmerId;
        return View(new CreateFarmerAdvanceRequest("GENERAL", null, 0.01m, "", DateOnly.FromDateTime(DateTime.Today), null));
    }

    [HttpPost]
    public async Task<IActionResult> Create(Guid farmerId, CreateFarmerAdvanceRequest request)
    {
        if (!ModelState.IsValid) { ViewBag.FarmerId = farmerId; return View(request); }
        try
        {
            var result = await advances.CreateAsync(farmerId, request, HttpContext.RequestAborted);
            TempData["Status"] = "Advance request created as a draft.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); ViewBag.FarmerId = farmerId; return View(request); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        try
        {
            var result = await advances.GetAsync(id, HttpContext.RequestAborted);
            return result is null ? NotFound() : View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Statement(Guid id)
    {
        try
        {
            var result = await advances.GetAsync(id, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            Response.Headers.CacheControl = "private, no-store, max-age=0";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";
            return File(FarmerSettlementPdfDocument.GenerateAdvanceStatement(result), "application/pdf",
                $"advance-statement-{result.FarmerCode}-{result.AdvanceNumber}.pdf");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Update(Guid id, UpdateFarmerAdvanceRequest request)
    {
        try { await advances.UpdateAsync(id, request, HttpContext.RequestAborted); TempData["Status"] = "Draft request updated."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Submit(Guid id, string expectedRowVersion)
    {
        try { await advances.SubmitAsync(id, expectedRowVersion, HttpContext.RequestAborted); TempData["Status"] = "Advance request submitted for approval."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Review(Guid id, ReviewFarmerAdvanceRequest request)
    {
        try { await advances.ReviewAsync(id, request, HttpContext.RequestAborted); TempData["Status"] = request.Approve ? "Advance approved." : "Advance rejected."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(Guid id, string expectedRowVersion)
    {
        try { await advances.CancelAsync(id, expectedRowVersion, HttpContext.RequestAborted); TempData["Status"] = "Advance request cancelled before disbursement."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Disburse(Guid id, RecordFarmerAdvanceDisbursementRequest request)
    {
        try { await advances.RecordDisbursementAsync(id, request, HttpContext.RequestAborted); TempData["Status"] = "Disbursement confirmed and recorded in the farmer ledger."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetRecoveryPlan(Guid id, SetFarmerAdvanceRecoveryPlanRequest request)
    {
        try { await advances.SetRecoveryPlanAsync(id, request, HttpContext.RequestAborted); TempData["Status"] = "Fixed recovery plan added for the selected future cycle."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Repay(Guid id, RecordFarmerAdvanceRepaymentRequest request)
    {
        try { await advances.RecordManualRepaymentAsync(id, request, HttpContext.RequestAborted); TempData["Status"] = "Principal repayment recorded."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RequestReversal(Guid id, Guid recoveryId, RequestFarmerAdvanceReversalRequest request)
    {
        try { await advances.RequestReversalAsync(id, recoveryId, request, HttpContext.RequestAborted); TempData["Status"] = "Repayment reversal sent for a second-person review."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> ReviewQueue()
    {
        try { return View(await advances.GetPendingReversalsAsync(HttpContext.RequestAborted)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> ReviewReversal(Guid id, ReviewFarmerAdvanceReversalRequest request)
    {
        try { await advances.ReviewReversalAsync(id, request, HttpContext.RequestAborted); TempData["Status"] = request.Approve ? "Repayment reversal approved and posted." : "Repayment reversal rejected."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ReviewQueue));
    }

    [HttpGet]
    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to, int page = 1)
    {
        try
        {
            ViewBag.Dashboard = await advances.GetDashboardAsync(HttpContext.RequestAborted);
            ViewBag.From = from; ViewBag.To = to;
            ViewBag.Outstanding = await advances.GetOutstandingReportAsync(page, 25, HttpContext.RequestAborted);
            ViewBag.Recoveries = await advances.GetRecoveryReportAsync(from, to, page, 25, HttpContext.RequestAborted);
            return View();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Reports)); }
    }
}
