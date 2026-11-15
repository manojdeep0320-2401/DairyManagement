using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class VillageService(ApplicationDbContext db, ITenantContext tenantContext)
    : TenantOperationsServiceBase(db, tenantContext), IVillageService
{
    public async Task<VillagePage> SearchAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.Villages.AsNoTracking().Where(item => item.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(item => item.VillageName.Contains(term) || item.District.Contains(term) || item.State.Contains(term));
        }
        if (isActive.HasValue) query = query.Where(item => item.IsActive == isActive.Value);
        var count = await query.CountAsync(cancellationToken);
        var villages = await query.OrderBy(item => item.VillageName).ThenBy(item => item.District)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var ids = villages.Select(item => item.Id).ToArray();
        var routeCounts = await Db.RouteVillages.AsNoTracking().Where(item => item.TenantId == tenantId && item.IsActive && ids.Contains(item.VillageId))
            .Join(Db.CollectionRoutes.AsNoTracking().Where(route => route.IsActive), link => new { link.RouteId, link.TenantId }, route => new { RouteId = route.Id, route.TenantId },
                (link, route) => new { link.VillageId, link.RouteId }).Distinct().GroupBy(item => item.VillageId)
            .Select(group => new { Id = group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.Id, item => item.Count, cancellationToken);
        return new VillagePage(villages.Select(item => ToListItem(item, routeCounts.GetValueOrDefault(item.Id))).ToArray(), page, pageSize, count);
    }

    public async Task<VillageListItem?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var village = await Db.Villages.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (village is null) return null;
        var routeCount = await Db.RouteVillages.AsNoTracking().Where(item => item.TenantId == tenantId && item.VillageId == id && item.IsActive)
            .Join(Db.CollectionRoutes.AsNoTracking().Where(route => route.IsActive), link => new { link.RouteId, link.TenantId }, route => new { RouteId = route.Id, route.TenantId },
                (link, route) => route.Id).Distinct().CountAsync(cancellationToken);
        return ToListItem(village, routeCount);
    }

    public async Task<VillageListItem> CreateAsync(CreateVillageRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var name = request.VillageName.Trim();
        var district = request.District.Trim();
        var state = request.State.Trim();
        if (await Db.Villages.AnyAsync(item => item.TenantId == tenantId && item.VillageName == name && item.District == district && item.State == state, cancellationToken))
            throw new OperationalOperationException("This village already exists in the dairy.", isConflict: true);
        var village = new Village
        {
            TenantId = tenantId,
            VillageName = name,
            District = district,
            State = state,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };
        Db.Villages.Add(village);
        AddAudit(tenantId, "Village", village.Id, "VillageCreated", actor);
        try { await Db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (IsDuplicateVillage(exception))
        { throw new OperationalOperationException("This village already exists in the dairy.", isConflict: true); }
        return (await GetAsync(village.Id, cancellationToken))!;
    }

    public async Task<VillageListItem?> UpdateAsync(Guid id, UpdateVillageRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var village = await Db.Villages.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (village is null) return null;
        var name = request.VillageName.Trim();
        var district = request.District.Trim();
        var state = request.State.Trim();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await Db.Villages.AnyAsync(item => item.TenantId == tenantId && item.Id != id && item.VillageName == name && item.District == district && item.State == state, cancellationToken))
            throw new OperationalOperationException("Another village already has this name, district and state.", isConflict: true);
        List<RouteVillage> affectedLinks = [];
        if (village.IsActive && !request.IsActive)
        {
            affectedLinks = await Db.RouteVillages.Where(item => item.TenantId == tenantId && item.VillageId == id && item.IsActive).ToListAsync(cancellationToken);
            foreach (var link in affectedLinks)
            {
                link.IsActive = false;
                link.UpdatedAt = DateTimeOffset.UtcNow;
                link.UpdatedBy = actor;
            }
        }
        village.VillageName = name;
        village.District = district;
        village.State = state;
        village.IsActive = request.IsActive;
        village.UpdatedAt = DateTimeOffset.UtcNow;
        village.UpdatedBy = actor;
        AddAudit(tenantId, "Village", id, request.IsActive ? "VillageUpdated" : "VillageDeactivated", actor);
        foreach (var routeId in affectedLinks.Select(item => item.RouteId).Distinct())
        {
            var remaining = await Db.RouteVillages.Where(item => item.TenantId == tenantId && item.RouteId == routeId && item.IsActive).OrderBy(item => item.StopOrder).ToListAsync(cancellationToken);
            for (var index = 0; index < remaining.Count; index++) remaining[index].StopOrder = -(index + 1);
            AddAudit(tenantId, "CollectionRoute", routeId, "VillageStopRemoved", actor, $"Village {id} was deactivated");
        }
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            foreach (var routeId in affectedLinks.Select(item => item.RouteId).Distinct())
            {
                var remaining = await Db.RouteVillages.Where(item => item.TenantId == tenantId && item.RouteId == routeId && item.IsActive).OrderBy(item => item.StopOrder).ToListAsync(cancellationToken);
                for (var index = 0; index < remaining.Count; index++) { remaining[index].StopOrder = index + 1; remaining[index].UpdatedAt = DateTimeOffset.UtcNow; remaining[index].UpdatedBy = actor; }
            }
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateVillage(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new OperationalOperationException("Another village already has this name, district and state.", isConflict: true);
        }
        return await GetAsync(id, cancellationToken);
    }

    private static VillageListItem ToListItem(Village item, int routeCount) =>
        new(item.Id, item.VillageName, item.District, item.State, item.IsActive, routeCount);

    private static bool IsDuplicateVillage(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current.Message.Contains("UX_Villages_TenantId_Name_District_State", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
