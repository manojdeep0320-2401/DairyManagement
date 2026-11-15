using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageVillages)]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class VillagesController(IVillageService villages) : Controller
{
    public async Task<IActionResult> Index(string? search, bool? isActive, int page = 1)
    {
        try { ViewBag.Search = search; ViewBag.IsActive = isActive; return View(await villages.SearchAsync(search, isActive, page, 25, HttpContext.RequestAborted)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpGet] public IActionResult Create() => View(new VillageFormViewModel());
    [HttpPost] public async Task<IActionResult> Create(VillageFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try { var item = await villages.CreateAsync(new CreateVillageRequest(model.VillageName, model.District, model.State), HttpContext.RequestAborted); TempData["Status"] = "Village added."; return RedirectToAction(nameof(Index)); }
        catch (OperationalOperationException e) { ModelState.AddModelError(string.Empty, e.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }
    [HttpGet] public async Task<IActionResult> Edit(Guid id)
    { try { var item = await villages.GetAsync(id, HttpContext.RequestAborted); return item is null ? NotFound() : View(new VillageFormViewModel { VillageName = item.VillageName, District = item.District, State = item.State, IsActive = item.IsActive }); } catch (UnauthorizedAccessException) { return Forbid(); } }
    [HttpPost] public async Task<IActionResult> Edit(Guid id, VillageFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try { var item = await villages.UpdateAsync(id, new UpdateVillageRequest(model.VillageName, model.District, model.State, model.IsActive), HttpContext.RequestAborted); if (item is null) return NotFound(); TempData["Status"] = "Village updated."; return RedirectToAction(nameof(Index)); }
        catch (OperationalOperationException e) { ModelState.AddModelError(string.Empty, e.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }
}
