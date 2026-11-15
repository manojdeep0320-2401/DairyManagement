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

[Authorize(Roles = DairyRoles.Owner)]
[DairyManagement.Core.Security.SaasFeature("CORE_OPERATIONS")]
public sealed class MilkCollectionPermissionsController(ApplicationDbContext db,
    ITenantMilkCollectionPermissionService permissions, ITenantContext tenantContext) : Controller
{
    public async Task<IActionResult> Index()
    {
        try { return View(await LoadAsync(null, TenantMilkCollectionPermission.CorrectCollections)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Grant(MilkCollectionPermissionAdminViewModel model)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(model.UserId))
            ModelState.AddModelError(string.Empty, "Choose a dairy user and permission.");
        if (!ModelState.IsValid) return View("Index", await LoadAsync(model.UserId, model.Permission));
        try
        {
            await permissions.GrantAsync(new TenantPermissionGrantRequest(model.UserId!, model.Permission), HttpContext.RequestAborted);
            TempData["Status"] = "Permission request submitted. A different Owner must approve it before access changes.";
            return RedirectToAction(nameof(Index));
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View("Index", await LoadAsync(model.UserId, model.Permission));
    }

    [HttpPost]
    public async Task<IActionResult> Revoke(Guid id)
    {
        try
        {
            await permissions.RevokeAsync(id, HttpContext.RequestAborted);
            TempData["Status"] = "Permission denial request submitted for review by a different Owner.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Index));
    }

    private async Task<MilkCollectionPermissionAdminViewModel> LoadAsync(string? selected, TenantMilkCollectionPermission permission)
    {
        if (!tenantContext.IsOwner || !tenantContext.TenantId.HasValue) throw new UnauthorizedAccessException();
        var tenantId = tenantContext.TenantId.Value;
        var users = await db.Users.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive)
            .OrderBy(x => x.FullName).Select(x => new TenantMilkCollectionPermissionUser(x.Id, x.FullName, x.Email ?? ""))
            .ToListAsync(HttpContext.RequestAborted);
        return new MilkCollectionPermissionAdminViewModel
        {
            UserId = selected, Permission = permission, Users = users,
            Grants = await permissions.ListAsync(HttpContext.RequestAborted)
        };
    }
}
