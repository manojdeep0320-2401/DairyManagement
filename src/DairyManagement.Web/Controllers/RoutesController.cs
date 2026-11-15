using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageRoutes)]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class RoutesController(IRouteService routes, IVillageService villages) : Controller
{
    public async Task<IActionResult> Index(string? search, bool? isActive, string? sortBy = "name", bool descending = false, int page = 1)
    {
        try
        {
            var model = await routes.SearchAsync(search, isActive, sortBy, descending, page, 25, HttpContext.RequestAborted);
            ViewBag.Search = search; ViewBag.IsActive = isActive; ViewBag.SortBy = sortBy; ViewBag.Descending = descending;
            return View(model);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet] public IActionResult Create() => View(new RouteFormViewModel());
    [HttpPost] public async Task<IActionResult> Create(RouteFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try { var item = await routes.CreateAsync(new CreateRouteRequest(model.RouteName, model.Description), HttpContext.RequestAborted); TempData["Status"] = $"Route {item.RouteCode} created."; return RedirectToAction(nameof(Details), new { id = item.Id }); }
        catch (OperationalOperationException e) { ModelState.AddModelError(string.Empty, e.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpGet] public async Task<IActionResult> Edit(Guid id)
    { try { var item = await routes.GetAsync(id, HttpContext.RequestAborted); return item is null ? NotFound() : View(new RouteFormViewModel { RouteName = item.RouteName, Description = item.Description }); } catch (UnauthorizedAccessException) { return Forbid(); } }
    [HttpPost] public async Task<IActionResult> Edit(Guid id, RouteFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try { var item = await routes.UpdateAsync(id, new UpdateRouteRequest(model.RouteName, model.Description), HttpContext.RequestAborted); if (item is null) return NotFound(); TempData["Status"] = "Route updated."; return RedirectToAction(nameof(Details), new { id }); }
        catch (OperationalOperationException e) { ModelState.AddModelError(string.Empty, e.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpGet] public async Task<IActionResult> Details(Guid id)
    {
        try
        {
            var item = await routes.GetAsync(id, HttpContext.RequestAborted);
            if (item is null) return NotFound();
            ViewBag.AvailableVillages = (await villages.SearchAsync(null, true, 1, 100, HttpContext.RequestAborted)).Items
                .Where(village => item.Villages.All(link => link.VillageId != village.Id || !link.IsActive)).ToArray();
            return View(item);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost] public async Task<IActionResult> AddVillage(Guid id, Guid villageId, int stopOrder)
    {
        try { await routes.SetVillageAsync(id, new RouteVillageRequest(villageId, stopOrder), HttpContext.RequestAborted); TempData["Status"] = "Village added to route."; }
        catch (OperationalOperationException e) { TempData["Error"] = e.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost] public async Task<IActionResult> UpdateVillage(Guid id, Guid villageId, int stopOrder, bool isActive)
    {
        try { await routes.UpdateVillageAsync(id, villageId, new UpdateRouteVillageRequest(stopOrder, isActive), HttpContext.RequestAborted); TempData["Status"] = isActive ? "Route stop updated." : "Village removed from route."; }
        catch (OperationalOperationException e) { TempData["Error"] = e.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost] public async Task<IActionResult> SetStatus(Guid id, bool isActive)
    {
        try { if (!await routes.SetStatusAsync(id, isActive, HttpContext.RequestAborted)) return NotFound(); TempData["Status"] = isActive ? "Route activated." : "Route deactivated; its active collector assignments were ended."; }
        catch (OperationalOperationException e) { TempData["Error"] = e.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }
}
