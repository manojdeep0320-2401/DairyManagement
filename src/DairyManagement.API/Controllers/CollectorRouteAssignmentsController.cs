using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageAssignments)]
[Route("api/v1/collector-route-assignments")]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class CollectorRouteAssignmentsController(ICollectorRouteAssignmentService assignments) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CollectorRouteAssignmentPage>> List([FromQuery] Guid? collectorId, [FromQuery] Guid? routeId,
        [FromQuery] ShiftType? shiftType, [FromQuery] bool? isActive, [FromQuery] DateOnly? onDate, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    { try { return Ok(await assignments.SearchAsync(collectorId, routeId, shiftType, isActive, onDate, page, pageSize, cancellationToken)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost]
    public async Task<ActionResult<CollectorRouteAssignmentItem>> Create(CreateCollectorRouteAssignmentRequest request, CancellationToken cancellationToken)
    { try { var item = await assignments.CreateAsync(request, cancellationToken); return Created($"{Request.Path}/{item.Id}", item); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost("{id:guid}/end")]
    public async Task<IActionResult> End(Guid id, EndCollectorRouteAssignmentRequest request, CancellationToken cancellationToken)
    { try { return await assignments.EndAsync(id, request, cancellationToken) ? NoContent() : NotFound(); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpGet("collector/{collectorId:guid}")]
    public async Task<ActionResult<IReadOnlyList<CollectorRouteAssignmentItem>>> ForCollector(Guid collectorId, [FromQuery] bool includeHistory = true, CancellationToken cancellationToken = default)
    { try { return Ok(await assignments.ForCollectorAsync(collectorId, includeHistory, cancellationToken)); } catch (UnauthorizedAccessException) { return Forbid(); } }
}
