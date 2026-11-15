using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Roles = DairyRoles.Owner)]
[DairyManagement.Core.Security.SaasFeature("CORE_OPERATIONS")]
[Route("api/v1/users")]
public sealed class UsersController(IUserManagementService users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserPage>> Search([FromQuery] string? search, [FromQuery] Guid? tenantId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    {
        try { return Ok(await users.SearchAsync(search, tenantId, page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserListItem>> Get(string id, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        try { var user = await users.GetAsync(id, tenantId, cancellationToken); return user is null ? NotFound() : Ok(user); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<ActionResult<UserListItem>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        try { var user = await users.CreateAsync(request, cancellationToken); return CreatedAtAction(nameof(Get), new { id = user.Id, tenantId = user.TenantId }, user); }
        catch (IdentityOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserListItem>> Update(string id, UpdateUserRequest request, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        try { var user = await users.UpdateAsync(id, request, tenantId, cancellationToken); return user is null ? NotFound() : Ok(user); }
        catch (IdentityOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id}/roles")]
    public async Task<IActionResult> AssignRole(string id, RoleAssignmentRequest request, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        try { return await users.AssignRoleAsync(id, request.Role, tenantId, cancellationToken) ? NoContent() : NotFound(); }
        catch (IdentityOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpDelete("{id}/roles/{role}")]
    public async Task<IActionResult> RemoveRole(string id, string role, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        try { return await users.RemoveRoleAsync(id, role, tenantId, cancellationToken) ? NoContent() : NotFound(); }
        catch (IdentityOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPatch("{id}/status")]
    public async Task<IActionResult> SetStatus(string id, UpdateUserStatusRequest request, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        try { return await users.SetActiveAsync(id, request.IsActive, tenantId, cancellationToken) ? NoContent() : NotFound(); }
        catch (IdentityOperationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
