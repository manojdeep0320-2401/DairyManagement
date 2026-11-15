using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ViewMilkCollections)]
[Route("api/v1/quality")]
[DairyManagement.Core.Security.SaasFeature("MILK_QUALITY")]
public sealed class MilkQualityController(IMilkQualityService quality, IDashboardService dashboard) : ControllerBase
{
    [HttpGet("samples")]
    public async Task<IActionResult> Samples([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] Guid? farmerId, [FromQuery] bool? unresolvedOnly, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await Run(() => quality.SearchAsync(from, to, farmerId, unresolvedOnly, page, pageSize, ct));

    [HttpPost("samples")]
    public async Task<IActionResult> CreateSample([FromBody] CreateMilkQualitySampleRequest request, CancellationToken ct) =>
        await Run(() => quality.CreateSampleAsync(request, ct), StatusCodes.Status201Created);

    [HttpGet("samples/{id:guid}")]
    public async Task<IActionResult> Sample(Guid id, CancellationToken ct) => await RunNullable(async () =>
    {
        var collectionId = await quality.GetCollectionIdForSampleAsync(id, ct);
        var collection = collectionId.HasValue ? await quality.GetCollectionAsync(collectionId.Value, ct) : null;
        return collection?.Samples.SingleOrDefault(x => x.Id == id);
    });

    [HttpPost("samples/{id:guid}/tests")]
    public async Task<IActionResult> RecordTest(Guid id, [FromBody] RecordMilkQualityTestRequest request, CancellationToken ct) =>
        await Run(() => quality.RecordTestAsync(id, request, ct), StatusCodes.Status201Created);

    [HttpGet("samples/{id:guid}/tests")]
    public async Task<IActionResult> Tests(Guid id, CancellationToken ct) => await RunNullable(async () =>
    {
        var collectionId = await quality.GetCollectionIdForSampleAsync(id, ct);
        if (!collectionId.HasValue) return null;
        var collection = await quality.GetCollectionAsync(collectionId.Value, ct);
        return collection?.Samples.SingleOrDefault(x => x.Id == id)?.Attempts;
    });

    [HttpPost("samples/{sampleId:guid}/tests/{testAttemptId:guid}/adulteration-tests")]
    public async Task<IActionResult> RecordAdulterationTest(Guid sampleId, Guid testAttemptId,
        [FromBody] RecordMilkAdulterationTestRequest request, CancellationToken ct) =>
        await Run(() => quality.RecordAdulterationTestAsync(sampleId, testAttemptId, request, ct), StatusCodes.Status201Created);

    [HttpPost("samples/{id:guid}/retest")]
    public async Task<IActionResult> RequestRetest(Guid id, [FromBody] RequestMilkRetestRequest request, CancellationToken ct) =>
        await Run(() => quality.RequestRetestAsync(id, request, ct), StatusCodes.Status201Created);

    [HttpPost("retests/{id:guid}/review")]
    public async Task<IActionResult> ReviewRetest(Guid id, [FromBody] ReviewMilkRetestRequest request, CancellationToken ct) =>
        await Run(() => quality.ReviewRetestAsync(id, request, ct));

    [HttpPost("samples/{id:guid}/decision")]
    public async Task<IActionResult> Decision(Guid id, [FromBody] RecordMilkQualityDecisionRequest request, CancellationToken ct)
    {
        try
        {
            var collectionId = await quality.GetCollectionIdForSampleAsync(id, ct);
            if (!collectionId.HasValue) return NotFound();
            return Created(string.Empty, await quality.RecordDecisionAsync(collectionId.Value, request, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "The record changed. Refresh before retrying." }); }
    }

    [HttpPost("collections/{id:guid}/price")]
    public async Task<IActionResult> PriceAcceptedDecision(Guid id, CancellationToken ct) =>
        await Run(() => quality.PriceAcceptedDecisionAsync(id, ct));

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        await Run(() => quality.SearchAlertsAsync(from, to, 1, 100, ct));

    [HttpGet("reports/rejections")]
    public async Task<IActionResult> Rejections([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await Run(async () =>
        {
            var rows = await quality.SearchAsync(from, to, null, false, page, pageSize, ct);
            return rows.Where(x => x.CurrentDecision is { RejectedQuantityLitres: > 0 })
                .Select(x => new
                {
                    x.CollectionId, x.FarmerCode, x.FarmerName, x.CollectionDate, x.MilkType,
                    x.OriginalQuantityLitres, AcceptedQuantityLitres = x.CurrentDecision!.AcceptedQuantityLitres,
                    x.CurrentDecision.RejectedQuantityLitres, x.CurrentDecision.HeldQuantityLitres,
                    x.CurrentDecision.Reason, x.CurrentDecision.DecidedAtUtc
                }).ToArray();
        });

    [HttpGet("reports/trends")]
    public async Task<IActionResult> Trends([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] MilkType? milkType, CancellationToken ct) =>
        await Run(() => dashboard.GetQualityTrendAsync(new DashboardFilter(From: from, To: to, MilkType: milkType), ct));

    [HttpGet("~/api/v1/farmers/{farmerId:guid}/quality-history")]
    public async Task<IActionResult> FarmerHistory(Guid farmerId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await Run(() => quality.SearchAsync(from, to, farmerId, false, page, pageSize, ct));

    private async Task<IActionResult> Run<T>(Func<Task<T>> operation, int successCode = StatusCodes.Status200OK)
    {
        try { return StatusCode(successCode, await operation()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "The record changed. Refresh before retrying." }); }
    }

    private async Task<IActionResult> RunNullable<T>(Func<Task<T?>> operation) where T : class
    {
        try { var result = await operation(); return result is null ? NotFound() : Ok(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }
}
