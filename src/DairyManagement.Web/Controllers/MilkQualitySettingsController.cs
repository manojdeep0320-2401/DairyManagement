using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageQualitySettings)]
[AutoValidateAntiforgeryToken]
[DairyManagement.Core.Security.SaasFeature("MILK_QUALITY")]
public sealed class MilkQualitySettingsController(IMilkQualityConfigurationService quality) : Controller
{
    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(Configuration));

    [HttpGet]
    public async Task<IActionResult> Configuration(CancellationToken ct)
    {
        try
        {
            var history = await quality.GetConfigurationHistoryAsync(ct);
            var latest = history.OrderByDescending(x => x.VersionNumber).First();
            return View(new TenantQualityConfigurationPageViewModel
            {
                History = history,
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                QualityTestingRequired = latest.QualityTestingRequired,
                ExpectedLatestRowVersion = latest.RowVersion
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Configuration(TenantQualityConfigurationPageViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.History = await quality.GetConfigurationHistoryAsync(ct);
            return View(model);
        }
        try
        {
            await quality.CreateConfigurationVersionAsync(new TenantQualityConfigurationRequest(
                model.EffectiveFrom, model.QualityTestingRequired, model.ExpectedLatestRowVersion), ct);
            TempData["Status"] = "A new quality policy version was saved. Earlier effective dates keep their prior setting.";
            return RedirectToAction(nameof(Configuration));
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        model.History = await quality.GetConfigurationHistoryAsync(ct);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Standards(MilkType? milkType, MilkQualityStandardStatus? status, CancellationToken ct)
    {
        try
        {
            return View(new MilkQualityStandardsPageViewModel
            {
                MilkTypeFilter = milkType,
                StatusFilter = status,
                Items = await quality.GetStandardsAsync(milkType, status, ct)
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public IActionResult CreateStandard() => View("EditStandard", new MilkQualityStandardEditViewModel());

    [HttpPost]
    public async Task<IActionResult> CreateStandard(MilkQualityStandardEditViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("EditStandard", model);
        try
        {
            await quality.CreateStandardDraftAsync(model.ToRequest(), ct);
            TempData["Status"] = "Quality standard draft saved. It will not affect milk until an authorized user approves it.";
            return RedirectToAction(nameof(Standards));
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View("EditStandard", model);
    }

    [HttpGet]
    public async Task<IActionResult> EditStandard(Guid id, CancellationToken ct)
    {
        try
        {
            var item = await quality.GetStandardAsync(id, ct);
            if (item is null) return NotFound();
            if (item.Status != MilkQualityStandardStatus.Draft) return RedirectToAction(nameof(Standards));
            return View(MilkQualityStandardEditViewModel.FromDetails(item));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> EditStandard(Guid id, MilkQualityStandardEditViewModel model, CancellationToken ct)
    {
        if (model.Id != id) return BadRequest();
        if (!ModelState.IsValid) return View(model);
        try
        {
            await quality.UpdateStandardDraftAsync(id, model.ToRequest(), ct);
            TempData["Status"] = "Quality standard draft updated.";
            return RedirectToAction(nameof(Standards));
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> ApproveStandard(Guid id, string expectedRowVersion, CancellationToken ct)
    {
        try
        {
            await quality.ApproveStandardAsync(id, new MilkQualityStandardApprovalRequest(expectedRowVersion), ct);
            TempData["Status"] = "Quality standard approved for its effective period.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Standards));
    }

    [HttpPost]
    public async Task<IActionResult> RetireStandard(Guid id, DateOnly effectiveTo, string expectedRowVersion, CancellationToken ct)
    {
        try
        {
            await quality.RetireStandardAsync(id, new RetireMilkQualityStandardRequest(effectiveTo, expectedRowVersion), ct);
            TempData["Status"] = "Quality standard scheduled to end on the selected date.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Standards));
    }
}
