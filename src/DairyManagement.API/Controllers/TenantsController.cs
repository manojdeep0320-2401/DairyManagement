using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

public sealed record TenantListItem(Guid Id, string DairyName, string TenantCode, string OwnerName, string MobileNumber, string? Email, string? District, string? State, bool IsActive, DateTimeOffset CreatedAt);

[ApiController, Authorize(Policy = DairyPolicies.ManageTenants)]
[Route("api/v1/tenants")]
public sealed class TenantsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantListItem>>> List([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Tenants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.DairyName.Contains(term) || x.TenantCode.Contains(term) || x.OwnerName.Contains(term));
        }
        var rows = await query.OrderBy(x => x.DairyName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(rows.Select(ToListItem).ToArray());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TenantListItem>> Get(Guid id, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        return tenant is null ? NotFound() : Ok(ToListItem(tenant));
    }

    [HttpPost]
    public async Task<ActionResult<TenantListItem>> Create(TenantCreateRequest request, CancellationToken cancellationToken)
    {
        var code = request.TenantCode.Trim().ToUpperInvariant();
        if (await db.Tenants.AnyAsync(x => x.TenantCode == code, cancellationToken)) return Conflict(new { message = "Tenant code is already in use." });
        var now = DateTimeOffset.UtcNow;
        var tenant = new Tenant
        {
            DairyName = request.DairyName.Trim(), TenantCode = code, OwnerName = request.OwnerName.Trim(),
            MobileNumber = request.MobileNumber.Trim(), Email = request.Email?.Trim(), Address = request.Address?.Trim(),
            Village = request.Village?.Trim(), District = request.District?.Trim(), State = request.State?.Trim(),
            CreatedAt = now, LedgerGoLiveAtUtc = now
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = tenant.Id }, ToListItem(tenant));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TenantListItem>> Update(Guid id, TenantUpdateRequest request, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (tenant is null) return NotFound();
        var code = request.TenantCode.Trim().ToUpperInvariant();
        if (await db.Tenants.AnyAsync(x => x.Id != id && x.TenantCode == code, cancellationToken))
            return Conflict(new { message = "Tenant code is already in use." });
        tenant.DairyName = request.DairyName.Trim();
        tenant.TenantCode = code;
        tenant.OwnerName = request.OwnerName.Trim();
        tenant.MobileNumber = request.MobileNumber.Trim();
        tenant.Email = request.Email?.Trim();
        tenant.Address = request.Address?.Trim();
        tenant.Village = request.Village?.Trim();
        tenant.District = request.District?.Trim();
        tenant.State = request.State?.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return Ok(ToListItem(tenant));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] UpdateUserStatusRequest request, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (tenant is null) return NotFound();
        tenant.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static TenantListItem ToListItem(Tenant x) => new(x.Id, x.DairyName, x.TenantCode, x.OwnerName, x.MobileNumber, x.Email, x.District, x.State, x.IsActive, x.CreatedAt);
}
