using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageFarmerAdvances)]
[Route("api/v1")]
[DairyManagement.Core.Security.SaasFeature("FARMER_LEDGER")]
public sealed class FarmerAdvancesController(IFarmerAdvanceService advances) : ControllerBase
{
    [HttpGet("advances")]
    public async Task<ActionResult<FarmerAdvancePage>> Search([FromQuery] string? search,
        [FromQuery] FarmerAdvanceStatus? status, [FromQuery] Guid? farmerId, int page = 1, int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try { return Ok(await advances.SearchAsync(search, status, farmerId, page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("advances/dashboard")]
    public async Task<ActionResult<FarmerAdvanceDashboardSummary>> Dashboard(CancellationToken cancellationToken)
    {
        try { return Ok(await advances.GetDashboardAsync(cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("advances/{advanceId:guid}")]
    public async Task<ActionResult<FarmerAdvanceDetails>> Get(Guid advanceId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await advances.GetAsync(advanceId, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("advances/{advanceId:guid}/recoveries")]
    public async Task<ActionResult<IReadOnlyList<FarmerAdvanceRecoveryDetails>>> Recoveries(Guid advanceId,
        CancellationToken cancellationToken)
    {
        try { return Ok(await advances.GetRecoveriesAsync(advanceId, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("farmers/{farmerId:guid}/advances")]
    public async Task<ActionResult<FarmerAdvanceDetails>> Create(Guid farmerId,
        [FromBody] CreateFarmerAdvanceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await advances.CreateAsync(farmerId, request, cancellationToken);
            return CreatedAtAction(nameof(Get), new { advanceId = result.Id }, result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("advances/{advanceId:guid}")]
    public async Task<ActionResult<FarmerAdvanceDetails>> Update(Guid advanceId,
        [FromBody] UpdateFarmerAdvanceRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.UpdateAsync(advanceId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/submit")]
    public async Task<ActionResult<FarmerAdvanceDetails>> Submit(Guid advanceId,
        [FromBody] AdvanceVersionRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.SubmitAsync(advanceId, request.ExpectedRowVersion, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/review")]
    public async Task<ActionResult<FarmerAdvanceDetails>> Review(Guid advanceId,
        [FromBody] ReviewFarmerAdvanceRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.ReviewAsync(advanceId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid advanceId, [FromBody] AdvanceVersionRequest request,
        CancellationToken cancellationToken)
    {
        try { await advances.CancelAsync(advanceId, request.ExpectedRowVersion, cancellationToken); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/disbursements")]
    public async Task<ActionResult<FarmerAdvanceDisbursementDetails>> Disburse(Guid advanceId,
        [FromBody] RecordFarmerAdvanceDisbursementRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.RecordDisbursementAsync(advanceId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/recovery-plans")]
    public async Task<ActionResult<FarmerAdvancePlanDetails>> SetRecoveryPlan(Guid advanceId,
        [FromBody] SetFarmerAdvanceRecoveryPlanRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.SetRecoveryPlanAsync(advanceId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/repayments")]
    public async Task<ActionResult<FarmerAdvanceRecoveryDetails>> Repay(Guid advanceId,
        [FromBody] RecordFarmerAdvanceRepaymentRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.RecordManualRepaymentAsync(advanceId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("advances/{advanceId:guid}/recoveries/{recoveryId:guid}/reversals")]
    public async Task<ActionResult<FarmerAdvanceReversalDetails>> RequestReversal(Guid advanceId, Guid recoveryId,
        [FromBody] RequestFarmerAdvanceReversalRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.RequestReversalAsync(advanceId, recoveryId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("advances/reversals/pending")]
    public async Task<ActionResult<IReadOnlyList<FarmerAdvanceReversalDetails>>> PendingReversals(CancellationToken cancellationToken)
    {
        try { return Ok(await advances.GetPendingReversalsAsync(cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("advances/reversals/{reversalId:guid}/review")]
    public async Task<ActionResult<FarmerAdvanceReversalDetails>> ReviewReversal(Guid reversalId,
        [FromBody] ReviewFarmerAdvanceReversalRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await advances.ReviewReversalAsync(reversalId, request, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("farmers/{farmerId:guid}/advances")]
    public async Task<ActionResult<IReadOnlyList<FarmerAdvanceListItem>>> ForFarmer(Guid farmerId,
        CancellationToken cancellationToken)
    {
        try { return Ok(await advances.GetForFarmerAsync(farmerId, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("farmers/{farmerId:guid}/advance-balance")]
    public async Task<ActionResult<FarmerAdvanceBalance>> Balance(Guid farmerId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await advances.GetBalanceAsync(farmerId, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("advances/reports/outstanding")]
    public async Task<ActionResult<DashboardPage<FarmerAdvanceListItem>>> OutstandingReport(int page = 1,
        int pageSize = 25, CancellationToken cancellationToken = default)
    {
        try { return Ok(await advances.GetOutstandingReportAsync(page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("advances/reports/recoveries")]
    public async Task<ActionResult<DashboardPage<FarmerAdvanceRecoveryReportRow>>> RecoveryReport(DateOnly? from,
        DateOnly? to, int page = 1, int pageSize = 25, CancellationToken cancellationToken = default)
    {
        try { return Ok(await advances.GetRecoveryReportAsync(from, to, page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }
}

public sealed record AdvanceVersionRequest([Required] string ExpectedRowVersion);
