using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.AccessChillingCentres)]
[Route("api/v1/chilling-centres")]
[DairyManagement.Core.Security.SaasFeature("CHILLING_CENTRES")]
public sealed class ChillingCentresController(IChillingCentreService chilling) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ChillingCentrePage>> List([FromQuery] string? search, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        try { return Ok(await chilling.SearchCentresAsync(search, isActive, page, pageSize, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<ActionResult<ChillingCentreDetails>> Create([FromBody] CreateChillingCentreRequest request, CancellationToken ct)
    {
        try
        {
            var item = await chilling.CreateCentreAsync(request, ct);
            return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
        }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ChillingCentreDetails>> Get(Guid id, CancellationToken ct)
    {
        try { var item = await chilling.GetCentreAsync(id, ct); return item is null ? NotFound() : Ok(item); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ChillingCentreDetails>> Update(Guid id, [FromBody] UpdateChillingCentreRequest request, CancellationToken ct)
    {
        try { var item = await chilling.UpdateCentreAsync(id, request, ct); return item is null ? NotFound() : Ok(item); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}/tanks")]
    public async Task<ActionResult<IReadOnlyList<MilkStorageTankDetails>>> Tanks(Guid id, CancellationToken ct)
    {
        try { return Ok(await chilling.GetTanksAsync(id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/tanks")]
    public async Task<ActionResult<MilkStorageTankDetails>> CreateTank(Guid id, [FromBody] CreateMilkStorageTankRequest request, CancellationToken ct)
    {
        try
        {
            var tank = await chilling.CreateTankAsync(id, request, ct);
            return CreatedAtAction(nameof(Tanks), new { id }, tank);
        }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id:guid}/tanks/{tankId:guid}")]
    public async Task<ActionResult<MilkStorageTankDetails>> UpdateTank(Guid id, Guid tankId,
        [FromBody] UpdateMilkStorageTankRequest request, CancellationToken ct)
    {
        try { var tank = await chilling.UpdateTankAsync(id, tankId, request, ct); return tank is null ? NotFound() : Ok(tank); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}/staff")]
    public async Task<ActionResult<ChillingCentreDetails>> Staff(Guid id, CancellationToken ct)
    {
        try { var centre = await chilling.GetCentreAsync(id, ct); return centre is null ? NotFound() : Ok(centre); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}/assignable-users")]
    public async Task<IActionResult> AssignableUsers(Guid id, CancellationToken ct)
    {
        try { return Ok(await chilling.GetAssignableUsersAsync(id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:guid}/staff")]
    public async Task<ActionResult<ChillingCentreStaffDetails>> AssignStaff(Guid id,
        [FromBody] AssignChillingCentreStaffRequest request, CancellationToken ct)
    {
        try { return Ok(await chilling.AssignStaffAsync(id, request, ct)); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpDelete("{id:guid}/staff/{assignmentId:guid}")]
    public async Task<IActionResult> RevokeStaff(Guid id, Guid assignmentId, CancellationToken ct)
    {
        try { return await chilling.RevokeStaffAsync(id, assignmentId, ct) ? NoContent() : NotFound(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
