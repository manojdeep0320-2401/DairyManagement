using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class CollectorRouteAssignmentService(ApplicationDbContext db, ITenantContext tenantContext)
    : TenantOperationsServiceBase(db, tenantContext), ICollectorRouteAssignmentService
{
    public async Task<CollectorRouteAssignmentPage> SearchAsync(Guid? collectorId, Guid? routeId, ShiftType? shiftType, bool? isActive, DateOnly? onDate, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.CollectorRouteAssignments.AsNoTracking().Where(item => item.TenantId == tenantId);
        if (collectorId.HasValue) query = query.Where(item => item.CollectorId == collectorId.Value);
        if (routeId.HasValue) query = query.Where(item => item.RouteId == routeId.Value);
        if (shiftType.HasValue) query = query.Where(item => item.ShiftType == shiftType.Value);
        if (isActive.HasValue) query = query.Where(item => item.IsActive == isActive.Value);
        if (onDate.HasValue) query = query.Where(item => item.EffectiveFrom <= onDate.Value && (!item.EffectiveTo.HasValue || item.EffectiveTo >= onDate.Value));
        var total = await query.CountAsync(cancellationToken);
        var items = await Project(query)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new CollectorRouteAssignmentPage(items, page, pageSize, total);
    }

    public async Task<CollectorRouteAssignmentItem> CreateAsync(CreateCollectorRouteAssignmentRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (request.EffectiveFrom < new DateOnly(1900, 1, 1)) throw new OperationalOperationException("Enter a valid assignment start date.");
        if (request.EffectiveTo.HasValue && request.EffectiveTo.Value < request.EffectiveFrom)
            throw new OperationalOperationException("Assignment end date must be on or after its start date.");

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var collector = await Db.Collectors.SingleOrDefaultAsync(item => item.Id == request.CollectorId && item.TenantId == tenantId && item.IsActive, cancellationToken);
        if (collector is null) throw new OperationalOperationException("Choose an active collector from this dairy.");
        var route = await Db.CollectionRoutes.SingleOrDefaultAsync(item => item.Id == request.RouteId && item.TenantId == tenantId && item.IsActive, cancellationToken);
        if (route is null) throw new OperationalOperationException("Choose an active route from this dairy.");
        if (await HasOverlapAsync(tenantId, request.CollectorId, request.ShiftType, request.EffectiveFrom, request.EffectiveTo, null, cancellationToken))
            throw new OperationalOperationException("This collector already has an assignment during these dates for the selected shift.", isConflict: true);

        var assignment = new CollectorRouteAssignment
        {
            TenantId = tenantId,
            CollectorId = collector.Id,
            RouteId = route.Id,
            ShiftType = request.ShiftType,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };
        Db.CollectorRouteAssignments.Add(assignment);
        AddAudit(tenantId, "CollectorRouteAssignment", assignment.Id, "AssignmentCreated", actor,
            $"Collector {collector.CollectorCode}; route {route.RouteCode}; {request.ShiftType}");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await Project(Db.CollectorRouteAssignments.AsNoTracking().Where(item => item.Id == assignment.Id)).SingleAsync(cancellationToken));
    }

    public async Task<bool> EndAsync(Guid id, EndCollectorRouteAssignmentRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var assignment = await Db.CollectorRouteAssignments.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (assignment is null) return false;
        if (!assignment.IsActive) return true;
        if (request.EffectiveTo < assignment.EffectiveFrom)
            throw new OperationalOperationException("End date must be on or after the assignment start date.");
        if (request.EffectiveTo > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new OperationalOperationException("An assignment can be ended only today or in the past.");
        if (assignment.EffectiveTo.HasValue && request.EffectiveTo > assignment.EffectiveTo.Value)
            throw new OperationalOperationException("End date cannot be later than the assignment's existing end date.");
        assignment.EffectiveTo = request.EffectiveTo;
        assignment.IsActive = false;
        assignment.EndedAt = DateTimeOffset.UtcNow;
        assignment.EndedBy = actor;
        AddAudit(tenantId, "CollectorRouteAssignment", id, "AssignmentEnded", actor, $"Effective through {request.EffectiveTo:yyyy-MM-dd}");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<CollectorRouteAssignmentItem>> ForCollectorAsync(Guid collectorId, bool includeHistory, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var query = Db.CollectorRouteAssignments.AsNoTracking().Where(item => item.TenantId == tenantId && item.CollectorId == collectorId);
        if (!includeHistory)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            query = query.Where(item => item.IsActive && item.EffectiveFrom <= today && (!item.EffectiveTo.HasValue || item.EffectiveTo >= today));
        }
        return await Project(query).ToListAsync(cancellationToken);
    }

    private Task<bool> HasOverlapAsync(Guid tenantId, Guid collectorId, ShiftType shift, DateOnly from, DateOnly? to, Guid? exceptId, CancellationToken cancellationToken) =>
        Db.CollectorRouteAssignments.AnyAsync(item => item.TenantId == tenantId && item.CollectorId == collectorId && item.ShiftType == shift
            && item.IsActive && (!exceptId.HasValue || item.Id != exceptId.Value)
            && (!to.HasValue || item.EffectiveFrom <= to.Value)
            && (!item.EffectiveTo.HasValue || item.EffectiveTo.Value >= from), cancellationToken);

    private IQueryable<CollectorRouteAssignmentItem> Project(IQueryable<CollectorRouteAssignment> query) =>
        query.Join(Db.Collectors.AsNoTracking(), assignment => new { assignment.CollectorId, assignment.TenantId }, collector => new { CollectorId = collector.Id, collector.TenantId },
                (assignment, collector) => new { assignment, collector })
            .Join(Db.CollectionRoutes.AsNoTracking(), row => new { row.assignment.RouteId, row.assignment.TenantId }, route => new { RouteId = route.Id, route.TenantId },
                (row, route) => new { row.assignment, row.collector, route })
            .OrderByDescending(row => row.assignment.EffectiveFrom).ThenBy(row => row.assignment.ShiftType)
            .Select(row => new CollectorRouteAssignmentItem(row.assignment.Id, row.collector.Id, row.collector.CollectorCode,
                    row.collector.FullName, row.route.Id, row.route.RouteCode, row.route.RouteName, row.assignment.ShiftType,
                    row.assignment.EffectiveFrom, row.assignment.EffectiveTo, row.assignment.IsActive,
                    row.assignment.CreatedAt, row.assignment.CreatedBy));
}
