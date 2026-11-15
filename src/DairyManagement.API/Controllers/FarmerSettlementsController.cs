using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageFarmerSettlements)]
[Route("api/v1")]
[DairyManagement.Core.Security.SaasFeature("FARMER_LEDGER")]
public sealed class FarmerSettlementsController(IFarmerSettlementService settlements) : ControllerBase
{
    [HttpGet("farmers/{farmerId:guid}/settlements")]
    public async Task<ActionResult<IReadOnlyList<FarmerSettlementListItem>>> List(Guid farmerId, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.GetForFarmerAsync(farmerId, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("farmers/{farmerId:guid}/settlements/drafts")]
    public async Task<ActionResult<FarmerSettlementDetails>> CreateDraft(Guid farmerId, [FromBody] CreateSettlementDraftRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await settlements.CreateOrRefreshDraftAsync(farmerId, request.CycleAnchorDate, cancellationToken);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpGet("settlements/{settlementId:guid}")]
    public async Task<ActionResult<FarmerSettlementDetails>> Get(Guid settlementId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await settlements.GetAsync(settlementId, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("settlements/{settlementId:guid}/finalize")]
    public async Task<ActionResult<FarmerSettlementDetails>> Finalize(Guid settlementId, [FromBody] FinalizeSettlementRequest request,
        CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.FinalizeAsync(settlementId, request.ExpectedRowVersion, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("settlements/{settlementId:guid}/payments")]
    public async Task<ActionResult<FarmerPaymentDetails>> RecordPayment(Guid settlementId,
        [FromBody] RecordFarmerPaymentRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.RecordPaymentAsync(settlementId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpPost("payments/{paymentId:guid}/reversals")]
    public async Task<ActionResult<FarmerPaymentAdjustmentDetails>> RequestReversal(Guid paymentId,
        [FromBody] RequestFarmerPaymentReversalRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.RequestReversalAsync(paymentId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpPost("collections/{collectionId:guid}/settlement-addenda")]
    public async Task<ActionResult<FarmerSettlementAddendumDetails>> RequestLateAddendum(Guid collectionId,
        [FromBody] RequestFarmerSettlementAddendumRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.RequestLateCollectionAddendumAsync(collectionId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpGet("settlement-addenda/pending")]
    public async Task<ActionResult<IReadOnlyList<FarmerSettlementAddendumDetails>>> PendingAddenda(CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.GetPendingSettlementAddendaAsync(cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("settlement-addenda/{addendumId:guid}/review")]
    public async Task<ActionResult<FarmerSettlementAddendumDetails>> ReviewAddendum(Guid addendumId,
        [FromBody] ReviewFarmerSettlementAddendumRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.ReviewSettlementAddendumAsync(addendumId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpGet("payments/reversals/pending")]
    public async Task<ActionResult<IReadOnlyList<FarmerPaymentAdjustmentDetails>>> PendingReversals(CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.GetPendingReversalsAsync(cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("payments/reversals/{adjustmentId:guid}/review")]
    public async Task<ActionResult<FarmerPaymentAdjustmentDetails>> ReviewReversal(Guid adjustmentId,
        [FromBody] ReviewFarmerPaymentReversalRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.ReviewReversalAsync(adjustmentId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("settlements/{settlementId:guid}/reversals")]
    public async Task<ActionResult<FarmerSettlementReversalDetails>> RequestSettlementReversal(Guid settlementId,
        [FromBody] RequestFarmerSettlementReversalRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.RequestSettlementReversalAsync(settlementId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpGet("settlements/reversals/pending")]
    public async Task<ActionResult<IReadOnlyList<FarmerSettlementReversalDetails>>> PendingSettlementReversals(CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.GetPendingSettlementReversalsAsync(cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("settlements/reversals/{reversalId:guid}/review")]
    public async Task<ActionResult<FarmerSettlementReversalDetails>> ReviewSettlementReversal(Guid reversalId,
        [FromBody] ReviewFarmerSettlementReversalRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await settlements.ReviewSettlementReversalAsync(reversalId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }
}

public sealed record CreateSettlementDraftRequest([Required] DateOnly CycleAnchorDate);
public sealed record FinalizeSettlementRequest([Required] string ExpectedRowVersion);
