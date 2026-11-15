using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageFarmerSettlements)]
[DairyManagement.Core.Security.SaasFeature("FARMER_LEDGER")]
public sealed class FarmerSettlementsController(IFarmerSettlementService settlements) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid farmerId)
    {
        try
        {
            var items = await settlements.GetForFarmerAsync(farmerId, HttpContext.RequestAborted);
            ViewBag.FarmerId = farmerId;
            ViewBag.CycleDate = (await settlements.GetTenantLocalBusinessDateAsync(HttpContext.RequestAborted)).ToString("yyyy-MM-dd");
            return View(items);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateDraft(Guid farmerId, DateOnly cycleAnchorDate)
    {
        try
        {
            var result = await settlements.CreateOrRefreshDraftAsync(farmerId, cycleAnchorDate, HttpContext.RequestAborted);
            TempData["Status"] = "Settlement draft is ready. Review all lines and blockers before finalization.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception)
        {
            TempData["Error"] = exception.Message;
            return RedirectToAction(nameof(Index), new { farmerId });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        try
        {
            var result = await settlements.GetAsync(id, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            ViewBag.CanFinalize = User.IsInRole(DairyRoles.Owner);
            ViewBag.CanRecordPayment = await settlements.CanRecordPaymentsAsync(HttpContext.RequestAborted);
            ViewBag.PaymentDate = (await settlements.GetTenantLocalBusinessDateAsync(HttpContext.RequestAborted)).ToString("yyyy-MM-dd");
            ViewBag.WhatsAppUrl = "https://wa.me/?text=" + Uri.EscapeDataString(
                $"Settlement for {result.FarmerName} ({result.FarmerCode}), {result.CycleStartDate:dd MMM yyyy} to {result.CycleEndDate:dd MMM yyyy}. Total payable including approved addenda: {result.PayableAmount:0.00}. Attach the settlement PDF and any approved addendum PDFs manually before sending.");
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Finalize(Guid id, string? expectedRowVersion)
    {
        try
        {
            await settlements.FinalizeAsync(id, expectedRowVersion, HttpContext.RequestAborted);
            TempData["Status"] = "Settlement finalized and its source collections are locked.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RecordPayment(Guid id, RecordFarmerPaymentRequest request)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Enter a valid payment date, amount, and method.";
            return RedirectToAction(nameof(Details), new { id });
        }
        try
        {
            await settlements.RecordPaymentAsync(id, request, HttpContext.RequestAborted);
            TempData["Status"] = "Payment recorded in the farmer ledger. This record does not confirm an external bank transfer.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RequestReversal(Guid paymentId, RequestFarmerPaymentReversalRequest request, Guid settlementId)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Enter a valid reversal amount and reason.";
            return RedirectToAction(nameof(Details), new { id = settlementId });
        }
        try
        {
            await settlements.RequestReversalAsync(paymentId, request, HttpContext.RequestAborted);
            TempData["Status"] = "Payment reversal request sent to the dairy Owner for approval.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id = settlementId });
    }

    [HttpGet]
    public async Task<IActionResult> ReviewQueue()
    {
        try
        {
            ViewBag.Collections = await settlements.GetCollectionsRequiringReviewAsync(HttpContext.RequestAborted);
            ViewBag.Reversals = await settlements.GetPendingReversalsAsync(HttpContext.RequestAborted);
            ViewBag.Addenda = await settlements.GetPendingSettlementAddendaAsync(HttpContext.RequestAborted);
            try { ViewBag.SettlementReversals = await settlements.GetPendingSettlementReversalsAsync(HttpContext.RequestAborted); }
            catch (UnauthorizedAccessException) { ViewBag.SettlementReversals = Array.Empty<FarmerSettlementReversalDetails>(); }
            ViewBag.CanClearCollectionReview = await settlements.CanClearCollectionReviewAsync(HttpContext.RequestAborted);
            return View();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> RequestSettlementReversal(Guid id, RequestFarmerSettlementReversalRequest request)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Enter a settlement reversal reason of at least five characters."; return RedirectToAction(nameof(Details), new { id }); }
        try
        {
            await settlements.RequestSettlementReversalAsync(id, request, HttpContext.RequestAborted);
            TempData["Status"] = "Settlement reversal request sent for independent approval.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ReviewSettlementReversal(Guid id, ReviewFarmerSettlementReversalRequest request)
    {
        try
        {
            await settlements.ReviewSettlementReversalAsync(id, request, HttpContext.RequestAborted);
            TempData["Status"] = request.Approve ? "Settlement reversed. Source collections are available for a replacement settlement." : "Settlement reversal rejected.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ReviewQueue));
    }

    [HttpPost]
    public async Task<IActionResult> ClearCollectionReview(Guid collectionId, ClearFarmerCollectionReviewRequest request)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Enter a review reason before clearing the collection."; return RedirectToAction(nameof(ReviewQueue)); }
        try
        {
            await settlements.ClearCollectionReviewAsync(collectionId, request.Reason, request.ExpectedRowVersion, HttpContext.RequestAborted);
            TempData["Status"] = "Collection review cleared and audited.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ReviewQueue));
    }

    [HttpPost]
    public async Task<IActionResult> RequestLateCollectionAddendum(Guid collectionId, RequestFarmerSettlementAddendumRequest request)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Enter an addendum reason with at least five characters."; return RedirectToAction(nameof(ReviewQueue)); }
        try
        {
            await settlements.RequestLateCollectionAddendumAsync(collectionId, request, HttpContext.RequestAborted);
            TempData["Status"] = "Late collection payable addendum is awaiting Owner approval.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ReviewQueue));
    }

    [HttpPost]
    public async Task<IActionResult> ReviewSettlementAddendum(Guid id, bool approve, string? reviewNotes, string? expectedRowVersion)
    {
        try
        {
            await settlements.ReviewSettlementAddendumAsync(id,
                new ReviewFarmerSettlementAddendumRequest(approve, reviewNotes, expectedRowVersion), HttpContext.RequestAborted);
            TempData["Status"] = approve ? "Payable addendum approved and posted to the ledger." : "Payable addendum rejected.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ReviewQueue));
    }

    [HttpPost]
    public async Task<IActionResult> ReviewReversal(Guid id, bool approve, string? reviewNotes, string? expectedRowVersion)
    {
        try
        {
            await settlements.ReviewReversalAsync(id,
                new ReviewFarmerPaymentReversalRequest(approve, reviewNotes, expectedRowVersion), HttpContext.RequestAborted);
            TempData["Status"] = approve ? "Payment reversal approved and posted to the append-only ledger." : "Payment reversal rejected.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ReviewQueue));
    }

    [HttpGet]
    public async Task<IActionResult> PreviewPdf(Guid id) => await DownloadPdfAsync(id, preview: true);

    [HttpGet]
    public async Task<IActionResult> Pdf(Guid id) => await DownloadPdfAsync(id, preview: false);

    [HttpGet]
    public async Task<IActionResult> AddendumPdf(Guid settlementId, Guid addendumId)
    {
        try
        {
            var settlement = await settlements.GetAsync(settlementId, HttpContext.RequestAborted);
            if (settlement is null) return NotFound();
            var addendum = settlement.Addenda.SingleOrDefault(x => x.Id == addendumId);
            if (addendum is null || addendum.Status != FarmerSettlementAddendumStatus.Approved) return NotFound();
            Response.Headers.CacheControl = "private, no-store, max-age=0";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";
            return File(FarmerSettlementPdfDocument.GenerateAddendum(settlement, addendum), "application/pdf",
                $"settlement-addendum-{settlement.FarmerCode}-{addendum.CollectionDate:yyyyMMdd}.pdf");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task<IActionResult> DownloadPdfAsync(Guid id, bool preview)
    {
        try
        {
            var result = await settlements.GetAsync(id, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            if (result.Status != FarmerSettlementStatus.Finalized) return BadRequest("Finalize the settlement before generating its shareable statement.");
            Response.Headers.CacheControl = "private, no-store, max-age=0";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";
            var bytes = FarmerSettlementPdfDocument.Generate(result);
            return preview ? File(bytes, "application/pdf")
                : File(bytes, "application/pdf", $"settlement-{result.FarmerCode}-{result.CycleStartDate:yyyyMMdd}.pdf");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
