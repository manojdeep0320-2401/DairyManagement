using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ViewDashboard)]
[Route("api/v1/dashboard")]
[DairyManagement.Core.Security.SaasFeature("CORE_OPERATIONS")]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummary>> Summary([FromQuery] DashboardFilter filter,
        CancellationToken cancellationToken)
    {
        try { return Ok(await dashboard.GetSummaryAsync(filter, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("collection-trend")]
    public async Task<ActionResult<IReadOnlyList<DashboardTrendPoint>>> CollectionTrend(
        [FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
    {
        try { return Ok(await dashboard.GetCollectionTrendAsync(filter, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("milk-type-summary")]
    public async Task<ActionResult<DashboardMilkTypeSummaryResponse>> MilkTypeSummary(
        [FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
    {
        try { return Ok(await dashboard.GetMilkTypeSummaryAsync(filter, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("quality-summary")]
    public async Task<ActionResult<DashboardQualitySummary>> QualitySummary(
        [FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
    {
        try { return Ok(await dashboard.GetQualitySummaryAsync(filter, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("payment-summary")]
    public async Task<ActionResult<DashboardPaymentSummary>> PaymentSummary(
        [FromQuery] DashboardFilter filter, CancellationToken cancellationToken)
    {
        try { return Ok(await dashboard.GetPaymentSummaryAsync(filter, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("collector-performance")]
    public async Task<ActionResult<DashboardPage<DashboardCollectorPerformance>>> CollectorPerformance(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try { return Ok(await dashboard.GetCollectorPerformanceAsync(filter, page, pageSize, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("route-performance")]
    public async Task<ActionResult<DashboardPage<DashboardRoutePerformance>>> RoutePerformance(
        [FromQuery] DashboardFilter filter, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try { return Ok(await dashboard.GetRoutePerformanceAsync(filter, page, pageSize, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
