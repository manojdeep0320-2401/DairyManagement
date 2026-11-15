using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageCollectors)]
[Route("api/v1/collectors")]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class CollectorsController(ICollectorService collectors) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CollectorPage>> List([FromQuery] string? search, [FromQuery] bool? isActive, [FromQuery] string? village,
        [FromQuery] Guid? routeId, [FromQuery] string? sortBy, [FromQuery] bool descending = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    {
        try { return Ok(await collectors.SearchAsync(search, isActive, village, routeId, sortBy, descending, page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CollectorDetails>> Get(Guid id, CancellationToken cancellationToken)
    {
        try { var item = await collectors.GetAsync(id, cancellationToken); return item is null ? NotFound() : Ok(item); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<ActionResult<CollectorDetails>> Create(CreateCollectorRequest request, CancellationToken cancellationToken)
    {
        try { var item = await collectors.CreateAsync(request, cancellationToken); return CreatedAtAction(nameof(Get), new { id = item.Id }, item); }
        catch (OperationalOperationException exception) { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CollectorDetails>> Update(Guid id, UpdateCollectorRequest request, CancellationToken cancellationToken)
    {
        try { var item = await collectors.UpdateAsync(id, request, cancellationToken); return item is null ? NotFound() : Ok(item); }
        catch (OperationalOperationException exception) { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, CollectorStatusRequest request, CancellationToken cancellationToken)
    {
        try { return await collectors.SetStatusAsync(id, request.IsActive, cancellationToken) ? NoContent() : NotFound(); }
        catch (OperationalOperationException exception) { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}

[ApiController, Authorize(Roles = DairyRoles.Collector)]
[Route("api/v1/collectors/me")]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class CollectorSelfController(ICollectorService collectors) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CollectorDetails>> Get(CancellationToken cancellationToken)
    {
        try { var item = await collectors.GetCurrentCollectorAsync(cancellationToken); return item is null ? NotFound() : Ok(item); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("routes")]
    public async Task<ActionResult<IReadOnlyList<CollectorRouteSummary>>> Routes(CancellationToken cancellationToken)
    {
        try { return Ok(await collectors.GetCurrentCollectorRoutesAsync(cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
