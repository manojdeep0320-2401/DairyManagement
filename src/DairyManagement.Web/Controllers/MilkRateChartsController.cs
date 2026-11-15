using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageMilkRateCharts)]
[AutoValidateAntiforgeryToken]
[DairyManagement.Core.Security.SaasFeature("CORE_COLLECTION")]
public sealed class MilkRateChartsController(
    IRateChartService charts,
    IMilkRateChartWorkbookService workbooks,
    IPendingMilkPricingService pendingPricing,
    IMilkCollectionService collections,
    ITenantMilkCollectionPermissionService permissions) : Controller
{
    public async Task<IActionResult> Index(MilkType? milkType, MilkRateChartStatus? status, int page = 1)
    {
        ViewBag.MilkType = milkType;
        ViewBag.Status = status;
        ViewBag.Settings = await charts.GetSettingsAsync(HttpContext.RequestAborted);
        return View(await charts.SearchAsync(milkType, status, page, 25, HttpContext.RequestAborted));
    }

    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        var settings = await charts.GetSettingsAsync(HttpContext.RequestAborted);
        return View(settings is null ? new MilkPricingSettingsViewModel() : new MilkPricingSettingsViewModel
        {
            CowPricingMethod = settings.CowPricingMethod,
            BuffaloPricingMethod = settings.BuffaloPricingMethod,
            ExpectedRowVersion = settings.RowVersion
        });
    }

    [HttpPost]
    public async Task<IActionResult> Settings(MilkPricingSettingsViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await charts.SaveSettingsAsync(new TenantMilkPricingSettingsRequest(model.CowPricingMethod,
                model.BuffaloPricingMethod, 2, 2, MidpointRounding.AwayFromZero, model.ExpectedRowVersion), HttpContext.RequestAborted);
            TempData["Status"] = "Pricing settings saved. Add a chart for each configured milk type.";
            return RedirectToAction(nameof(Index));
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); return View(model); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var zone = await GetTenantTimeZoneAsync();
        return View("Edit", new MilkRateChartEditViewModel
        {
            TimeZoneName = zone.Id,
            EffectiveFromLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime.AddMinutes(1),
            Details = [new MilkRateChartDetailEditViewModel { RatePerLitre = 0.01m }]
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(MilkRateChartEditViewModel model)
    {
        if (!ModelState.IsValid) { model.TimeZoneName = (await GetTenantTimeZoneAsync()).Id; return View("Edit", model); }
        try
        {
            var result = await charts.CreateDraftAsync(model.ToRequest(await GetTenantTimeZoneAsync()), HttpContext.RequestAborted);
            TempData["Status"] = "Draft rate chart created. Review it and approve before activation.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (ArgumentException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        model.TimeZoneName = (await GetTenantTimeZoneAsync()).Id;
        return View("Edit", model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var chart = await charts.GetAsync(id, HttpContext.RequestAborted);
        if (chart is null) return NotFound();
        if (chart.Status != MilkRateChartStatus.Draft) return RedirectToAction(nameof(Details), new { id });
        var zone = await GetTenantTimeZoneAsync();
        return View(new MilkRateChartEditViewModel
        {
            Id = chart.Id, ChartCode = chart.ChartCode, ChartName = chart.ChartName, MilkType = chart.MilkType,
            PricingMethod = chart.PricingMethod,
            EffectiveFromLocal = TimeZoneInfo.ConvertTime(chart.EffectiveFromUtc, zone).DateTime,
            EffectiveToLocal = chart.EffectiveToUtc.HasValue ? TimeZoneInfo.ConvertTime(chart.EffectiveToUtc.Value, zone).DateTime : null,
            ExpectedRowVersion = chart.RowVersion, Status = chart.Status, TimeZoneName = zone.Id,
            Details = chart.Details.OrderBy(x => x.SortOrder).Select(x => new MilkRateChartDetailEditViewModel
            {
                FatValue = x.FatValue, FatFrom = x.FatFrom, FatTo = x.FatTo, FatUpperInclusive = x.FatUpperInclusive,
                SNFFrom = x.SNFFrom, SNFTo = x.SNFTo, SNFUpperInclusive = x.SNFUpperInclusive, RatePerLitre = x.RatePerLitre
            }).ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, MilkRateChartEditViewModel model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid) { model.TimeZoneName = (await GetTenantTimeZoneAsync()).Id; return View(model); }
        try
        {
            var result = await charts.UpdateDraftAsync(id, model.ToRequest(await GetTenantTimeZoneAsync()), HttpContext.RequestAborted);
            TempData["Status"] = "Draft rate chart saved.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (ArgumentException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        model.TimeZoneName = (await GetTenantTimeZoneAsync()).Id;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        var chart = await charts.GetAsync(id, HttpContext.RequestAborted);
        if (chart is null) return NotFound();
        ViewBag.Versions = await charts.VersionHistoryAsync(id, HttpContext.RequestAborted);
        var zone = await GetTenantTimeZoneAsync();
        ViewBag.TimeZoneName = zone.Id;
        ViewBag.RetireAtLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).AddHours(1).ToString("yyyy-MM-ddTHH:mm");
        ViewBag.CanApprove = User.IsInRole(DairyRoles.Owner)
            || User.IsInRole(DairyRoles.Manager) && await UserHasApprovalPermissionAsync();
        return View(chart);
    }

    [HttpGet]
    public async Task<IActionResult> Compare(Guid id, Guid otherId)
    {
        try
        {
            return View(await charts.CompareVersionsAsync(id, otherId, HttpContext.RequestAborted));
        }
        catch (OperationalOperationException) { return NotFound(); }
    }

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, string rowVersion)
    {
        try
        {
            await charts.ApproveAsync(id, rowVersion, HttpContext.RequestAborted);
            TempData["Status"] = "Rate chart approved. Activate it when it is ready to take effect.";
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Activate(Guid id, string rowVersion)
    {
        try
        {
            await charts.ActivateAsync(id, rowVersion, HttpContext.RequestAborted);
            TempData["Status"] = "Rate chart activated. It applies only during its configured effective period.";
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Retire(Guid id, DateTime effectiveToLocal, string rowVersion)
    {
        try
        {
            var zone = await GetTenantTimeZoneAsync();
            var local = DateTime.SpecifyKind(effectiveToLocal, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local)) throw new ArgumentException("Retirement time is invalid for the dairy time zone.");
            await charts.RetireAsync(id, new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime(), rowVersion, HttpContext.RequestAborted);
            TempData["Status"] = "Chart retired. Its rates remain available for its historical effective period.";
        }
        catch (ArgumentException exception) { TempData["Error"] = exception.Message; }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Duplicate(Guid id)
    {
        var source = await charts.GetAsync(id, HttpContext.RequestAborted);
        if (source is null) return NotFound();
        var versions = await charts.VersionHistoryAsync(id, HttpContext.RequestAborted);
        var suffix = $"-V{versions.Max(x => x.VersionNumber) + 1}";
        var code = source.ChartCode.Length + suffix.Length <= 40 ? source.ChartCode + suffix : source.ChartCode[..(40 - suffix.Length)] + suffix;
        return View(new MilkRateChartDuplicateViewModel { SourceChartId = id, NewChartCode = code, NewChartName = source.ChartName + " (copy)" });
    }

    [HttpPost]
    public async Task<IActionResult> Duplicate(MilkRateChartDuplicateViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var result = await charts.DuplicateAsync(model.SourceChartId, model.NewChartCode, model.NewChartName, HttpContext.RequestAborted);
            TempData["Status"] = "A new editable draft was copied from the selected chart.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpGet]
    public IActionResult Import() => View();

    [HttpPost]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> Import(IFormFile workbook)
    {
        if (workbook is null || workbook.Length is 0 or > 10_000_000 || !Path.GetExtension(workbook.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(string.Empty, "Choose an .xlsx workbook smaller than 10 MB.");
            return View();
        }
        try
        {
            await using var stream = workbook.OpenReadStream();
            var request = await workbooks.ImportAsync(stream, HttpContext.RequestAborted);
            var result = await charts.CreateDraftAsync(request, HttpContext.RequestAborted);
            TempData["Status"] = "Workbook imported as a draft. Review its rates before approval.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (InvalidDataException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Export(Guid id)
    {
        var chart = await charts.GetAsync(id, HttpContext.RequestAborted);
        if (chart is null) return NotFound();
        var bytes = await workbooks.ExportAsync(id, HttpContext.RequestAborted);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{chart.ChartCode}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Preview()
    {
        var zone = await GetTenantTimeZoneAsync();
        return View(new MilkPricingPreviewViewModel { TimeZoneName = zone.Id, PricingAtLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime });
    }

    [HttpPost]
    public async Task<IActionResult> Preview(MilkPricingPreviewViewModel model)
    {
        if (!ModelState.IsValid) { model.TimeZoneName = (await GetTenantTimeZoneAsync()).Id; return View(model); }
        try
        {
            model.TimeZoneName = (await GetTenantTimeZoneAsync()).Id;
            model.Result = await charts.PreviewAsync(model.ToRequest(await GetTenantTimeZoneAsync()), HttpContext.RequestAborted);
        }
        catch (ArgumentException exception) { ModelState.AddModelError(string.Empty, exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> ProcessPending(int take = 1000)
    {
        try
        {
            var result = await pendingPricing.ProcessAsync(take, HttpContext.RequestAborted);
            TempData["Status"] = $"Pricing batch: {result.PricedRecords} priced; {result.StillPendingRecords} still pending; {result.SkippedConcurrentRecords} changed by another request; {result.Errors.Count} errors.";
            if (result.Errors.Count > 0) TempData["Error"] = string.Join(" | ", result.Errors.Take(3));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Index), new { status = MilkRateChartStatus.Active });
    }

    [HttpGet]
    public async Task<IActionResult> PricingHistory(Guid collectionId)
    {
        var result = await charts.PricingHistoryAsync(collectionId, HttpContext.RequestAborted);
        ViewBag.CollectionId = collectionId;
        return View(result);
    }

    private async Task<TimeZoneInfo> GetTenantTimeZoneAsync()
    {
        var settings = await collections.GetSettingsAsync(HttpContext.RequestAborted);
        var zoneName = settings?.TimeZoneId ?? "Asia/Kolkata";
        try { return TimeZoneInfo.FindSystemTimeZoneById(zoneName); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }

    private async Task<bool> UserHasApprovalPermissionAsync()
    {
        // Details are tenant scoped; authorization is rechecked by the service on every write.
        return await permissions.HasAsync(TenantMilkCollectionPermission.RateChartApprove, HttpContext.RequestAborted);
    }
}
