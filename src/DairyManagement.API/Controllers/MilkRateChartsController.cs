using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageMilkRateCharts)]
[Route("api/v1/milk-rate-charts")]
[DairyManagement.Core.Security.SaasFeature("CORE_COLLECTION")]
public sealed class MilkRateChartsController(IRateChartService charts, IMilkRateChartWorkbookService workbooks,
    IPendingMilkPricingService pendingPricing) : ControllerBase
{
    [HttpGet("settings")]
    public async Task<ActionResult<TenantMilkPricingSettingsDetails>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await charts.GetSettingsAsync(cancellationToken));

    [HttpPut("settings")]
    public async Task<ActionResult<TenantMilkPricingSettingsDetails>> SaveSettings(TenantMilkPricingSettingsRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await charts.SaveSettingsAsync(request, cancellationToken)); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<ActionResult<MilkRateChartPage>> List([FromQuery] MilkType? milkType, [FromQuery] MilkRateChartStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) =>
        Ok(await charts.SearchAsync(milkType, status, page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MilkRateChartDetails>> Get(Guid id, CancellationToken cancellationToken)
    {
        var item = await charts.GetAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<MilkRateChartDetails>> Create(SaveMilkRateChartRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await charts.CreateDraftAsync(request, cancellationToken);
            return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
        }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<MilkRateChartDetails>> Update(Guid id, SaveMilkRateChartRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await charts.UpdateDraftAsync(id, request, cancellationToken)); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/duplicate")]
    public async Task<ActionResult<MilkRateChartDetails>> Duplicate(Guid id, [FromBody] DuplicateMilkRateChartRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await charts.DuplicateAsync(id, request.ChartCode, request.ChartName, cancellationToken)); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<MilkRateChartDetails>> Approve(Guid id, [FromBody] ChartConcurrencyRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await charts.ApproveAsync(id, request.RowVersion, cancellationToken)); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/activate")]
    public async Task<ActionResult<MilkRateChartDetails>> Activate(Guid id, [FromBody] ChartConcurrencyRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await charts.ActivateAsync(id, request.RowVersion, cancellationToken)); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/retire")]
    public async Task<ActionResult<MilkRateChartDetails>> Retire(Guid id, [FromBody] RetireMilkRateChartRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await charts.RetireAsync(id, request.EffectiveToUtc, request.RowVersion, cancellationToken)); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}/versions")]
    public async Task<ActionResult<IReadOnlyList<MilkRateChartSummary>>> Versions(Guid id, CancellationToken cancellationToken) =>
        Ok(await charts.VersionHistoryAsync(id, cancellationToken));

    [HttpGet("{id:guid}/compare/{otherId:guid}")]
    public async Task<ActionResult<MilkRateChartVersionComparison>> Compare(Guid id, Guid otherId,
        CancellationToken cancellationToken)
    {
        try { return Ok(await charts.CompareVersionsAsync(id, otherId, cancellationToken)); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("preview")]
    public async Task<ActionResult<MilkPricingResult>> Preview(MilkPricingPreviewRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await charts.PreviewAsync(request, cancellationToken)); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("pending/process")]
    public async Task<ActionResult<PendingMilkPricingBatchResult>> ProcessPending([FromQuery] int take = 1000,
        CancellationToken cancellationToken = default)
    {
        try { return Ok(await pendingPricing.ProcessAsync(take, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("collections/{collectionId:guid}/pricing-history")]
    public async Task<ActionResult<IReadOnlyList<MilkPricingHistoryDetails>>> PricingHistory(Guid collectionId,
        CancellationToken cancellationToken) => Ok(await charts.PricingHistoryAsync(collectionId, cancellationToken));

    [HttpGet("{id:guid}/export")]
    public async Task<IActionResult> Export(Guid id, CancellationToken cancellationToken)
    {
        var chart = await charts.GetAsync(id, cancellationToken);
        if (chart is null) return NotFound();
        return File(await workbooks.ExportAsync(id, cancellationToken),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{chart.ChartCode}.xlsx");
    }

    [HttpPost("import")]
    [RequestSizeLimit(10_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<MilkRateChartDetails>> Import([FromForm] IFormFile workbook, CancellationToken cancellationToken)
    {
        if (workbook is null || workbook.Length is 0 or > 10_000_000 || !Path.GetExtension(workbook.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Choose an .xlsx workbook smaller than 10 MB." });
        try
        {
            await using var stream = workbook.OpenReadStream();
            var request = await workbooks.ImportAsync(stream, cancellationToken);
            return Ok(await charts.CreateDraftAsync(request, cancellationToken));
        }
        catch (InvalidDataException ex) { return BadRequest(new { message = ex.Message }); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}

public sealed record DuplicateMilkRateChartRequest(string ChartCode, string ChartName);
public sealed record ChartConcurrencyRequest(string RowVersion);
public sealed record RetireMilkRateChartRequest(DateTimeOffset EffectiveToUtc, string RowVersion);
