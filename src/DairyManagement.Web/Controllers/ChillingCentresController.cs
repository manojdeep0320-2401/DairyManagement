using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.AccessChillingCentres)]
[DairyManagement.Core.Security.SaasFeature("CHILLING_CENTRES")]
public sealed class ChillingCentresController(IChillingCentreService chilling,
    ITenantMilkCollectionPermissionService permissions) : Controller
{
    public async Task<IActionResult> Index(string? search, bool? isActive, int page = 1, CancellationToken ct = default)
    {
        try
        {
            return View(new ChillingCentreIndexViewModel
            {
                Page = await chilling.SearchCentresAsync(search, isActive, page, 25, ct),
                Search = search, IsActive = isActive
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public IActionResult Create() => View("Edit", new ChillingCentreEditViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ChillingCentreEditViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Edit", model);
        try
        {
            var result = await chilling.CreateCentreAsync(model.ToCreate(), ct);
            TempData["Status"] = $"Chilling centre {result.CentreCode} created.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View("Edit", model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        try
        {
            var centre = await chilling.GetCentreAsync(id, ct);
            if (centre is null) return NotFound();
            var canManageStaff = User.IsInRole(DairyRoles.Owner)
                || User.IsInRole(DairyRoles.Manager) && await permissions.HasAsync(TenantMilkCollectionPermission.ChillingStaffManage, ct);
            var canManageTanks = User.IsInRole(DairyRoles.Owner)
                || User.IsInRole(DairyRoles.Manager) && await permissions.HasAsync(TenantMilkCollectionPermission.ChillingTanksManage, ct);
            IReadOnlyList<ChillingCentreStaffDetails> users = [];
            if (canManageStaff) users = await chilling.GetAssignableUsersAsync(id, ct);
            return View(new ChillingCentreDetailsPageViewModel
            {
                Centre = centre, AssignableUsers = users, CanManageStaff = canManageStaff, CanManageTanks = canManageTanks,
                NewTank = new MilkStorageTankForm { CentreId = id }
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        try
        {
            var centre = await chilling.GetCentreAsync(id, ct);
            return centre is null ? NotFound() : View(ChillingCentreEditViewModel.From(centre));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, ChillingCentreEditViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var centre = await chilling.UpdateCentreAsync(id, model.ToUpdate(), ct);
            if (centre is null) return NotFound();
            TempData["Status"] = "Chilling centre updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignStaff(Guid id, ChillingStaffAssignmentForm model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Choose an eligible user and assignment type."; return RedirectToAction(nameof(Details), new { id }); }
        try
        {
            await chilling.AssignStaffAsync(id, new AssignChillingCentreStaffRequest(model.UserId, model.AssignmentType), ct);
            TempData["Status"] = "Centre staff assignment saved.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeStaff(Guid id, Guid assignmentId, CancellationToken ct)
    {
        try
        {
            if (!await chilling.RevokeStaffAsync(id, assignmentId, ct)) return NotFound();
            TempData["Status"] = "Centre assignment revoked; its history is retained.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTank(Guid id, MilkStorageTankForm model, CancellationToken ct)
    {
        model.CentreId = id;
        if (!ModelState.IsValid) { TempData["Error"] = "Enter valid tank details and capacity."; return RedirectToAction(nameof(Details), new { id }); }
        try
        {
            await chilling.CreateTankAsync(id, model.ToCreate(), ct);
            TempData["Status"] = "Storage tank created.";
        }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> EditTank(Guid id, Guid tankId, CancellationToken ct)
    {
        try
        {
            var tank = (await chilling.GetTanksAsync(id, ct)).SingleOrDefault(x => x.Id == tankId);
            return tank is null ? NotFound() : View("EditTank", MilkStorageTankForm.From(tank));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditTank(Guid id, Guid tankId, MilkStorageTankForm model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("EditTank", model);
        try
        {
            var tank = await chilling.UpdateTankAsync(id, tankId, model.ToUpdate(), ct);
            if (tank is null) return NotFound();
            TempData["Status"] = "Tank settings updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View("EditTank", model);
    }
}
