using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageAssignments)]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class CollectorRouteAssignmentsController(ICollectorRouteAssignmentService assignments, ICollectorService collectors, IRouteService routes) : Controller
{
    public async Task<IActionResult> Index(Guid? collectorId, Guid? routeId, ShiftType? shiftType, bool? isActive, DateOnly? onDate, int page = 1)
    {
        try
        {
            ViewBag.CollectorId = collectorId; ViewBag.RouteId = routeId; ViewBag.ShiftType = shiftType; ViewBag.IsActive = isActive; ViewBag.OnDate = onDate;
            ViewBag.Collectors = (await collectors.SearchAsync(null, true, null, null, "name", false, 1, 100, HttpContext.RequestAborted)).Items;
            ViewBag.Routes = (await routes.SearchAsync(null, true, "name", false, 1, 100, HttpContext.RequestAborted)).Items;
            return View(await assignments.SearchAsync(collectorId, routeId, shiftType, isActive, onDate, page, 25, HttpContext.RequestAborted));
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested) { return new EmptyResult(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpGet] public async Task<IActionResult> Create()
    { await LoadChoices(); return View(new AssignmentFormViewModel()); }
    [HttpPost] public async Task<IActionResult> Create(AssignmentFormViewModel model)
    {
        if (!ModelState.IsValid) { await LoadChoices(); return View(model); }
        try
        {
            var item = await assignments.CreateAsync(new CreateCollectorRouteAssignmentRequest(model.CollectorId, model.RouteId, model.ShiftType, model.EffectiveFrom, model.EffectiveTo), HttpContext.RequestAborted);
            TempData["Status"] = "Collector assigned to route."; return RedirectToAction(nameof(Index));
        }
        catch (OperationalOperationException e) { ModelState.AddModelError(string.Empty, e.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        await LoadChoices(); return View(model);
    }
    [HttpPost] public async Task<IActionResult> End(Guid id, DateOnly effectiveTo)
    {
        try { if (!await assignments.EndAsync(id, new EndCollectorRouteAssignmentRequest(effectiveTo), HttpContext.RequestAborted)) return NotFound(); TempData["Status"] = "Assignment ended and kept in history."; }
        catch (OperationalOperationException e) { TempData["Error"] = e.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Index));
    }
    private async Task LoadChoices()
    {
        ViewBag.Collectors = (await collectors.SearchAsync(null, true, null, null, "name", false, 1, 100, HttpContext.RequestAborted)).Items;
        ViewBag.Routes = (await routes.SearchAsync(null, true, "name", false, 1, 100, HttpContext.RequestAborted)).Items;
        ViewBag.Shifts = Enum.GetValues<ShiftType>();
    }
}
