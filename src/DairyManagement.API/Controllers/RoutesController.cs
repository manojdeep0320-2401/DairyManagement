using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageRoutes)]
[Route("api/v1/routes")]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class RoutesController(IRouteService routes) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<RoutePage>> List([FromQuery] string? search, [FromQuery] bool? isActive, [FromQuery] string? sortBy,
        [FromQuery] bool descending = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    { try { return Ok(await routes.SearchAsync(search, isActive, sortBy, descending, page, pageSize, cancellationToken)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RouteDetails>> Get(Guid id, CancellationToken cancellationToken)
    { try { var item = await routes.GetAsync(id, cancellationToken); return item is null ? NotFound() : Ok(item); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost]
    public async Task<ActionResult<RouteDetails>> Create(CreateRouteRequest request, CancellationToken cancellationToken)
    { try { var item = await routes.CreateAsync(request, cancellationToken); return CreatedAtAction(nameof(Get), new { id = item.Id }, item); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<RouteDetails>> Update(Guid id, UpdateRouteRequest request, CancellationToken cancellationToken)
    { try { var item = await routes.UpdateAsync(id, request, cancellationToken); return item is null ? NotFound() : Ok(item); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, RouteStatusRequest request, CancellationToken cancellationToken)
    { try { return await routes.SetStatusAsync(id, request.IsActive, cancellationToken) ? NoContent() : NotFound(); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPut("{id:guid}/villages")]
    public async Task<IActionResult> SetVillage(Guid id, RouteVillageRequest request, CancellationToken cancellationToken)
    { try { await routes.SetVillageAsync(id, request, cancellationToken); return NoContent(); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPut("{id:guid}/villages/{villageId:guid}")]
    public async Task<IActionResult> UpdateVillage(Guid id, Guid villageId, UpdateRouteVillageRequest request, CancellationToken cancellationToken)
    { try { return await routes.UpdateVillageAsync(id, villageId, request, cancellationToken) ? NoContent() : NotFound(); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }
}
