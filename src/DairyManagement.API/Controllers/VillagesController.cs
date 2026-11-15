using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageVillages)]
[Route("api/v1/villages")]
[DairyManagement.Core.Security.SaasFeature("COLLECTOR_MANAGEMENT")]
public sealed class VillagesController(IVillageService villages) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<VillagePage>> List([FromQuery] string? search, [FromQuery] bool? isActive, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    { try { return Ok(await villages.SearchAsync(search, isActive, page, pageSize, cancellationToken)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VillageListItem>> Get(Guid id, CancellationToken cancellationToken)
    { try { var item = await villages.GetAsync(id, cancellationToken); return item is null ? NotFound() : Ok(item); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost]
    public async Task<ActionResult<VillageListItem>> Create(CreateVillageRequest request, CancellationToken cancellationToken)
    { try { var item = await villages.CreateAsync(request, cancellationToken); return CreatedAtAction(nameof(Get), new { id = item.Id }, item); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<VillageListItem>> Update(Guid id, UpdateVillageRequest request, CancellationToken cancellationToken)
    { try { var item = await villages.UpdateAsync(id, request, cancellationToken); return item is null ? NotFound() : Ok(item); } catch (OperationalOperationException e) { return e.IsConflict ? Conflict(new { message = e.Message }) : BadRequest(new { message = e.Message }); } catch (UnauthorizedAccessException) { return Forbid(); } }
}
