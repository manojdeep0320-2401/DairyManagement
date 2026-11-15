using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Roles = DairyRoles.Owner)]
[DairyManagement.Core.Security.SaasFeature("CORE_OPERATIONS")]
public sealed class UsersController(IUserManagementService users, ITenantContext tenant, ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? search, Guid? tenantId, int page = 1)
    {
        var scopedTenant = tenant.IsPlatformAdmin ? tenantId : tenant.TenantId;
        ViewBag.Search = search; ViewBag.TenantId = tenantId; ViewBag.IsPlatformAdmin = tenant.IsPlatformAdmin;
        return View(await users.SearchAsync(search, scopedTenant, page, 25, HttpContext.RequestAborted));
    }

    public async Task<IActionResult> Details(string id, Guid? tenantId)
    {
        var user = await users.GetAsync(id, tenant.IsPlatformAdmin ? tenantId : tenant.TenantId, HttpContext.RequestAborted);
        return user is null ? NotFound() : View(user);
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid? tenantId)
    {
        await PopulateCreateViewDataAsync();
        return View(new CreateUserViewModel { TenantId = tenant.IsPlatformAdmin ? tenantId : tenant.TenantId, Role = tenant.IsPlatformAdmin ? DairyRoles.Owner : DairyRoles.Collector });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserViewModel model)
    {
        await PopulateCreateViewDataAsync();
        if (!ModelState.IsValid) return View(model);
        try
        {
            var user = await users.CreateAsync(new CreateUserRequest(model.FullName, model.Email, model.PhoneNumber, model.InitialPassword, model.TenantId, model.Role), HttpContext.RequestAborted);
            TempData["Status"] = "User created.";
            return RedirectToAction(nameof(Details), new { id = user.Id, tenantId = user.TenantId });
        }
        catch (IdentityOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    private async Task PopulateCreateViewDataAsync()
    {
        ViewBag.Roles = tenant.IsPlatformAdmin ? DairyRoles.All : [DairyRoles.Manager, DairyRoles.Collector, DairyRoles.ChillingCentreOperator, DairyRoles.Supervisor, DairyRoles.Worker];
        if (!tenant.IsPlatformAdmin) return;

        ViewBag.ActiveTenants = await db.Tenants.AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.DairyName)
            .Select(item => new SelectListItem($"{item.DairyName} ({item.TenantCode})", item.Id.ToString()))
            .ToListAsync(HttpContext.RequestAborted);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, Guid? tenantId)
    {
        var user = await users.GetAsync(id, tenant.IsPlatformAdmin ? tenantId : tenant.TenantId, HttpContext.RequestAborted);
        if (user is null) return NotFound();
        ViewBag.CanChangeRole = user.Id != tenant.UserId;
        ViewBag.Roles = ViewBag.CanChangeRole ? (tenant.IsPlatformAdmin ? DairyRoles.All : [DairyRoles.Manager, DairyRoles.Collector, DairyRoles.ChillingCentreOperator, DairyRoles.Supervisor, DairyRoles.Worker]) : user.Roles.ToArray();
        return View(new EditUserViewModel { Id = user.Id, FullName = user.FullName, PhoneNumber = user.PhoneNumber, Role = user.Roles.FirstOrDefault() ?? DairyRoles.Collector, TenantId = user.TenantId });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(EditUserViewModel model)
    {
        ViewBag.CanChangeRole = model.Id != tenant.UserId;
        if (ViewBag.CanChangeRole)
            ViewBag.Roles = tenant.IsPlatformAdmin ? DairyRoles.All : [DairyRoles.Manager, DairyRoles.Collector, DairyRoles.ChillingCentreOperator, DairyRoles.Supervisor, DairyRoles.Worker];
        else
        {
            var current = await users.GetAsync(model.Id, tenant.IsPlatformAdmin ? model.TenantId : tenant.TenantId, HttpContext.RequestAborted);
            if (current is null) return NotFound();
            ViewBag.Roles = current.Roles.ToArray();
            model.Role = current.Roles.FirstOrDefault() ?? model.Role;
        }
        if (!ModelState.IsValid) return View(model);
        try
        {
            var user = await users.UpdateAsync(model.Id, new UpdateUserRequest(model.FullName, model.PhoneNumber, model.Role), tenant.IsPlatformAdmin ? model.TenantId : tenant.TenantId, HttpContext.RequestAborted);
            if (user is null) return NotFound();
            TempData["Status"] = "User updated.";
            return RedirectToAction(nameof(Details), new { id = user.Id, tenantId = user.TenantId });
        }
        catch (IdentityOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(string id, bool isActive, Guid? tenantId)
    {
        try
        {
            if (!await users.SetActiveAsync(id, isActive, tenant.IsPlatformAdmin ? tenantId : tenant.TenantId, HttpContext.RequestAborted)) return NotFound();
            TempData["Status"] = isActive ? "User activated." : "User deactivated.";
            return RedirectToAction(nameof(Details), new { id, tenantId });
        }
        catch (IdentityOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Details), new { id, tenantId }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
