using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class RouteService(ApplicationDbContext db, ITenantContext tenantContext)
    : TenantOperationsServiceBase(db, tenantContext), IRouteService
{
    private readonly TenantCodeGenerator codes = new(db);

    public async Task<RoutePage> SearchAsync(string? search, bool? isActive, string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.CollectionRoutes.AsNoTracking().Where(item => item.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(item => item.RouteName.Contains(term) || item.RouteCode.Contains(term));
        }
        if (isActive.HasValue) query = query.Where(item => item.IsActive == isActive.Value);
        var total = await query.CountAsync(cancellationToken);
        query = ApplySort(query, sortBy, descending);
        var routes = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        if (routes.Count == 0) return new RoutePage([], page, pageSize, total);
        var ids = routes.Select(item => item.Id).ToArray();
        var villages = await Db.RouteVillages.AsNoTracking().Where(item => item.TenantId == tenantId && item.IsActive && ids.Contains(item.RouteId))
            .GroupBy(item => item.RouteId).Select(group => new { Id = group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.Id, item => item.Count, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var collectors = await Db.CollectorRouteAssignments.AsNoTracking().Where(item => item.TenantId == tenantId && item.IsActive
                && ids.Contains(item.RouteId) && item.EffectiveFrom <= today && (!item.EffectiveTo.HasValue || item.EffectiveTo >= today))
            .Select(item => new { item.RouteId, item.CollectorId }).Distinct().GroupBy(item => item.RouteId)
            .Select(group => new { Id = group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.Id, item => item.Count, cancellationToken);
        var items = routes.Select(item => new RouteListItem(item.Id, item.RouteCode, item.RouteName, item.IsActive,
            villages.GetValueOrDefault(item.Id), collectors.GetValueOrDefault(item.Id))).ToArray();
        return new RoutePage(items, page, pageSize, total);
    }

    public async Task<RouteDetails?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var route = await Db.CollectionRoutes.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (route is null) return null;
        var villageRows = await Db.RouteVillages.AsNoTracking().Where(item => item.TenantId == tenantId && item.RouteId == id)
            .Join(Db.Villages.AsNoTracking(), link => new { link.VillageId, link.TenantId }, village => new { VillageId = village.Id, village.TenantId },
                (link, village) => new { link, village })
            .OrderBy(row => row.link.StopOrder).ThenBy(row => row.village.VillageName)
            .Select(row => new RouteVillageItem(row.village.Id, row.village.VillageName, row.village.District, row.village.State, row.link.StopOrder, row.link.IsActive))
            .ToListAsync(cancellationToken);
        var collectorRows = await Db.CollectorRouteAssignments.AsNoTracking().Where(item => item.TenantId == tenantId && item.RouteId == id)
            .Join(Db.Collectors.AsNoTracking(), assignment => new { assignment.CollectorId, assignment.TenantId }, collector => new { CollectorId = collector.Id, collector.TenantId },
                (assignment, collector) => new { assignment, collector })
            .OrderBy(row => row.assignment.EffectiveFrom).ThenBy(row => row.assignment.ShiftType)
            .Select(row => new RouteCollectorItem(row.collector.Id, row.collector.CollectorCode, row.collector.FullName,
                row.assignment.ShiftType, row.assignment.EffectiveFrom, row.assignment.EffectiveTo, row.assignment.IsActive))
            .ToListAsync(cancellationToken);
        var history = await GetHistoryAsync(tenantId, "CollectionRoute", id, cancellationToken);
        return new RouteDetails(route.Id, route.RouteCode, route.RouteName, route.Description, route.IsActive,
            route.CreatedAt, route.CreatedBy, route.UpdatedAt, route.UpdatedBy, villageRows, collectorRows, history);
    }

    public async Task<RouteDetails> CreateAsync(CreateRouteRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var route = new CollectionRoute
        {
            TenantId = tenantId,
            RouteCode = await codes.NextAsync(tenantId, "CollectionRoute", "RTE", cancellationToken),
            RouteName = request.RouteName.Trim(),
            Description = CleanOptional(request.Description),
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };
        Db.CollectionRoutes.Add(route);
        AddAudit(tenantId, "CollectionRoute", route.Id, "RouteCreated", actor);
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await GetAsync(route.Id, cancellationToken))!;
    }

    public async Task<RouteDetails?> UpdateAsync(Guid id, UpdateRouteRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var route = await Db.CollectionRoutes.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (route is null) return null;
        route.RouteName = request.RouteName.Trim();
        route.Description = CleanOptional(request.Description);
        route.UpdatedAt = DateTimeOffset.UtcNow;
        route.UpdatedBy = actor;
        AddAudit(tenantId, "CollectionRoute", id, "RouteUpdated", actor);
        await Db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<bool> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var route = await Db.CollectionRoutes.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (route is null) return false;
        if (route.IsActive == isActive) return true;
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        route.IsActive = isActive;
        route.UpdatedAt = DateTimeOffset.UtcNow;
        route.UpdatedBy = actor;
        if (!isActive)
        {
            var now = DateTimeOffset.UtcNow;
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            var assignments = await Db.CollectorRouteAssignments.Where(item => item.TenantId == tenantId && item.RouteId == id && item.IsActive).ToListAsync(cancellationToken);
            foreach (var assignment in assignments)
            {
                assignment.IsActive = false;
                assignment.EffectiveTo = assignment.EffectiveFrom > today ? assignment.EffectiveFrom.AddDays(-1) : today;
                assignment.EndedAt = now;
                assignment.EndedBy = actor;
                AddAudit(tenantId, "CollectorRouteAssignment", assignment.Id, "AssignmentEnded", actor, "Route deactivated");
            }
        }
        AddAudit(tenantId, "CollectionRoute", id, isActive ? "RouteActivated" : "RouteDeactivated", actor);
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetVillageAsync(Guid routeId, RouteVillageRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (request.StopOrder < 1) throw new OperationalOperationException("Stop order must be 1 or higher.");
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await Db.CollectionRoutes.AnyAsync(item => item.Id == routeId && item.TenantId == tenantId && item.IsActive, cancellationToken))
            throw new OperationalOperationException("Choose an active route.");
        if (!await Db.Villages.AnyAsync(item => item.Id == request.VillageId && item.TenantId == tenantId && item.IsActive, cancellationToken))
            throw new OperationalOperationException("Choose an active village in this dairy.");
        var links = await Db.RouteVillages.Where(item => item.TenantId == tenantId && item.RouteId == routeId && item.IsActive)
            .OrderBy(item => item.StopOrder).ToListAsync(cancellationToken);
        var target = await Db.RouteVillages.SingleOrDefaultAsync(item => item.TenantId == tenantId && item.RouteId == routeId && item.VillageId == request.VillageId, cancellationToken);
        if (target is { IsActive: true }) throw new OperationalOperationException("This village is already on the route.", isConflict: true);
        if (request.StopOrder > links.Count + 1) throw new OperationalOperationException($"Stop order must be between 1 and {links.Count + 1}.");
        var insertionIndex = Math.Min(request.StopOrder - 1, links.Count);
        if (target is null)
        {
            target = new RouteVillage { TenantId = tenantId, RouteId = routeId, VillageId = request.VillageId, StopOrder = -1, CreatedBy = actor };
            Db.RouteVillages.Add(target);
        }
        else { target.IsActive = true; target.UpdatedAt = DateTimeOffset.UtcNow; target.UpdatedBy = actor; }
        links.Insert(insertionIndex, target);
        await SaveVillageOrderAsync(tenantId, routeId, links, actor, cancellationToken);
        AddAudit(tenantId, "CollectionRoute", routeId, "VillageAddedToRoute", actor, $"Village {request.VillageId}; stop {insertionIndex + 1}");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UpdateVillageAsync(Guid routeId, Guid villageId, UpdateRouteVillageRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (request.StopOrder < 1) throw new OperationalOperationException("Stop order must be 1 or higher.");
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var target = await Db.RouteVillages.SingleOrDefaultAsync(item => item.TenantId == tenantId && item.RouteId == routeId && item.VillageId == villageId, cancellationToken);
        if (target is null) return false;
        var links = await Db.RouteVillages.Where(item => item.TenantId == tenantId && item.RouteId == routeId && item.IsActive && item.Id != target.Id)
            .OrderBy(item => item.StopOrder).ToListAsync(cancellationToken);
        if (request.IsActive)
        {
            if (request.StopOrder > links.Count + 1) throw new OperationalOperationException($"Stop order must be between 1 and {links.Count + 1}.");
            if (!await Db.CollectionRoutes.AnyAsync(item => item.Id == routeId && item.TenantId == tenantId && item.IsActive, cancellationToken)
                || !await Db.Villages.AnyAsync(item => item.Id == villageId && item.TenantId == tenantId && item.IsActive, cancellationToken))
                throw new OperationalOperationException("Only active routes and villages can be assigned.");
            target.IsActive = true;
            links.Insert(Math.Min(request.StopOrder - 1, links.Count), target);
            target.UpdatedAt = DateTimeOffset.UtcNow;
            target.UpdatedBy = actor;
            await SaveVillageOrderAsync(tenantId, routeId, links, actor, cancellationToken);
        }
        else
        {
            target.IsActive = false;
            target.UpdatedAt = DateTimeOffset.UtcNow;
            target.UpdatedBy = actor;
            await SaveVillageOrderAsync(tenantId, routeId, links, actor, cancellationToken);
        }
        AddAudit(tenantId, "CollectionRoute", routeId, request.IsActive ? "VillageRouteStopUpdated" : "VillageRemovedFromRoute", actor, $"Village {villageId}");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task SaveVillageOrderAsync(Guid tenantId, Guid routeId, IReadOnlyList<RouteVillage> links, string actor, CancellationToken cancellationToken)
    {
        for (var index = 0; index < links.Count; index++) links[index].StopOrder = -(index + 1);
        await Db.SaveChangesAsync(cancellationToken);
        for (var index = 0; index < links.Count; index++)
        {
            links[index].StopOrder = index + 1;
            links[index].UpdatedAt = DateTimeOffset.UtcNow;
            links[index].UpdatedBy = actor;
        }
    }

    private static IQueryable<CollectionRoute> ApplySort(IQueryable<CollectionRoute> query, string? sortBy, bool descending) =>
        (sortBy?.Trim().ToLowerInvariant(), descending) switch
        {
            ("code", false) => query.OrderBy(item => item.RouteCode),
            ("code", true) => query.OrderByDescending(item => item.RouteCode),
            ("status", false) => query.OrderBy(item => item.IsActive).ThenBy(item => item.RouteName),
            ("status", true) => query.OrderByDescending(item => item.IsActive).ThenBy(item => item.RouteName),
            ("created", true) => query.OrderByDescending(item => item.CreatedAt),
            ("created", false) => query.OrderBy(item => item.CreatedAt),
            ("name", true) => query.OrderByDescending(item => item.RouteName),
            _ => query.OrderBy(item => item.RouteName)
        };
}
