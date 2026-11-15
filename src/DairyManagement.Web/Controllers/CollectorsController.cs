using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageCollectors)]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class CollectorsController(ICollectorService collectors, IRouteService routes, ITenantContext tenantContext,
    UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Dashboard()
    { try { return View(await collectors.DashboardAsync(HttpContext.RequestAborted)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    public async Task<IActionResult> Index(string? search, bool? isActive, string? village, Guid? routeId, string? sortBy = "name", bool descending = false, int page = 1)
    {
        try
        {
            var result = await collectors.SearchAsync(search, isActive, village, routeId, sortBy, descending, page, 25, HttpContext.RequestAborted);
            ViewBag.Search = search; ViewBag.IsActive = isActive; ViewBag.Village = village; ViewBag.RouteId = routeId; ViewBag.SortBy = sortBy; ViewBag.Descending = descending;
            ViewBag.Routes = (await routes.SearchAsync(null, true, "name", false, 1, 100, HttpContext.RequestAborted)).Items;
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet] public async Task<IActionResult> Create()
    { await LoadCollectorUsers(null); return View(new CollectorFormViewModel()); }

    [HttpPost] public async Task<IActionResult> Create(CollectorFormViewModel model)
    {
        if (!ModelState.IsValid) { await LoadCollectorUsers(model.ApplicationUserId); return View(model); }
        try
        {
            var item = await collectors.CreateAsync(ToCreate(model), HttpContext.RequestAborted);
            TempData["Status"] = $"Collector {item.CollectorCode} registered.";
            return RedirectToAction(nameof(Details), new { id = item.Id });
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        await LoadCollectorUsers(model.ApplicationUserId); return View(model);
    }

    [HttpGet] public async Task<IActionResult> Edit(Guid id)
    {
        try
        {
            var item = await collectors.GetAsync(id, HttpContext.RequestAborted);
            if (item is null) return NotFound();
            await LoadCollectorUsers(item.ApplicationUserId);
            return View(new CollectorFormViewModel { FullName = item.FullName, FatherName = item.FatherName, MobileNumber = item.MobileNumber,
                AlternateMobileNumber = item.AlternateMobileNumber, Address = item.Address, Village = item.Village, District = item.District,
                State = item.State, Pincode = item.Pincode, JoiningDate = item.JoiningDate, EmploymentType = item.EmploymentType,
                Remarks = item.Remarks, ApplicationUserId = item.ApplicationUserId });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost] public async Task<IActionResult> Edit(Guid id, CollectorFormViewModel model)
    {
        if (!ModelState.IsValid) { await LoadCollectorUsers(model.ApplicationUserId); return View(model); }
        try
        {
            var item = await collectors.UpdateAsync(id, ToUpdate(model), HttpContext.RequestAborted);
            if (item is null) return NotFound();
            TempData["Status"] = "Collector details updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        await LoadCollectorUsers(model.ApplicationUserId); return View(model);
    }

    [HttpGet] public async Task<IActionResult> Details(Guid id)
    { try { var item = await collectors.GetAsync(id, HttpContext.RequestAborted); return item is null ? NotFound() : View(item); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost] public async Task<IActionResult> SetStatus(Guid id, bool isActive)
    {
        try
        {
            if (!await collectors.SetStatusAsync(id, isActive, HttpContext.RequestAborted)) return NotFound();
            TempData["Status"] = isActive ? "Collector activated." : "Collector deactivated. Any active route assignments were ended.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Details), new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task LoadCollectorUsers(string? selected)
    {
        var tenantId = tenantContext.TenantId;
        if (!tenantId.HasValue) throw new UnauthorizedAccessException("An active dairy tenant is required.");
        var eligible = await users.Users.AsNoTracking().Where(item => item.TenantId == tenantId && item.IsActive).OrderBy(item => item.FullName).ToListAsync(HttpContext.RequestAborted);
        var options = new List<SelectListItem> { new("No login linked", "") };
        foreach (var user in eligible)
            if (await users.IsInRoleAsync(user, DairyRoles.Collector)) options.Add(new SelectListItem($"{user.FullName} · {user.Email}", user.Id, user.Id == selected));
        ViewBag.CollectorUsers = options;
    }

    private static CreateCollectorRequest ToCreate(CollectorFormViewModel model) => new(model.FullName, model.FatherName, model.MobileNumber,
        model.AlternateMobileNumber, model.Address, model.Village, model.District, model.State, model.Pincode, model.JoiningDate,
        model.EmploymentType, model.Remarks, model.ApplicationUserId);
    private static UpdateCollectorRequest ToUpdate(CollectorFormViewModel model) => new(model.FullName, model.FatherName, model.MobileNumber,
        model.AlternateMobileNumber, model.Address, model.Village, model.District, model.State, model.Pincode, model.JoiningDate,
        model.EmploymentType, model.Remarks, model.ApplicationUserId);
}

[Authorize(Roles = DairyRoles.Collector)]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class CollectorPortalController(ICollectorService collectors) : Controller
{
    [HttpGet] public async Task<IActionResult> MyRoutes()
    {
        try
        {
            var profile = await collectors.GetCurrentCollectorAsync(HttpContext.RequestAborted);
            if (profile is null) return View("NotLinked");
            ViewBag.Collector = profile;
            return View(await collectors.GetCurrentCollectorRoutesAsync(HttpContext.RequestAborted));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
