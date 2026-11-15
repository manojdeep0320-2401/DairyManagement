using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewFarmerLedger)]
[DairyManagement.Core.Security.SaasFeature("FARMER_LEDGER")]
public sealed class FarmerLedgerController(IFarmerLedgerService ledger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid farmerId, DateOnly? from, DateOnly? to,
        FarmerLedgerEntryType? entryType, int page = 1)
    {
        try
        {
            var result = await ledger.GetLedgerAsync(farmerId, from, to, entryType, page, 50, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            ViewBag.From = from;
            ViewBag.To = to;
            ViewBag.EntryType = entryType;
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction("Details", "Farmers", new { id = farmerId }); }
    }

    [HttpPost]
    public async Task<IActionResult> SetOpeningBalance(Guid farmerId, SetFarmerOpeningBalanceRequest request)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Enter a valid opening balance, effective date, and reason.";
            return RedirectToAction(nameof(Index), new { farmerId });
        }
        try
        {
            await ledger.SetOpeningBalanceAsync(farmerId, request, HttpContext.RequestAborted);
            TempData["Status"] = "Verified go-live balance recorded in the farmer ledger.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Index), new { farmerId });
    }
}
