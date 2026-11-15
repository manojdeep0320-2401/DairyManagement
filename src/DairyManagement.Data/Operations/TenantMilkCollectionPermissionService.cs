using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class TenantMilkCollectionPermissionService(ApplicationDbContext db, ITenantContext tenantContext,
    ISecurityComplianceService? security = null)
    : TenantOperationsServiceBase(db, tenantContext), ITenantMilkCollectionPermissionService
{
    public async Task<bool> HasAsync(TenantMilkCollectionPermission permission, CancellationToken cancellationToken)
    {
        RequireTenantId();
        RequireUserId();
        var field = typeof(TenantMilkCollectionPermission).GetField(permission.ToString());
        var displayCode = field?.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.DisplayAttribute), false)
            .Cast<System.ComponentModel.DataAnnotations.DisplayAttribute>().SingleOrDefault()?.Name;
        var code = displayCode?.Contains('.', StringComparison.Ordinal) == true ? displayCode : permission switch
        {
            TenantMilkCollectionPermission.CorrectCollections => "MilkCollection.Correct",
            TenantMilkCollectionPermission.ViewGps => "MilkCollection.Gps.View",
            TenantMilkCollectionPermission.ViewFarmerLedger => "FarmerLedger.View",
            TenantMilkCollectionPermission.RecordFarmerPayments => "FarmerPayments.Record",
            _ => "Legacy." + permission
        };
        if (security is not null) return await security.HasPermissionAsync(code, "Tenant", null, cancellationToken);
        return await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == TenantContext.TenantId
            && x.UserId == TenantContext.UserId && x.Permission == permission && x.RevokedAtUtc == null, cancellationToken);
    }

    public async Task<IReadOnlyList<TenantPermissionGrantDetails>> ListAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireOwner();
        var grants = await Db.TenantUserPermissionGrants.AsNoTracking().Where(x => x.TenantId == tenantId && x.RevokedAtUtc == null)
            .Join(Db.Users.AsNoTracking(), grant => new { Id = grant.UserId, TenantId = (Guid?)grant.TenantId },
                user => new { user.Id, user.TenantId }, (grant, user) => new { grant, user })
            .OrderBy(x => x.user.FullName).ThenBy(x => x.grant.Permission)
            .Select(x => new TenantPermissionGrantDetails(x.grant.Id, x.user.Id, x.user.FullName,
                x.user.Email ?? "", x.grant.Permission, x.grant.GrantedAtUtc, x.grant.GrantedBy))
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var denies = await Db.TenantUserPermissionOverrides.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.IsActive && x.Effect == PermissionEffect.Deny && x.ScopeType == "Tenant"
            && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
            .Select(x => new { x.UserId, x.PermissionCode }).ToListAsync(cancellationToken);
        return grants.Where(x => !denies.Any(d => d.UserId == x.UserId
            && d.PermissionCode == PermissionCode(x.Permission))).ToArray();
    }

    public async Task GrantAsync(TenantPermissionGrantRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireOwner();
        if (string.IsNullOrWhiteSpace(request.UserId) || !Enum.IsDefined(request.Permission))
            throw new OperationalOperationException("Choose a tenant user and a valid permission.");
        var target = await Db.Users.SingleOrDefaultAsync(x => x.Id == request.UserId && x.TenantId == tenantId
            && x.IsActive, cancellationToken)
            ?? throw new OperationalOperationException("Choose an active user from this dairy.");
        if (security is null)
        {
            var actor = RequireUserId();
            var legacyGrant = await Db.TenantUserPermissionGrants.SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.UserId == target.Id && x.Permission == request.Permission, cancellationToken);
            if (legacyGrant is null)
                Db.TenantUserPermissionGrants.Add(new TenantUserPermissionGrant
                { TenantId = tenantId, UserId = target.Id, Permission = request.Permission, GrantedAtUtc = DateTimeOffset.UtcNow, GrantedBy = actor });
            else if (legacyGrant.RevokedAtUtc.HasValue)
            {
                legacyGrant.RevokedAtUtc = null; legacyGrant.RevokedBy = null;
                legacyGrant.GrantedAtUtc = DateTimeOffset.UtcNow; legacyGrant.GrantedBy = actor;
            }
            await Db.SaveChangesAsync(cancellationToken);
            return;
        }
        var code = PermissionCode(request.Permission);
        await security.RequestPermissionChangeAsync(new PermissionChangeCommand("UserOverride", null, target.Id,
            code, PermissionEffect.Allow, "Tenant", null, "Requested from the legacy milk collection permission screen."), cancellationToken);
    }

    public async Task RevokeAsync(Guid grantId, CancellationToken cancellationToken)
    {
        var tenantId = RequireOwner();
        var grant = await Db.TenantUserPermissionGrants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == grantId
            && x.TenantId == tenantId && x.RevokedAtUtc == null, cancellationToken);
        if (grant is null) return;
        if (security is null)
        {
            var legacyGrant = await Db.TenantUserPermissionGrants.SingleAsync(x => x.Id == grantId && x.TenantId == tenantId, cancellationToken);
            legacyGrant.RevokedAtUtc = DateTimeOffset.UtcNow; legacyGrant.RevokedBy = RequireUserId();
            await Db.SaveChangesAsync(cancellationToken);
            return;
        }
        await security.RequestPermissionChangeAsync(new PermissionChangeCommand("UserOverride", null, grant.UserId,
            PermissionCode(grant.Permission), PermissionEffect.Deny, "Tenant", null,
            "Requested from the legacy milk collection permission screen."), cancellationToken);
    }

    private static string PermissionCode(TenantMilkCollectionPermission permission)
    {
        var field = typeof(TenantMilkCollectionPermission).GetField(permission.ToString());
        var code = field?.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.DisplayAttribute), false)
            .Cast<System.ComponentModel.DataAnnotations.DisplayAttribute>().SingleOrDefault()?.Name;
        return code?.Contains('.', StringComparison.Ordinal) == true ? code : permission switch
        {
            TenantMilkCollectionPermission.CorrectCollections => "MilkCollection.Correct",
            TenantMilkCollectionPermission.ViewGps => "MilkCollection.Gps.View",
            TenantMilkCollectionPermission.ViewFarmerLedger => "FarmerLedger.View",
            TenantMilkCollectionPermission.RecordFarmerPayments => "FarmerPayments.Record",
            _ => "Legacy." + permission
        };
    }

    private Guid RequireOwner()
    {
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can manage collection permissions.");
        return RequireTenantId();
    }
}
