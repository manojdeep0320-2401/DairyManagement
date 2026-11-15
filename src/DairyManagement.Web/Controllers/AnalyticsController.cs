using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewDashboard)]
[DairyManagement.Core.Security.SaasFeature("ADVANCED_REPORTS")]
public sealed class AnalyticsController(
    IDashboardService dashboard,
    ICollectorService collectors,
    IRouteService routes,
    ITenantContext tenantContext,
    IFarmerAdvanceService advances) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
    {
        try
        {
            var payload = await BuildPayload(filter, cancellationToken);
            try { ViewBag.AdvanceSummary = await advances.GetDashboardAsync(cancellationToken); }
            catch (UnauthorizedAccessException) { ViewBag.AdvanceSummary = null; }
            var normalized = filter with
            {
                From = filter.From ?? payload.Summary.SelectedPeriod.From,
                To = filter.To ?? payload.Summary.SelectedPeriod.To
            };
            IReadOnlyList<RouteListItem> routeOptions = [];
            IReadOnlyList<CollectorListItem> collectorOptions = [];
            if (!tenantContext.IsCollector)
            {
                routeOptions = (await routes.SearchAsync(null, true, "name", false, 1, 100, cancellationToken)).Items;
                collectorOptions = (await collectors.SearchAsync(null, true, null, null, "name", false, 1, 100, cancellationToken)).Items;
            }
            return View(new DashboardPageViewModel(normalized, payload.Summary, payload.Trend, payload.MilkTypes,
                payload.Quality, payload.CollectorPerformance, payload.RoutePerformance, payload.Payments,
                routeOptions, collectorOptions));
        }
        catch (OperationalOperationException exception) { return BadRequest(exception.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return new EmptyResult(); }
        catch (InvalidOperationException) when (cancellationToken.IsCancellationRequested) { return new EmptyResult(); }
    }

    [HttpGet]
    public async Task<IActionResult> Refresh([FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
    {
        try { return Json(await BuildPayload(filter, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return new EmptyResult(); }
        catch (InvalidOperationException) when (cancellationToken.IsCancellationRequested) { return new EmptyResult(); }
    }

    private async Task<DashboardRefreshPayload> BuildPayload(DashboardFilter filter, CancellationToken cancellationToken)
    {
        var summary = await dashboard.GetSummaryAsync(filter, cancellationToken);
        var effectiveFilter = filter with
        {
            From = filter.From ?? summary.SelectedPeriod.From,
            To = filter.To ?? summary.SelectedPeriod.To
        };
        var trend = await dashboard.GetCollectionTrendAsync(effectiveFilter, cancellationToken);
        var milkTypes = await dashboard.GetMilkTypeSummaryAsync(effectiveFilter, cancellationToken);
        var quality = await dashboard.GetQualitySummaryAsync(effectiveFilter, cancellationToken);
        var collectorPerformance = await dashboard.GetCollectorPerformanceAsync(effectiveFilter, 1, 8, cancellationToken);
        var routePerformance = await dashboard.GetRoutePerformanceAsync(effectiveFilter, 1, 8, cancellationToken);
        DashboardPaymentSummary? payments = null;
        if (summary.CanViewFinancials)
            payments = await dashboard.GetPaymentSummaryAsync(effectiveFilter, cancellationToken);
        return new DashboardRefreshPayload(summary, trend, milkTypes, quality, collectorPerformance,
            routePerformance, payments, DateTimeOffset.UtcNow);
    }
}
