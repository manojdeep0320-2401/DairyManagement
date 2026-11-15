using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Farmers;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageFarmers)]
[DairyManagement.Core.Security.SaasFeature("FARMER_MANAGEMENT")]
public sealed class FarmersController(IFarmerManagementService farmers, IFarmerWorkbookService workbooks) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        try { return View(await farmers.DashboardAsync(HttpContext.RequestAborted)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> Index(string? search, string? village, bool? isActive, string? sortBy = "name", bool descending = false, int page = 1)
    {
        try
        {
            var result = await farmers.SearchAsync(search, village, isActive, sortBy, descending, page, 25, HttpContext.RequestAborted);
            ViewBag.Search = search;
            ViewBag.Village = village;
            ViewBag.IsActive = isActive;
            ViewBag.SortBy = sortBy;
            ViewBag.Descending = descending;
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public Task<IActionResult> Search(string? search, string? village, bool? isActive, string? sortBy = "name", bool descending = false, int page = 1) =>
        Index(search, village, isActive, sortBy, descending, page);

    [HttpGet]
    public IActionResult Create() => View(new FarmerFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(FarmerFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var farmer = await farmers.CreateAsync(ToCreateRequest(model), HttpContext.RequestAborted);
            TempData["Status"] = $"Farmer {farmer.FarmerCode} registered.";
            return RedirectToAction(nameof(Details), new { id = farmer.Id });
        }
        catch (FarmerOperationException exception) { ModelState.AddModelError(nameof(model.MobileNumber), exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        try
        {
            var farmer = await farmers.GetAsync(id, HttpContext.RequestAborted);
            return farmer is null ? NotFound() : View(ToViewModel(farmer));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, FarmerFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var farmer = await farmers.UpdateAsync(id, ToUpdateRequest(model), HttpContext.RequestAborted);
            if (farmer is null) return NotFound();
            TempData["Status"] = "Farmer details updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (FarmerOperationException exception) { ModelState.AddModelError(nameof(model.MobileNumber), exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        try
        {
            var farmer = await farmers.GetAsync(id, HttpContext.RequestAborted);
            return farmer is null ? NotFound() : View(farmer);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(Guid id, bool isActive)
    {
        try
        {
            if (!await farmers.SetStatusAsync(id, isActive, HttpContext.RequestAborted)) return NotFound();
            TempData["Status"] = isActive ? "Farmer activated." : "Farmer deactivated.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (FarmerOperationException exception)
        {
            TempData["Error"] = exception.Message;
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public IActionResult Import() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(IFormFile? workbook)
    {
        if (workbook is null || workbook.Length is 0 or > 10_000_000
            || !Path.GetExtension(workbook.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ViewBag.Error = "Choose a non-empty .xlsx workbook smaller than 10 MB.";
            return View();
        }
        try
        {
            await using var stream = workbook.OpenReadStream();
            return View(await workbooks.ImportAsync(stream, HttpContext.RequestAborted));
        }
        catch (FarmerWorkbookException exception)
        {
            ViewBag.Error = exception.Message;
            return View();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public IActionResult ImportTemplate()
    {
        Response.Headers.CacheControl = "private, no-store, max-age=0";
        return File(workbooks.CreateTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "farmer-import-template.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(string? search, string? village, bool? isActive)
    {
        try
        {
            var bytes = await workbooks.ExportAsync(search, village, isActive, HttpContext.RequestAborted);
            Response.Headers.CacheControl = "private, no-store, max-age=0";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"farmers-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
        }
        catch (FarmerWorkbookException exception) { return BadRequest(exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private static CreateFarmerRequest ToCreateRequest(FarmerFormViewModel model) =>
        new(model.FullName, model.FatherName, model.MobileNumber, model.AlternateMobileNumber, model.Address,
            model.Village, model.District, model.State, model.Pincode, model.RegistrationDate, model.Remarks);

    private static UpdateFarmerRequest ToUpdateRequest(FarmerFormViewModel model) =>
        new(model.FullName, model.FatherName, model.MobileNumber, model.AlternateMobileNumber, model.Address,
            model.Village, model.District, model.State, model.Pincode, model.RegistrationDate, model.Remarks);

    private static FarmerFormViewModel ToViewModel(FarmerDetails farmer) => new()
    {
        FullName = farmer.FullName,
        FatherName = farmer.FatherName,
        MobileNumber = farmer.MobileNumber,
        AlternateMobileNumber = farmer.AlternateMobileNumber,
        Address = farmer.Address,
        Village = farmer.Village,
        District = farmer.District,
        State = farmer.State,
        Pincode = farmer.Pincode,
        RegistrationDate = farmer.RegistrationDate,
        Remarks = farmer.Remarks
    };
}
