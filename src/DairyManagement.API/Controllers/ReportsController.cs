using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ViewReports)]
[Route("api/v1/reports")]
[DairyManagement.Core.Security.SaasFeature("ADVANCED_REPORTS")]
public sealed class ReportsController(
    IAnalyticsReportService reports,
    IDashboardService dashboard,
    IReportExportService exports) : ControllerBase
{
    [HttpGet("milk-collections")]
    public async Task<ActionResult<DashboardPage<MilkCollectionReportRow>>> Collections(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetCollectionsAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("farmers")]
    public async Task<ActionResult<DashboardPage<FarmerAnalyticsReportRow>>> Farmers(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        [FromQuery] string? sortBy = "quantity", [FromQuery] bool descending = true,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetFarmersAsync(filter, page, pageSize, sortBy, descending, cancellationToken));

    [HttpGet("collectors")]
    public async Task<ActionResult<DashboardPage<DashboardCollectorPerformance>>> Collectors(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => dashboard.GetCollectorPerformanceAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("routes")]
    public async Task<ActionResult<DashboardPage<DashboardRoutePerformance>>> Routes(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => dashboard.GetRoutePerformanceAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("villages")]
    public async Task<ActionResult<DashboardPage<VillageAnalyticsReportRow>>> Villages(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetVillagesAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("quality")]
    public async Task<ActionResult<DashboardQualitySummary>> Quality(
        [FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
        => await Run(() => dashboard.GetQualitySummaryAsync(filter, cancellationToken));

    [HttpGet("payments")]
    public async Task<ActionResult<DashboardPaymentSummary>> Payments(
        [FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
        => await Run(() => dashboard.GetPaymentSummaryAsync(filter, cancellationToken));

    [HttpGet("outstanding")]
    public async Task<ActionResult<DashboardPage<FarmerOutstandingReportRow>>> Outstanding(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        [FromQuery] string? sortBy = "payable", [FromQuery] bool descending = true,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetOutstandingAsync(filter, page, pageSize, sortBy, descending, cancellationToken));

    [HttpGet("settlement-cycles")]
    public async Task<ActionResult<DashboardPage<SettlementCycleReportRow>>> SettlementCycles(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetSettlementCyclesAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("pending-pricing")]
    public async Task<ActionResult<DashboardPage<MilkCollectionReportRow>>> PendingPricing(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetPendingPricingAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("offline-sync")]
    public async Task<ActionResult<DashboardPage<MilkCollectionReportRow>>> OfflineSync(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => await Run(() => reports.GetSyncExceptionsAsync(filter, page, pageSize, cancellationToken));

    [HttpGet("export")]
    [Authorize(Policy = DairyPolicies.ExportReports)]
    public async Task<IActionResult> ExportCollections([FromQuery] DashboardFilter filter,
        [FromQuery] string report = "collections", [FromQuery] string format = "csv",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var file = await exports.ExportAsync(report, filter, format, cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task<ActionResult<T>> Run<T>(Func<Task<T>> query)
    {
        try { return Ok(await query()); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
