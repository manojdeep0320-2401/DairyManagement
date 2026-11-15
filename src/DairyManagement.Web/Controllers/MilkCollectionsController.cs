using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewMilkCollections)]
[DairyManagement.Core.Security.SaasFeature("CORE_COLLECTION")]
public sealed class MilkCollectionsController(
    IMilkCollectionService collections,
    IMilkCollectionCorrectionService corrections,
    IMilkCollectionSyncService sync,
    ITenantMilkCollectionPermissionService permissions,
    IMilkCollectionAdjustmentService adjustments,
    ICollectorService collectors,
    IRouteService routes,
    IReportExportService reportExports,
    ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? search, DateOnly? from, DateOnly? to, Guid? farmerId,
        Guid? collectorId, Guid? routeId, ShiftType? shiftType, MilkType? milkType,
        MilkCollectionStatus? status, string? sortBy = "date", bool descending = true, int page = 1)
    {
        try
        {
            ViewBag.CanExport = User.IsInRole(DairyRoles.Owner)
                || User.IsInRole(DairyRoles.Manager)
                    && await permissions.HasAsync(TenantMilkCollectionPermission.ReportsExport, HttpContext.RequestAborted);
            ViewBag.Search = search; ViewBag.From = from?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            ViewBag.To = to?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); ViewBag.FarmerId = farmerId;
            ViewBag.CollectorId = collectorId; ViewBag.RouteId = routeId; ViewBag.ShiftType = shiftType;
            ViewBag.MilkType = milkType; ViewBag.Status = status;
            ViewBag.SortBy = sortBy; ViewBag.Descending = descending;
            await LoadHistoryChoicesAsync();
            return View(await collections.SearchAsync(search, from, to, farmerId, collectorId, routeId,
                shiftType, milkType, status, sortBy, descending, page, 25, HttpContext.RequestAborted));
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); return View(new MilkCollectionPage([], 1, 25, 0)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public async Task<IActionResult> Entry()
    {
        var model = new MilkCollectionEntryViewModel();
        try
        {
            var settings = await collections.GetSettingsAsync(HttpContext.RequestAborted);
            ViewBag.SettingsConfigured = settings is not null;
            ViewBag.GpsPolicy = settings?.GpsPolicy ?? TenantGpsPolicy.Optional;
            ViewBag.MaximumGpsAccuracyMeters = settings?.MaximumGpsAccuracyMeters;
            ViewBag.GpsRetentionDays = settings?.GpsRetentionDays;
            if (settings is not null)
            {
                model.CollectionDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)).DateTime);
                model.GpsPolicyRevision = settings.GpsPolicyRevision;
                ViewBag.GpsPolicy = settings.GpsPolicy;
            }
            await LoadChoicesAsync();
            await LoadAnimalChoicesAsync(model.FarmerId);
            return View(model);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public async Task<IActionResult> Entry(MilkCollectionEntryViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadChoicesAsync();
            await LoadAnimalChoicesAsync(model.FarmerId);
            ViewBag.SettingsConfigured = await collections.GetSettingsAsync(HttpContext.RequestAborted) is not null;
            var currentSettings = await collections.GetSettingsAsync(HttpContext.RequestAborted);
            ViewBag.GpsPolicy = currentSettings?.GpsPolicy ?? TenantGpsPolicy.Optional;
            ViewBag.MaximumGpsAccuracyMeters = currentSettings?.MaximumGpsAccuracyMeters;
            ViewBag.GpsRetentionDays = currentSettings?.GpsRetentionDays;
            return View(model);
        }
        try
        {
            var result = await collections.CreateAsync(new CreateMilkCollectionRequest(
                model.FarmerId!.Value, model.CollectionDate, model.ShiftType!.Value, model.MilkType!.Value,
                model.QuantityLitres, model.FatPercentage, model.SNFPercentage, model.CollectorId,
                model.RouteId, model.ClientEntryId, model.Latitude, model.Longitude, model.LocationAccuracyMeters,
                model.LocationCapturedAtUtc, model.DeviceId, model.ClientCreatedAtUtc,
                model.LocationCaptureStatus, model.GpsPolicyRevision, model.AnimalSourceStatus,
                model.AnimalAllocationComplete,
                model.AnimalContributions.Where(x => x.AnimalId.HasValue && x.QuantityLitres.HasValue && x.QuantityLitres.Value > 0)
                    .Select(x => new MilkAnimalContributionRequest(x.AnimalId!.Value, x.QuantityLitres!.Value)).ToArray()), HttpContext.RequestAborted);
            TempData["Status"] = result.AlreadyProcessed
                ? "This collection was already saved; no duplicate was created."
                : $"Milk collection saved for {result.Collection.FarmerCode}. Pricing is pending.";
            return RedirectToAction(nameof(Details), new { id = result.Collection.Id });
        }
        catch (OperationalOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            var currentSettings = await collections.GetSettingsAsync(HttpContext.RequestAborted);
            ViewBag.SettingsConfigured = currentSettings is not null;
            ViewBag.GpsPolicy = currentSettings?.GpsPolicy ?? TenantGpsPolicy.Optional;
            ViewBag.MaximumGpsAccuracyMeters = currentSettings?.MaximumGpsAccuracyMeters;
            ViewBag.GpsRetentionDays = currentSettings?.GpsRetentionDays;
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        await LoadChoicesAsync();
        await LoadAnimalChoicesAsync(model.FarmerId);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> FarmerLookup(string? term, DateOnly? collectionDate)
    {
        if (string.IsNullOrWhiteSpace(term) || term.Trim().Length < 2) return Json(Array.Empty<MilkCollectionFarmerOption>());
        try { return Json(await collections.SearchFarmersAsync(term, 15, HttpContext.RequestAborted, collectionDate)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public async Task<IActionResult> OfflineFarmers(DateOnly? collectionDate)
    {
        try { return Json(await collections.GetOfflineFarmersAsync(collectionDate, 5000, HttpContext.RequestAborted)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public IActionResult OfflineSession([FromServices] IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Json(new
        {
            userId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            tenantId = User.FindFirstValue("tenantid"),
            requestToken = tokens.RequestToken
        });
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public async Task<IActionResult> Sync([FromBody] SyncMilkCollectionsRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "The sync request is invalid." });
        try { return Ok(await sync.SyncAsync(request, HttpContext.RequestAborted)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public IActionResult OfflineQueue() => View();

    [HttpGet]
    public async Task<IActionResult> Summary(DateOnly? date)
    {
        try
        {
            var settings = await collections.GetSettingsAsync(HttpContext.RequestAborted);
            var selectedDate = date ?? (settings is null ? DateOnly.FromDateTime(DateTime.UtcNow)
                : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)).DateTime));
            ViewBag.SelectedDate = selectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return View(await collections.GetDailySummaryAsync(selectedDate, HttpContext.RequestAborted));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.ExportReports)]
    public async Task<IActionResult> Export(string? search, DateOnly? from, DateOnly? to, Guid? farmerId,
        Guid? collectorId, Guid? routeId, ShiftType? shiftType, MilkType? milkType, MilkCollectionStatus? status,
        string? sortBy = "date", bool descending = true)
    {
        try
        {
            if (User.IsInRole(DairyRoles.Manager)
                && !await permissions.HasAsync(TenantMilkCollectionPermission.ReportsExport, HttpContext.RequestAborted))
                return Forbid();
            var file = await reportExports.ExportAsync("collections",
                new DashboardFilter(from, to, milkType, shiftType, routeId, collectorId, farmerId,
                    Search: search, CollectionStatus: status), "csv", HttpContext.RequestAborted);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (OperationalOperationException exception) { return BadRequest(exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> Details(Guid id)
    {
        try
        {
            var item = await collections.GetAsync(id, HttpContext.RequestAborted);
            if (item is null) return NotFound();
            ViewBag.CorrectionHistory = await corrections.HistoryAsync(id, HttpContext.RequestAborted);
            ViewBag.CanViewGps = await permissions.HasAsync(TenantMilkCollectionPermission.ViewGps, HttpContext.RequestAborted);
            ViewBag.CanCorrect = await permissions.HasAsync(TenantMilkCollectionPermission.CorrectCollections, HttpContext.RequestAborted);
            return View(item);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.CorrectMilkCollections)]
    public async Task<IActionResult> Correction(Guid id)
    {
        try
        {
            var item = await collections.GetAsync(id, HttpContext.RequestAborted);
            if (item is null) return NotFound();
            await LoadChoicesAsync();
            return View(new MilkCollectionCorrectionViewModel
            {
                FarmerId = item.FarmerId,
                FarmerLabel = $"{item.FarmerCode} · {item.FarmerName}",
                ExpectedRowVersion = item.RowVersion,
                CollectionDate = item.CollectionDate,
                ShiftType = item.ShiftType,
                MilkType = item.MilkType,
                QuantityLitres = item.QuantityLitres,
                FatPercentage = item.FatPercentage,
                SNFPercentage = item.SNFPercentage,
                CollectorId = item.CollectorId,
                RouteId = item.RouteId,
                CollectorLabel = item.CollectorName,
                RouteLabel = item.RouteName
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.CorrectMilkCollections)]
    public async Task<IActionResult> Correction(Guid id, MilkCollectionCorrectionViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadChoicesAsync();
            return View(model);
        }
        try
        {
            var result = await corrections.RequestAsync(id, new CreateMilkCollectionCorrectionRequest(
                model.Reason, model.ExpectedRowVersion, model.FarmerId!.Value, model.CollectionDate,
                model.ShiftType!.Value, model.MilkType!.Value, model.QuantityLitres,
                model.FatPercentage, model.SNFPercentage, model.CollectorId, model.RouteId), HttpContext.RequestAborted);
            TempData["Status"] = result.AppliedImmediately
                ? "Correction applied and retained in history."
                : "Correction request sent to the Owner for approval.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        await LoadChoicesAsync();
        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.CorrectMilkCollections)]
    public async Task<IActionResult> Adjustment(Guid id)
    {
        try
        {
            var item = await collections.GetAsync(id, HttpContext.RequestAborted);
            if (item is null) return NotFound();
            if (item.CollectionStatus != MilkCollectionStatus.Settled) return BadRequest("Only settled collections use the adjustment workflow.");
            await LoadChoicesAsync();
            return View(new MilkCollectionAdjustmentViewModel
            {
                CollectionId = id, FarmerId = item.FarmerId, FarmerLabel = $"{item.FarmerCode} · {item.FarmerName}",
                ExpectedRowVersion = item.RowVersion, CollectionDate = item.CollectionDate, ShiftType = item.ShiftType,
                MilkType = item.MilkType, QuantityLitres = item.QuantityLitres, FatPercentage = item.FatPercentage,
                SNFPercentage = item.SNFPercentage, CollectorId = item.CollectorId, RouteId = item.RouteId,
                CollectorLabel = item.CollectorName, RouteLabel = item.RouteName
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.CorrectMilkCollections)]
    public async Task<IActionResult> Adjustment(MilkCollectionAdjustmentViewModel model)
    {
        if (!ModelState.IsValid) { await LoadChoicesAsync(); return View(model); }
        try
        {
            var result = await adjustments.RequestAsync(model.CollectionId, new MilkCollectionAdjustmentRequest(
                model.Reason, model.ExpectedRowVersion, model.FarmerId!.Value, model.CollectionDate,
                model.ShiftType!.Value, model.MilkType!.Value, model.QuantityLitres, model.FatPercentage,
                model.SNFPercentage, model.CollectorId, model.RouteId), HttpContext.RequestAborted);
            TempData["Status"] = result.Adjustment.Status == MilkCollectionAdjustmentStatus.Approved
                ? "Adjustment recorded separately. The settled collection was not changed."
                : "Adjustment proposal sent to the Owner for approval.";
            return RedirectToAction(nameof(Details), new { id = model.CollectionId });
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        await LoadChoicesAsync();
        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.ReviewMilkCollectionCorrections)]
    public async Task<IActionResult> AdjustmentQueue(MilkCollectionAdjustmentStatus? status)
    {
        try { return View(await adjustments.SearchAsync(status, HttpContext.RequestAborted)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<IActionResult> ApproveAdjustment(Guid id, string? reviewNotes)
    {
        try
        {
            var result = await adjustments.ApproveAsync(id, new ReviewMilkCollectionCorrectionRequest(reviewNotes), HttpContext.RequestAborted);
            if (result is null) return NotFound();
            TempData["Status"] = "Separate adjustment approved. The settled collection was not changed.";
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(AdjustmentQueue));
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<IActionResult> RejectAdjustment(Guid id, string? reviewNotes)
    {
        try
        {
            if (!await adjustments.RejectAsync(id, new ReviewMilkCollectionCorrectionRequest(reviewNotes), HttpContext.RequestAborted)) return NotFound();
            TempData["Status"] = "Adjustment rejected; the settled collection was preserved.";
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(AdjustmentQueue));
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.ReviewMilkCollectionCorrections)]
    public async Task<IActionResult> CorrectionQueue(MilkCollectionCorrectionStatus? status, int page = 1)
    {
        try
        {
            ViewBag.Status = status;
            return View(await corrections.SearchAsync(status, page, 25, HttpContext.RequestAborted));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<IActionResult> ApproveCorrection(Guid id, string? reviewNotes)
    {
        try
        {
            var result = await corrections.ApproveAsync(id, new ReviewMilkCollectionCorrectionRequest(reviewNotes), HttpContext.RequestAborted);
            if (result is null) return NotFound();
            TempData["Status"] = "Correction approved and applied.";
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(CorrectionQueue));
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<IActionResult> RejectCorrection(Guid id, string? reviewNotes)
    {
        try
        {
            if (!await corrections.RejectAsync(id, new ReviewMilkCollectionCorrectionRequest(reviewNotes), HttpContext.RequestAborted)) return NotFound();
            TempData["Status"] = "Correction request rejected; the original collection was preserved.";
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(CorrectionQueue));
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.ManageMilkCollectionSettings)]
    public async Task<IActionResult> Settings()
    {
        try
        {
            var settings = await collections.GetSettingsAsync(HttpContext.RequestAborted);
            return View(settings is null ? new MilkCollectionSettingsViewModel() : new MilkCollectionSettingsViewModel
            {
                TimeZoneId = settings.TimeZoneId,
                AllowedPastEntryDays = settings.AllowedPastEntryDays,
                AllowedFutureEntryDays = settings.AllowedFutureEntryDays,
                MinimumFatPercentage = settings.MinimumFatPercentage,
                MaximumFatPercentage = settings.MaximumFatPercentage,
                ReviewMinimumFatPercentage = settings.ReviewMinimumFatPercentage,
                ReviewMaximumFatPercentage = settings.ReviewMaximumFatPercentage,
                MinimumSNFPercentage = settings.MinimumSNFPercentage,
                MaximumSNFPercentage = settings.MaximumSNFPercentage,
                ReviewMinimumSNFPercentage = settings.ReviewMinimumSNFPercentage,
                ReviewMaximumSNFPercentage = settings.ReviewMaximumSNFPercentage,
                ReviewAboveQuantityLitres = settings.ReviewAboveQuantityLitres,
                GpsPolicy = settings.GpsPolicy,
                MaximumGpsAccuracyMeters = settings.MaximumGpsAccuracyMeters,
                GpsRetentionDays = settings.GpsRetentionDays
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [Authorize(Policy = DairyPolicies.ManageMilkCollectionSettings)]
    public async Task<IActionResult> Settings(MilkCollectionSettingsViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await collections.SaveSettingsAsync(new MilkCollectionSettingsRequest(model.TimeZoneId,
                model.AllowedPastEntryDays!.Value, model.AllowedFutureEntryDays!.Value,
                model.MinimumFatPercentage!.Value, model.MaximumFatPercentage!.Value,
                model.ReviewMinimumFatPercentage!.Value, model.ReviewMaximumFatPercentage!.Value,
                model.MinimumSNFPercentage!.Value, model.MaximumSNFPercentage!.Value,
                model.ReviewMinimumSNFPercentage!.Value, model.ReviewMaximumSNFPercentage!.Value,
                model.ReviewAboveQuantityLitres, model.GpsPolicy, model.MaximumGpsAccuracyMeters,
                model.GpsRetentionDays), HttpContext.RequestAborted);
            TempData["Status"] = "Milk collection rules saved for this dairy.";
            return RedirectToAction(nameof(Settings));
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> AnimalChoices(Guid farmerId)
    {
        try
        {
            var availableFarmers = await collections.GetOfflineFarmersAsync(null, 1000, HttpContext.RequestAborted);
            if (!availableFarmers.Any(x => x.Id == farmerId)) return Forbid();
            var animals = await db.Animals.AsNoTracking().Where(x => x.FarmerId == farmerId && x.IsActive && x.Status == AnimalStatus.Active)
                .OrderBy(x => x.AnimalTagNumber).Select(x => new { x.Id, x.AnimalTagNumber, x.Species }).ToListAsync(HttpContext.RequestAborted);
            return Json(animals);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task LoadChoicesAsync()
    {
        if (User.IsInRole(DairyRoles.Collector))
        {
            ViewBag.CollectorChoices = Array.Empty<SelectListItem>();
            ViewBag.RouteChoices = Array.Empty<SelectListItem>();
            return;
        }
        var collectorRows = await collectors.SearchAsync(null, true, null, null, "name", false, 1, 100, HttpContext.RequestAborted);
        var routeRows = await routes.SearchAsync(null, true, "name", false, 1, 100, HttpContext.RequestAborted);
        ViewBag.CollectorChoices = collectorRows.Items.Select(x => new SelectListItem($"{x.CollectorCode} · {x.FullName}", x.Id.ToString()));
        ViewBag.RouteChoices = routeRows.Items.Select(x => new SelectListItem($"{x.RouteCode} · {x.RouteName}", x.Id.ToString()));
    }

    private async Task LoadAnimalChoicesAsync(Guid? farmerId)
    {
        if (!farmerId.HasValue) { ViewBag.AnimalChoices = Array.Empty<SelectListItem>(); return; }
        var animals = await db.Animals.AsNoTracking().Where(x => x.FarmerId == farmerId && x.IsActive && x.Status == AnimalStatus.Active)
            .OrderBy(x => x.AnimalTagNumber).Select(x => new { x.Id, x.AnimalTagNumber, x.Species }).ToListAsync(HttpContext.RequestAborted);
        ViewBag.AnimalChoices = animals.Select(x => new SelectListItem($"{x.Species} · {x.AnimalTagNumber}", x.Id.ToString()));
    }

    private async Task LoadHistoryChoicesAsync()
    {
        ViewBag.FarmerChoices = (await collections.GetOfflineFarmersAsync(null, 1000, HttpContext.RequestAborted))
            .Select(x => new SelectListItem($"{x.FarmerCode} · {x.FullName}", x.Id.ToString()));
        if (User.IsInRole(DairyRoles.Collector))
        {
            ViewBag.CollectorChoices = Array.Empty<SelectListItem>();
            ViewBag.RouteChoices = Array.Empty<SelectListItem>();
            return;
        }
        var collectorRows = await collectors.SearchAsync(null, true, null, null, "name", false, 1, 100, HttpContext.RequestAborted);
        var routeRows = await routes.SearchAsync(null, true, "name", false, 1, 100, HttpContext.RequestAborted);
        ViewBag.CollectorChoices = collectorRows.Items.Select(x => new SelectListItem($"{x.CollectorCode} · {x.FullName}", x.Id.ToString()));
        ViewBag.RouteChoices = routeRows.Items.Select(x => new SelectListItem($"{x.RouteCode} · {x.RouteName}", x.Id.ToString()));
    }

}
