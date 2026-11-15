using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ViewMilkCollections)]
[Route("api/v1/milk-collections")]
[DairyManagement.Core.Security.SaasFeature("CORE_COLLECTION")]
public sealed class MilkCollectionsController(IMilkCollectionService collections,
    IMilkCollectionCorrectionService corrections,
    IMilkCollectionSyncService sync,
    IMilkCollectionAdjustmentService adjustments) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public async Task<ActionResult<MilkCollectionDetails>> Create(CreateMilkCollectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await collections.CreateAsync(request, cancellationToken);
            if (result.AlreadyProcessed) return Ok(result.Collection);
            return CreatedAtAction(nameof(Get), new { id = result.Collection.Id }, result.Collection);
        }
        catch (OperationalOperationException exception)
        {
            return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<ActionResult<MilkCollectionPage>> List([FromQuery] string? search, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] Guid? farmerId, [FromQuery] Guid? collectorId,
        [FromQuery] Guid? routeId, [FromQuery] ShiftType? shiftType, [FromQuery] MilkType? milkType,
        [FromQuery] MilkCollectionStatus? status, [FromQuery] string? sortBy, [FromQuery] bool descending = true,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await collections.SearchAsync(search, from, to, farmerId, collectorId, routeId, shiftType,
                milkType, status, sortBy, descending, page, pageSize, cancellationToken));
        }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MilkCollectionDetails>> Get(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var item = await collections.GetAsync(id, cancellationToken);
            return item is null ? NotFound() : Ok(item);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("farmers")]
    public async Task<ActionResult<IReadOnlyList<MilkCollectionFarmerOption>>> Farmers([FromQuery] string? search,
        [FromQuery] int take = 15, [FromQuery] DateOnly? collectionDate = null, CancellationToken cancellationToken = default)
    {
        try { return Ok(await collections.SearchFarmersAsync(search, take, cancellationToken, collectionDate)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("farmers/offline-cache")]
    public async Task<ActionResult<IReadOnlyList<MilkCollectionFarmerOption>>> OfflineFarmers(
        [FromQuery] DateOnly? collectionDate, [FromQuery] int take = 5000, CancellationToken cancellationToken = default)
    {
        try { return Ok(await collections.GetOfflineFarmersAsync(collectionDate, take, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("sync")]
    [Authorize(Policy = DairyPolicies.CreateMilkCollections)]
    public async Task<ActionResult<MilkCollectionSyncResponse>> Sync(SyncMilkCollectionsRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await sync.SyncAsync(request, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("sync-status")]
    public async Task<ActionResult<MilkCollectionSyncStatusResponse>> SyncStatus(
        [FromQuery] Guid[]? clientEntryIds, CancellationToken cancellationToken)
    {
        try { return Ok(await sync.GetStatusAsync(clientEntryIds ?? [], cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<MilkCollectionDailySummary>> Summary([FromQuery] DateOnly? date,
        CancellationToken cancellationToken)
    {
        try
        {
            var settings = await collections.GetSettingsAsync(cancellationToken);
            var selectedDate = date ?? (settings is null ? DateOnly.FromDateTime(DateTime.UtcNow)
                : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)).DateTime));
            return Ok(await collections.GetDailySummaryAsync(selectedDate, cancellationToken));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("settings")]
    [Authorize(Policy = DairyPolicies.ManageMilkCollectionSettings)]
    public async Task<ActionResult<MilkCollectionSettingsDetails>> Settings(CancellationToken cancellationToken)
    {
        try
        {
            var settings = await collections.GetSettingsAsync(cancellationToken);
            return settings is null ? NoContent() : Ok(settings);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("settings")]
    [Authorize(Policy = DairyPolicies.ManageMilkCollectionSettings)]
    public async Task<ActionResult<MilkCollectionSettingsDetails>> SaveSettings(MilkCollectionSettingsRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await collections.SaveSettingsAsync(request, cancellationToken)); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/corrections")]
    [Authorize(Policy = DairyPolicies.CorrectMilkCollections)]
    public async Task<ActionResult<MilkCollectionCorrectionResult>> RequestCorrection(Guid id,
        CreateMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await corrections.RequestAsync(id, request, cancellationToken);
            if (result.AppliedImmediately) return Ok(result);
            return AcceptedAtAction(nameof(GetCorrection), new { correctionId = result.Correction.Id }, result);
        }
        catch (OperationalOperationException exception)
        { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<MilkCollectionCorrectionDetails>>> History(Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var collection = await collections.GetAsync(id, cancellationToken);
            if (collection is null) return NotFound();
            return Ok(await corrections.HistoryAsync(id, cancellationToken));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("corrections")]
    [Authorize(Policy = DairyPolicies.ReviewMilkCollectionCorrections)]
    public async Task<ActionResult<MilkCollectionCorrectionPage>> CorrectionQueue(
        [FromQuery] MilkCollectionCorrectionStatus? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    {
        try { return Ok(await corrections.SearchAsync(status, page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("corrections/{correctionId:guid}")]
    [Authorize(Policy = DairyPolicies.ReviewMilkCollectionCorrections)]
    public async Task<ActionResult<MilkCollectionCorrectionDetails>> GetCorrection(Guid correctionId,
        CancellationToken cancellationToken)
    {
        try
        {
            var item = await corrections.GetAsync(correctionId, cancellationToken);
            return item is null ? NotFound() : Ok(item);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("corrections/{correctionId:guid}/approve")]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<ActionResult<MilkCollectionCorrectionResult>> ApproveCorrection(Guid correctionId,
        ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await corrections.ApproveAsync(correctionId, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (OperationalOperationException exception)
        { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("corrections/{correctionId:guid}/reject")]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<IActionResult> RejectCorrection(Guid correctionId, ReviewMilkCollectionCorrectionRequest request,
        CancellationToken cancellationToken)
    {
        try { return await corrections.RejectAsync(correctionId, request, cancellationToken) ? NoContent() : NotFound(); }
        catch (OperationalOperationException exception)
        { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/adjustments")]
    [Authorize(Policy = DairyPolicies.CorrectMilkCollections)]
    public async Task<ActionResult<MilkCollectionAdjustmentResult>> RequestAdjustment(Guid id,
        MilkCollectionAdjustmentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await adjustments.RequestAsync(id, request, cancellationToken);
            return result.Adjustment.Status == MilkCollectionAdjustmentStatus.Approved ? Ok(result) : Accepted(result);
        }
        catch (OperationalOperationException exception)
        { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("adjustments")]
    [Authorize(Policy = DairyPolicies.ReviewMilkCollectionCorrections)]
    public async Task<ActionResult<IReadOnlyList<MilkCollectionAdjustmentDetails>>> Adjustments(
        [FromQuery] MilkCollectionAdjustmentStatus? status, CancellationToken cancellationToken)
    {
        try { return Ok(await adjustments.SearchAsync(status, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("adjustments/{adjustmentId:guid}/approve")]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<ActionResult<MilkCollectionAdjustmentResult>> ApproveAdjustment(Guid adjustmentId,
        ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await adjustments.ApproveAsync(adjustmentId, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (OperationalOperationException exception)
        { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("adjustments/{adjustmentId:guid}/reject")]
    [Authorize(Policy = DairyPolicies.ApproveMilkCollectionCorrections)]
    public async Task<IActionResult> RejectAdjustment(Guid adjustmentId,
        ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        try { return await adjustments.RejectAsync(adjustmentId, request, cancellationToken) ? NoContent() : NotFound(); }
        catch (OperationalOperationException exception)
        { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
