using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ViewFarmerLedger)]
[Route("api/v1/farmers/{farmerId:guid}")]
[DairyManagement.Core.Security.SaasFeature("FARMER_LEDGER")]
public sealed class FarmerLedgerController(IFarmerLedgerService ledger) : ControllerBase
{
    [HttpGet("ledger")]
    public async Task<ActionResult<FarmerLedgerPage>> GetLedger(Guid farmerId, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] FarmerLedgerEntryType? entryType,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await ledger.GetLedgerAsync(farmerId, from, to, entryType, page, pageSize, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpGet("balance")]
    public async Task<ActionResult<FarmerLedgerBalance>> GetBalance(Guid farmerId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await ledger.GetBalanceAsync(farmerId, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("ledger/opening-balance")]
    public async Task<ActionResult<FarmerLedgerEntryDetails>> SetOpeningBalance(Guid farmerId,
        SetFarmerOpeningBalanceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await ledger.SetOpeningBalanceAsync(farmerId, request, cancellationToken);
            return CreatedAtAction(nameof(GetLedger), new { farmerId }, result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }
}
