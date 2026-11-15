using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewReports)]
[DairyManagement.Core.Security.SaasFeature("ADVANCED_REPORTS")]
public sealed class ReportsController(
    IAnalyticsReportService reports,
    IDashboardService dashboard,
    IReportExportService exports,
    ITenantMilkCollectionPermissionService permissions,
    ICollectorService collectors,
    IRouteService routes,
    IFarmerAdvanceService advances) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] DashboardFilter filter, int page = 1,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var summary = await dashboard.GetSummaryAsync(filter, cancellationToken);
            ViewBag.CanExport = User.IsInRole(DairyRoles.Owner)
                || User.IsInRole(DairyRoles.Manager)
                    && await permissions.HasAsync(TenantMilkCollectionPermission.ReportsExport, cancellationToken);
            var normalized = filter with
            {
                From = filter.From ?? summary.SelectedPeriod.From,
                To = filter.To ?? summary.SelectedPeriod.To
            };
            var collections = await reports.GetCollectionsAsync(normalized, page, 25, cancellationToken);
            var routeOptions = (await routes.SearchAsync(null, true, "name", false, 1, 100, cancellationToken)).Items;
            var collectorOptions = (await collectors.SearchAsync(null, true, null, null, "name", false, 1, 100,
                cancellationToken)).Items;
            return View(new ReportCenterPageViewModel(normalized, collections, routeOptions, collectorOptions,
                normalized.From!.Value, normalized.To!.Value));
        }
        catch (OperationalOperationException exception) { return BadRequest(exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Data(string kind, [FromQuery] DashboardFilter filter,
        int page = 1, int pageSize = 25, string? sortBy = null, bool descending = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            object result = kind?.Trim().ToLowerInvariant() switch
            {
                "collections" or "daily" => await reports.GetCollectionsAsync(filter, page, pageSize, cancellationToken),
                "farmers" => await reports.GetFarmersAsync(filter, page, pageSize, sortBy ?? "quantity", descending, cancellationToken),
                "collectors" => await dashboard.GetCollectorPerformanceAsync(filter, page, pageSize, cancellationToken),
                "routes" => await dashboard.GetRoutePerformanceAsync(filter, page, pageSize, cancellationToken),
                "villages" => await reports.GetVillagesAsync(filter, page, pageSize, cancellationToken),
                "quality" => await dashboard.GetQualitySummaryAsync(filter, cancellationToken),
                "quality-farmers" => (await dashboard.GetQualitySummaryAsync(filter, cancellationToken)).ByFarmer ?? [],
                "quality-collectors" => await dashboard.GetQualityTrendAsync(filter, cancellationToken),
                "payments" => await dashboard.GetPaymentSummaryAsync(filter, cancellationToken),
                "outstanding" => await reports.GetOutstandingAsync(filter, page, pageSize, sortBy ?? "payable", descending, cancellationToken),
                "settlements" => await reports.GetSettlementCyclesAsync(filter, page, pageSize, cancellationToken),
                "advance-outstanding" => await advances.GetOutstandingReportAsync(page, pageSize, cancellationToken),
                "advance-recovery" => await advances.GetRecoveryReportAsync(filter.From, filter.To, page, pageSize, cancellationToken),
                "pending-pricing" => await reports.GetPendingPricingAsync(filter, page, pageSize, cancellationToken),
                "sync-exceptions" => await reports.GetSyncExceptionsAsync(filter, page, pageSize, cancellationToken),
                _ => throw new OperationalOperationException("Choose one of the available report types.")
            };
            return Json(result);
        }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    [Authorize(Policy = DairyPolicies.ExportReports)]
    public async Task<IActionResult> Export([FromQuery] DashboardFilter filter, string report = "collections", string format = "csv",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var file = await exports.ExportAsync(report, filter, format, cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Index), filter); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
