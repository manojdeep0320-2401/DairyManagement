using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Identity;

public sealed class IdentityOperationException(string message) : Exception(message);

public sealed class UserManagementService(
    UserManager<ApplicationUser> users,
    RoleManager<ApplicationRole> roles,
    ApplicationDbContext db,
    ITenantContext tenantContext,
    ISecurityComplianceService? securityCompliance = null) : IUserManagementService
{
    public async Task<UserPage> SearchAsync(string? search, Guid? tenantId, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = ScopedQuery(tenantId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || (x.Email != null && x.Email.Contains(term)) || (x.PhoneNumber != null && x.PhoneNumber.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(x => x.FullName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var items = new List<UserListItem>(rows.Count);
        foreach (var row in rows) items.Add(await ToListItem(row));
        return new UserPage(items, page, pageSize, total);
    }

    public async Task<UserListItem?> GetAsync(string id, Guid? tenantId, CancellationToken cancellationToken)
    {
        var user = await ScopedQuery(tenantId).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return user is null ? null : await ToListItem(user);
    }

    public async Task<UserListItem> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var roleName = request.Role.Trim();
        var effectiveTenant = ResolveTenantForCreate(roleName, request.TenantId);
        if (effectiveTenant is Guid tenant && !await db.Tenants.AnyAsync(x => x.Id == tenant && x.IsActive, cancellationToken))
            throw new IdentityOperationException("The selected dairy tenant does not exist or is inactive.");
        if (!await roles.RoleExistsAsync(roleName)) throw new IdentityOperationException("The requested role is not available.");
        if (roleName == DairyRoles.SuperAdmin && effectiveTenant.HasValue) throw new IdentityOperationException("SuperAdmin accounts must be platform-level accounts without a dairy tenant.");
        if (roleName != DairyRoles.SuperAdmin && !effectiveTenant.HasValue) throw new IdentityOperationException("A dairy tenant is required for this role.");

        var user = new ApplicationUser
        {
            UserName = request.Email.Trim(), Email = request.Email.Trim(), FullName = request.FullName.Trim(),
            PhoneNumber = request.PhoneNumber?.Trim(), TenantId = effectiveTenant, IsActive = true,
            EmailConfirmed = false, CreatedAt = DateTimeOffset.UtcNow
        };
        var create = await users.CreateAsync(user, request.InitialPassword);
        if (!create.Succeeded) throw new IdentityOperationException(string.Join("; ", create.Errors.Select(x => x.Description)));
        var addRole = await users.AddToRoleAsync(user, roleName);
        if (!addRole.Succeeded)
        {
            await users.DeleteAsync(user);
            throw new IdentityOperationException(string.Join("; ", addRole.Errors.Select(x => x.Description)));
        }
        await RecordRoleAssignmentAsync(user, roleName, "Assigned", cancellationToken);
        return await ToListItem(user);
    }

    public async Task<UserListItem?> UpdateAsync(string id, UpdateUserRequest request, Guid? tenantId, CancellationToken cancellationToken)
    {
        var user = await ScopedQuery(tenantId, trackChanges: true).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (user is null || !CanManage(user)) return null;
        var roleName = request.Role.Trim();
        var currentRoles = await users.GetRolesAsync(user);
        var isSelf = user.Id == tenantContext.UserId;
        var isRetainingOwnOwnerRole = isSelf && roleName == DairyRoles.Owner && currentRoles.Contains(DairyRoles.Owner, StringComparer.Ordinal);
        if (!isRetainingOwnOwnerRole) ValidateManageableRole(roleName, user.TenantId);
        if (isSelf && currentRoles.Any(role => role is DairyRoles.Owner or DairyRoles.SuperAdmin) && !currentRoles.Contains(roleName, StringComparer.Ordinal))
            throw new IdentityOperationException("You cannot remove your own platform or dairy owner role.");
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber?.Trim();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        var update = await users.UpdateAsync(user);
        if (!update.Succeeded) throw new IdentityOperationException(string.Join("; ", update.Errors.Select(x => x.Description)));
        if (!currentRoles.Contains(roleName, StringComparer.Ordinal))
        {
            var remove = await users.RemoveFromRolesAsync(user, currentRoles);
            if (!remove.Succeeded) throw new IdentityOperationException("Could not update current roles.");
            var add = await users.AddToRoleAsync(user, roleName);
            if (!add.Succeeded) throw new IdentityOperationException(string.Join("; ", add.Errors.Select(x => x.Description)));
            await users.UpdateSecurityStampAsync(user);
            foreach (var oldRole in currentRoles)
                await RecordRoleAssignmentAsync(user, oldRole, "Removed", cancellationToken);
            await RecordRoleAssignmentAsync(user, roleName, "Assigned", cancellationToken);
        }
        return await ToListItem(user);
    }

    public async Task<bool> SetActiveAsync(string id, bool isActive, Guid? tenantId, CancellationToken cancellationToken)
    {
        var user = await ScopedQuery(tenantId, trackChanges: true).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (user is null || !CanManage(user)) return false;
        if (user.Id == tenantContext.UserId) throw new IdentityOperationException("You cannot deactivate your own account.");
        user.IsActive = isActive;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        user.LockoutEnabled = true;
        user.LockoutEnd = isActive ? null : DateTimeOffset.MaxValue;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) throw new IdentityOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
        await users.UpdateSecurityStampAsync(user);
        await db.RefreshTokens.Where(x => x.UserId == user.Id && x.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellationToken);
        return true;
    }

    public async Task<bool> AssignRoleAsync(string id, string role, Guid? tenantId, CancellationToken cancellationToken)
    {
        var user = await ScopedQuery(tenantId, trackChanges: true).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (user is null || !CanManage(user)) return false;
        role = role.Trim();
        ValidateManageableRole(role, user.TenantId);
        if (!await roles.RoleExistsAsync(role)) throw new IdentityOperationException("The requested role is invalid.");
        var result = await users.AddToRoleAsync(user, role);
        if (!result.Succeeded) throw new IdentityOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
        await users.UpdateSecurityStampAsync(user);
        await RecordRoleAssignmentAsync(user, role, "Assigned", cancellationToken);
        return true;
    }

    public async Task<bool> RemoveRoleAsync(string id, string role, Guid? tenantId, CancellationToken cancellationToken)
    {
        var user = await ScopedQuery(tenantId, trackChanges: true).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (user is null || !CanManage(user)) return false;
        role = role.Trim();
        ValidateManageableRole(role, user.TenantId);
        var current = await users.GetRolesAsync(user);
        if (!current.Contains(role, StringComparer.Ordinal)) return true;
        if (current.Count <= 1) throw new IdentityOperationException("Each account must keep at least one role.");
        var result = await users.RemoveFromRoleAsync(user, role);
        if (!result.Succeeded) throw new IdentityOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
        await users.UpdateSecurityStampAsync(user);
        await RecordRoleAssignmentAsync(user, role, "Removed", cancellationToken);
        return true;
    }

    private async Task RecordRoleAssignmentAsync(ApplicationUser user, string role, string action, CancellationToken ct)
    {
        var actorId = tenantContext.UserId ?? "System";
        var tenantId = user.TenantId;
        if (tenantId.HasValue)
            db.RoleAssignmentHistories.Add(new DairyManagement.Core.Entities.RoleAssignmentHistory
            {
                TenantId = tenantId.Value, UserId = user.Id, RoleName = role, Action = action,
                ActorUserId = actorId, Reason = "Role membership changed through team administration."
            });
        var audit = new DairyManagement.Core.Entities.AuditEvent
        {
            TenantId = tenantId, ActorUserId = tenantContext.UserId, ActorType = tenantContext.UserId is null ? "System" : "User",
            ModuleCode = "Security", EntityType = "ApplicationUser", EntityId = user.Id,
            Action = "Role" + action, Outcome = "Succeeded",
            SafeDetailsJson = System.Text.Json.JsonSerializer.Serialize(new { Role = role })
        };
        db.AuditEvents.Add(audit);
        db.AuditOutbox.Add(new DairyManagement.Core.Entities.AuditOutbox { AuditEventId = audit.Id });
        if (securityCompliance is not null)
            await securityCompliance.RecordSecurityEventAsync(new RecordSecurityEventCommand(tenantId, actorId,
                "Security.RoleChanged", "Succeeded", SecuritySeverity.High, user.Id), ct);
        else
            await db.SaveChangesAsync(ct);
    }
    private IQueryable<ApplicationUser> ScopedQuery(Guid? requestedTenant, bool trackChanges = false)
    {
        var query = users.Users.AsQueryable();
        if (!trackChanges) query = query.AsNoTracking();
        if (tenantContext.IsPlatformAdmin)
            return requestedTenant.HasValue ? query.Where(x => x.TenantId == requestedTenant) : query.Where(x => x.TenantId == null);
        var actorTenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException("The account is not associated with a dairy tenant.");
        if (requestedTenant.HasValue && requestedTenant != actorTenant) throw new UnauthorizedAccessException("Cross-tenant access is not allowed.");
        return query.Where(x => x.TenantId == actorTenant);
    }

    private Guid? ResolveTenantForCreate(string role, Guid? requestedTenant)
    {
        if (tenantContext.IsPlatformAdmin)
        {
            if (role == DairyRoles.SuperAdmin)
            {
                if (requestedTenant.HasValue) throw new IdentityOperationException("Platform administrators must not be assigned to a dairy tenant.");
                return null;
            }
            if (!requestedTenant.HasValue) throw new IdentityOperationException("A dairy tenant is required for dairy users.");
            return requestedTenant;
        }
        var actorTenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException("The account is not associated with a dairy tenant.");
        if (requestedTenant.HasValue && requestedTenant != actorTenant) throw new UnauthorizedAccessException("Cross-tenant access is not allowed.");
        ValidateManageableRole(role, actorTenant);
        return actorTenant;
    }

    private void ValidateManageableRole(string role, Guid? userTenant)
    {
        if (!tenantContext.IsPlatformAdmin && !tenantContext.IsOwner)
            throw new UnauthorizedAccessException("Only a dairy Owner can assign team roles.");
        if (!tenantContext.IsPlatformAdmin && role is not (DairyRoles.Manager or DairyRoles.Collector or DairyRoles.ChillingCentreOperator))
            throw new IdentityOperationException("Owners can assign only Manager or Collector roles.");
        if (userTenant is null && !tenantContext.IsPlatformAdmin)
            throw new UnauthorizedAccessException("Platform accounts cannot be managed by tenant users.");
        if (!DairyRoles.All.Contains(role, StringComparer.Ordinal)) throw new IdentityOperationException("The requested role is invalid.");
        if (role == DairyRoles.SuperAdmin && userTenant.HasValue) throw new IdentityOperationException("SuperAdmin accounts must be platform-level accounts without a dairy tenant.");
        if (role != DairyRoles.SuperAdmin && !userTenant.HasValue) throw new IdentityOperationException("Dairy roles must be associated with a tenant.");
    }

    private bool CanManage(ApplicationUser target)
    {
        if (tenantContext.IsPlatformAdmin) return true;
        return target.TenantId.HasValue && target.TenantId == tenantContext.TenantId;
    }

    private async Task<UserListItem> ToListItem(ApplicationUser user) =>
        new(user.Id, user.FullName, user.Email ?? "", user.PhoneNumber, user.IsActive, user.CreatedAt, user.LastLoginAt, user.TenantId, (await users.GetRolesAsync(user)).ToArray());

}







