using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Farmers;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class CollectorService : TenantOperationsServiceBase, ICollectorService
{
    private readonly UserManager<ApplicationUser> users;
    private readonly TenantCodeGenerator codes;

    public CollectorService(ApplicationDbContext db, ITenantContext tenantContext, UserManager<ApplicationUser> users)
        : base(db, tenantContext)
    {
        this.users = users;
        codes = new TenantCodeGenerator(db);
    }

    public async Task<CollectorDashboardSummary> DashboardAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var query = Db.Collectors.AsNoTracking().Where(item => item.TenantId == tenantId);
        var total = await query.CountAsync(cancellationToken);
        var active = await query.CountAsync(item => item.IsActive, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentAssignments = await Db.CollectorRouteAssignments.CountAsync(item => item.TenantId == tenantId
            && item.IsActive && item.EffectiveFrom <= today && (!item.EffectiveTo.HasValue || item.EffectiveTo >= today), cancellationToken);
        return new CollectorDashboardSummary(total, active, total - active, currentAssignments);
    }

    public async Task<CollectorPage> SearchAsync(string? search, bool? isActive, string? village, Guid? routeId, string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.Collectors.AsNoTracking().Where(item => item.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var normalizedPhone = IndianMobileNumber.TryNormalize(term, out var normalized) ? normalized : null;
            query = query.Where(item => item.CollectorCode.Contains(term) || item.FullName.Contains(term)
                || item.MobileNumber.Contains(term) || (normalizedPhone != null && item.MobileNumber.Contains(normalizedPhone)));
        }
        if (!string.IsNullOrWhiteSpace(village)) query = query.Where(item => item.Village == village.Trim());
        if (isActive.HasValue) query = query.Where(item => item.IsActive == isActive.Value);
        if (routeId.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            query = query.Where(item => Db.CollectorRouteAssignments.Any(assignment => assignment.TenantId == tenantId
                && assignment.CollectorId == item.Id && assignment.RouteId == routeId.Value && assignment.IsActive
                && assignment.EffectiveFrom <= today && (!assignment.EffectiveTo.HasValue || assignment.EffectiveTo >= today)));
        }

        var total = await query.CountAsync(cancellationToken);
        query = ApplySort(query, sortBy, descending);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await query.Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        var assignmentMap = await GetAssignmentMapAsync(tenantId, rows.Select(item => item.Id).ToArray(), includeHistory: false, cancellationToken);
        var items = rows.Select(item => ToListItem(item, assignmentMap.GetValueOrDefault(item.Id) ?? [])).ToArray();
        return new CollectorPage(items, page, pageSize, total);
    }

    public async Task<CollectorDetails?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var collector = await Db.Collectors.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        return collector is null ? null : await ToDetailsAsync(collector, tenantId, cancellationToken);
    }

    public async Task<CollectorDetails> CreateAsync(CreateCollectorRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actorId = RequireUserId();
        ValidateJoiningDate(request.JoiningDate);
        var mobile = NormalizeRequiredMobile(request.MobileNumber);
        var alternate = NormalizeOptionalMobile(request.AlternateMobileNumber);
        if (await ActiveMobileExistsAsync(tenantId, mobile, null, cancellationToken))
            throw new OperationalOperationException("An active collector with this mobile number already exists in this dairy.", isConflict: true);
        var linkedUserId = await ValidateLinkedUserAsync(request.ApplicationUserId, tenantId, null, cancellationToken);

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var collector = new Collector
        {
            TenantId = tenantId,
            CollectorCode = await codes.NextAsync(tenantId, "Collector", "COL", cancellationToken),
            ApplicationUserId = linkedUserId,
            FullName = request.FullName.Trim(),
            FatherName = CleanOptional(request.FatherName),
            MobileNumber = mobile,
            AlternateMobileNumber = alternate,
            Address = CleanOptional(request.Address),
            Village = CleanOptional(request.Village),
            District = CleanOptional(request.District),
            State = CleanOptional(request.State),
            Pincode = CleanOptional(request.Pincode),
            JoiningDate = request.JoiningDate,
            EmploymentType = request.EmploymentType,
            IsActive = true,
            Remarks = CleanOptional(request.Remarks),
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = actorId
        };
        Db.Collectors.Add(collector);
        AddAudit(tenantId, "Collector", collector.Id, "CollectorCreated", actorId);
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsLinkedUserIndexViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new OperationalOperationException("This login account is already linked to another collector.", isConflict: true);
        }
        catch (DbUpdateException exception) when (IsActiveMobileIndexViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new OperationalOperationException("An active collector with this mobile number already exists in this dairy.", isConflict: true);
        }
        return (await GetAsync(collector.Id, cancellationToken))!;
    }

    public async Task<CollectorDetails?> UpdateAsync(Guid id, UpdateCollectorRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actorId = RequireUserId();
        var collector = await Db.Collectors.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (collector is null) return null;
        ValidateJoiningDate(request.JoiningDate);
        var linkedUserId = await ValidateLinkedUserAsync(request.ApplicationUserId, tenantId, id, cancellationToken);
        var mobile = NormalizeRequiredMobile(request.MobileNumber);
        if (collector.IsActive && await ActiveMobileExistsAsync(tenantId, mobile, id, cancellationToken))
            throw new OperationalOperationException("An active collector with this mobile number already exists in this dairy.", isConflict: true);

        collector.ApplicationUserId = linkedUserId;
        collector.FullName = request.FullName.Trim();
        collector.FatherName = CleanOptional(request.FatherName);
        collector.MobileNumber = mobile;
        collector.AlternateMobileNumber = NormalizeOptionalMobile(request.AlternateMobileNumber);
        collector.Address = CleanOptional(request.Address);
        collector.Village = CleanOptional(request.Village);
        collector.District = CleanOptional(request.District);
        collector.State = CleanOptional(request.State);
        collector.Pincode = CleanOptional(request.Pincode);
        collector.JoiningDate = request.JoiningDate;
        collector.EmploymentType = request.EmploymentType;
        collector.Remarks = CleanOptional(request.Remarks);
        collector.UpdatedAt = DateTimeOffset.UtcNow;
        collector.UpdatedBy = actorId;
        AddAudit(tenantId, "Collector", collector.Id, "CollectorUpdated", actorId);
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsLinkedUserIndexViolation(exception))
        {
            throw new OperationalOperationException("This login account is already linked to another collector.", isConflict: true);
        }
        catch (DbUpdateException exception) when (IsActiveMobileIndexViolation(exception))
        {
            throw new OperationalOperationException("An active collector with this mobile number already exists in this dairy.", isConflict: true);
        }
        return await ToDetailsAsync(collector, tenantId, cancellationToken);
    }

    public async Task<bool> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actorId = RequireUserId();
        var collector = await Db.Collectors.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (collector is null) return false;
        if (collector.IsActive == isActive) return true;
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (isActive && await ActiveMobileExistsAsync(tenantId, collector.MobileNumber, id, cancellationToken))
            throw new OperationalOperationException("Another active collector in this dairy already uses this mobile number.", isConflict: true);
        collector.IsActive = isActive;
        collector.UpdatedAt = DateTimeOffset.UtcNow;
        collector.UpdatedBy = actorId;
        if (!isActive)
        {
            var now = DateTimeOffset.UtcNow;
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            var openAssignments = await Db.CollectorRouteAssignments.Where(item => item.TenantId == tenantId && item.CollectorId == id && item.IsActive).ToListAsync(cancellationToken);
            foreach (var assignment in openAssignments)
            {
                assignment.IsActive = false;
                assignment.EffectiveTo = assignment.EffectiveFrom > today ? assignment.EffectiveFrom.AddDays(-1) : today;
                assignment.EndedAt = now;
                assignment.EndedBy = actorId;
                AddAudit(tenantId, "CollectorRouteAssignment", assignment.Id, "AssignmentEnded", actorId, "Collector deactivated");
            }
        }
        AddAudit(tenantId, "Collector", collector.Id, isActive ? "CollectorActivated" : "CollectorDeactivated", actorId);
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (isActive && IsActiveMobileIndexViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new OperationalOperationException("Another active collector in this dairy already uses this mobile number.", isConflict: true);
        }
        return true;
    }

    public async Task<CollectorDetails?> GetCurrentCollectorAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        var collector = await Db.Collectors.AsNoTracking().SingleOrDefaultAsync(item => item.TenantId == tenantId
            && item.ApplicationUserId == userId && item.IsActive, cancellationToken);
        return collector is null ? null : await ToDetailsAsync(collector, tenantId, cancellationToken);
    }

    public async Task<IReadOnlyList<CollectorRouteSummary>> GetCurrentCollectorRoutesAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        var collectorId = await Db.Collectors.AsNoTracking().Where(item => item.TenantId == tenantId
                && item.ApplicationUserId == userId && item.IsActive)
            .Select(item => (Guid?)item.Id).SingleOrDefaultAsync(cancellationToken);
        if (!collectorId.HasValue) return [];
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return await GetAssignmentSummariesAsync(tenantId, [collectorId.Value], currentOnly: true, today, cancellationToken);
    }

    private async Task<string?> ValidateLinkedUserAsync(string? applicationUserId, Guid tenantId, Guid? collectorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationUserId)) return null;
        var userId = applicationUserId.Trim();
        var user = await users.FindByIdAsync(userId);
        if (user is null || user.TenantId != tenantId || !user.IsActive)
            throw new OperationalOperationException("Choose an active Collector login from this dairy.");
        if (!await users.IsInRoleAsync(user, DairyRoles.Collector))
            throw new OperationalOperationException("The linked account must have the Collector role.");
        if (await Db.Collectors.AnyAsync(item => item.TenantId == tenantId && item.ApplicationUserId == userId
            && (!collectorId.HasValue || item.Id != collectorId.Value), cancellationToken))
            throw new OperationalOperationException("This login account is already linked to another collector.", isConflict: true);
        return userId;
    }

    private async Task<CollectorDetails> ToDetailsAsync(Collector collector, Guid tenantId, CancellationToken cancellationToken)
    {
        var assignments = await GetAssignmentSummariesAsync(tenantId, [collector.Id], currentOnly: false, null, cancellationToken);
        var history = await GetHistoryAsync(tenantId, "Collector", collector.Id, cancellationToken);
        return new CollectorDetails(collector.Id, collector.CollectorCode, collector.ApplicationUserId, collector.FullName,
            collector.FatherName, collector.MobileNumber, collector.AlternateMobileNumber, collector.Address,
            collector.Village, collector.District, collector.State, collector.Pincode, collector.JoiningDate,
            collector.EmploymentType, collector.IsActive, collector.Remarks, collector.CreatedAt, collector.CreatedBy,
            collector.UpdatedAt, collector.UpdatedBy, assignments, history);
    }

    private async Task<Dictionary<Guid, List<CollectorRouteSummary>>> GetAssignmentMapAsync(Guid tenantId, Guid[] collectorIds, bool includeHistory, CancellationToken cancellationToken)
    {
        if (collectorIds.Length == 0) return [];
        var summaries = await GetAssignmentSummariesAsync(tenantId, collectorIds, !includeHistory,
            includeHistory ? null : DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
        return summaries.GroupBy(item => item.CollectorId).ToDictionary(group => group.Key, group => group.ToList());
    }

    private async Task<List<CollectorRouteSummary>> GetAssignmentSummariesAsync(Guid tenantId, Guid[] collectorIds, bool currentOnly, DateOnly? today, CancellationToken cancellationToken)
    {
        var query = Db.CollectorRouteAssignments.AsNoTracking().Where(item => item.TenantId == tenantId && collectorIds.Contains(item.CollectorId));
        if (currentOnly)
        {
            var date = today!.Value;
            query = query.Where(item => item.IsActive && item.EffectiveFrom <= date && (!item.EffectiveTo.HasValue || item.EffectiveTo >= date));
        }
        var rows = await query.Join(Db.CollectionRoutes.AsNoTracking(), assignment => new { assignment.RouteId, assignment.TenantId }, route => new { RouteId = route.Id, route.TenantId },
                (assignment, route) => new { assignment, route })
            .OrderBy(row => row.assignment.EffectiveFrom).ThenBy(row => row.assignment.ShiftType)
            .Select(row => new CollectorRouteSummary(row.assignment.CollectorId, row.assignment.Id, row.route.Id, row.route.RouteCode, row.route.RouteName,
                row.assignment.ShiftType, row.assignment.EffectiveFrom, row.assignment.EffectiveTo, row.assignment.IsActive, Array.Empty<RouteVillageItem>()))
            .ToListAsync(cancellationToken);
        var routeIds = rows.Select(item => item.RouteId).Distinct().ToArray();
        if (routeIds.Length == 0) return rows;
        var stopRows = await Db.RouteVillages.AsNoTracking().Where(link => link.TenantId == tenantId && link.IsActive && routeIds.Contains(link.RouteId))
            .Join(Db.Villages.AsNoTracking().Where(village => village.IsActive), link => new { link.VillageId, link.TenantId }, village => new { VillageId = village.Id, village.TenantId },
                (link, village) => new { link.RouteId, link.StopOrder, Item = new RouteVillageItem(village.Id, village.VillageName, village.District, village.State, link.StopOrder, true) })
            .OrderBy(item => item.StopOrder).ToListAsync(cancellationToken);
        var stopsByRoute = stopRows.GroupBy(item => item.RouteId).ToDictionary(group => group.Key, group => (IReadOnlyList<RouteVillageItem>)group.Select(item => item.Item).ToArray());
        return rows.Select(item => item with { Villages = stopsByRoute.GetValueOrDefault(item.RouteId) ?? Array.Empty<RouteVillageItem>() }).ToList();
    }

    private static IQueryable<Collector> ApplySort(IQueryable<Collector> query, string? sortBy, bool descending) =>
        (sortBy?.Trim().ToLowerInvariant(), descending) switch
        {
            ("code", false) => query.OrderBy(item => item.CollectorCode),
            ("code", true) => query.OrderByDescending(item => item.CollectorCode),
            ("mobile", false) => query.OrderBy(item => item.MobileNumber),
            ("mobile", true) => query.OrderByDescending(item => item.MobileNumber),
            ("village", false) => query.OrderBy(item => item.Village).ThenBy(item => item.FullName),
            ("village", true) => query.OrderByDescending(item => item.Village).ThenBy(item => item.FullName),
            ("joiningdate", false) => query.OrderBy(item => item.JoiningDate).ThenBy(item => item.CollectorCode),
            ("joiningdate", true) => query.OrderByDescending(item => item.JoiningDate).ThenBy(item => item.CollectorCode),
            ("status", false) => query.OrderBy(item => item.IsActive).ThenBy(item => item.FullName),
            ("status", true) => query.OrderByDescending(item => item.IsActive).ThenBy(item => item.FullName),
            ("employmenttype", false) => query.OrderBy(item => item.EmploymentType).ThenBy(item => item.FullName),
            ("employmenttype", true) => query.OrderByDescending(item => item.EmploymentType).ThenBy(item => item.FullName),
            ("name", true) => query.OrderByDescending(item => item.FullName),
            _ => query.OrderBy(item => item.FullName)
        };

    private static CollectorListItem ToListItem(Collector collector, IReadOnlyList<CollectorRouteSummary> routes) =>
        new(collector.Id, collector.CollectorCode, collector.FullName, collector.MobileNumber, collector.Village,
            collector.JoiningDate, collector.EmploymentType, collector.IsActive, routes);

    private static string NormalizeRequiredMobile(string value) => IndianMobileNumber.TryNormalize(value, out var normalized)
        ? normalized
        : throw new OperationalOperationException("Enter a valid Indian mobile number with 10 digits.");

    private static string? NormalizeOptionalMobile(string? value) => string.IsNullOrWhiteSpace(value) ? null : NormalizeRequiredMobile(value);

    private static void ValidateJoiningDate(DateOnly value)
    {
        if (value < new DateOnly(1900, 1, 1)) throw new OperationalOperationException("Enter a valid joining date.");
    }

    private static bool IsLinkedUserIndexViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current.Message.Contains("UX_Collectors_ApplicationUserId", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private Task<bool> ActiveMobileExistsAsync(Guid tenantId, string mobile, Guid? exceptId, CancellationToken cancellationToken) =>
        Db.Collectors.AnyAsync(item => item.TenantId == tenantId && item.IsActive && item.MobileNumber == mobile
            && (!exceptId.HasValue || item.Id != exceptId.Value), cancellationToken);

    private static bool IsActiveMobileIndexViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current.Message.Contains("UX_Collectors_TenantId_MobileNumber_Active", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
