using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

/// <summary>Tenant- and centre-scoped setup operations for Module 11 Phase B.</summary>
public sealed class ChillingCentreService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions, UserManager<ApplicationUser> users)
    : TenantOperationsServiceBase(db, tenantContext), IChillingCentreService
{
    public async Task<ChillingCentrePage> SearchCentresAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.ChillingCentres.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!TenantContext.IsOwner)
        {
            await RequireCentreViewerAsync(tenant, ct);
            var userId = RequireUserId();
            query = query.Where(c => Db.ChillingCentreUserAssignments.Any(a => a.TenantId == tenant
                && a.ChillingCentreId == c.Id && a.UserId == userId && a.IsActive));
        }
        if (isActive.HasValue) query = query.Where(x => x.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.CentreCode.Contains(term) || x.CentreName.Contains(term)
                || (x.District != null && x.District.Contains(term)) || (x.Village != null && x.Village.Contains(term)));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.CentreName).ThenBy(x => x.CentreCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new ChillingCentreListItem(x.Id, x.CentreCode, x.CentreName, x.District, x.State, x.IsActive,
                Db.ChillingCentreUserAssignments.Where(a => a.TenantId == tenant && a.ChillingCentreId == x.Id
                        && a.AssignmentType == ChillingCentreAssignmentType.Manager && a.IsActive)
                    .Join(Db.Users, a => new { Id = a.UserId, a.TenantId }, u => new { u.Id, TenantId = u.TenantMembershipKey },
                        (a, u) => u.FullName).FirstOrDefault(),
                Db.MilkStorageTanks.Count(t => t.TenantId == tenant && t.ChillingCentreId == x.Id && t.IsActive)))
            .ToListAsync(ct);
        return new ChillingCentrePage(items, page, pageSize, total);
    }

    public async Task<ChillingCentreDetails?> GetCentreAsync(Guid id, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var centre = await Db.ChillingCentres.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct);
        if (centre is null) return null;
        await EnsureCentreAccessAsync(tenant, id, ct);
        return await BuildDetailsAsync(centre, tenant, ct);
    }

    public async Task<ChillingCentreDetails> CreateCentreAsync(CreateChillingCentreRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireManageCentresAsync(tenant, ct);
        ValidateLocation(request.Latitude, request.Longitude);
        var code = NormalizeCode(request.CentreCode, "Centre code");
        var name = RequiredText(request.CentreName, 160, "Centre name");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await Db.ChillingCentres.AnyAsync(x => x.TenantId == tenant && x.CentreCode == code, ct))
            throw new OperationalOperationException("That centre code is already used in this dairy.", isConflict: true);
        var centre = new ChillingCentre
        {
            TenantId = tenant, CentreCode = code, CentreName = name,
            Address = Clean(request.Address), Village = Clean(request.Village), District = Clean(request.District),
            State = Clean(request.State), Latitude = request.Latitude, Longitude = request.Longitude,
            ContactNumber = Clean(request.ContactNumber), CreatedBy = actor
        };
        Touch(centre);
        Db.ChillingCentres.Add(centre);
        AddAudit(tenant, "ChillingCentre", centre.Id, "CentreCreated", actor, $"Centre {code} — {name}.");
        if (TenantContext.IsManager)
        {
            var assignment = NewAssignment(tenant, centre.Id, actor, ChillingCentreAssignmentType.Manager, actor);
            Db.ChillingCentreUserAssignments.Add(assignment);
            Touch(assignment);
            AddAudit(tenant, "ChillingCentreUserAssignment", assignment.Id, "CentreManagerAssigned", actor,
                $"Manager {actor} assigned as the creator of centre {code}.");
        }
        await SaveWithConflictTranslationAsync(ct);
        await tx.CommitAsync(ct);
        return (await GetCentreAsync(centre.Id, ct))!;
    }

    public async Task<ChillingCentreDetails?> UpdateCentreAsync(Guid id, UpdateChillingCentreRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await EnsureCanManageCentreAsync(tenant, id, TenantMilkCollectionPermission.ChillingCentresManage, ct);
        ValidateLocation(request.Latitude, request.Longitude);
        var centre = await Db.ChillingCentres.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct);
        if (centre is null) return null;
        CheckVersion(request.ExpectedRowVersion, centre.RowVersion);
        if (!request.IsActive && centre.IsActive)
            AddAudit(tenant, "ChillingCentre", id, "CentreDeactivated", actor, "Centre deactivated; its history is retained.");
        else if (request.IsActive && !centre.IsActive)
            AddAudit(tenant, "ChillingCentre", id, "CentreReactivated", actor, "Centre reactivated.");
        centre.CentreName = RequiredText(request.CentreName, 160, "Centre name");
        centre.Address = Clean(request.Address); centre.Village = Clean(request.Village);
        centre.District = Clean(request.District); centre.State = Clean(request.State);
        centre.Latitude = request.Latitude; centre.Longitude = request.Longitude;
        centre.ContactNumber = Clean(request.ContactNumber); centre.IsActive = request.IsActive;
        centre.UpdatedAtUtc = DateTimeOffset.UtcNow; centre.UpdatedBy = actor;
        Touch(centre);
        AddAudit(tenant, "ChillingCentre", id, "CentreUpdated", actor,
            $"Name={centre.CentreName}; active={centre.IsActive}; location={centre.Village}/{centre.District}/{centre.State}.");
        await Db.SaveChangesAsync(ct);
        return await BuildDetailsAsync(centre, tenant, ct);
    }

    public async Task<IReadOnlyList<ChillingCentreStaffDetails>> GetAssignableUsersAsync(Guid centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await EnsureCanManageCentreAsync(tenant, centreId, TenantMilkCollectionPermission.ChillingStaffManage, ct);
        var rows = await Db.Users.Where(x => x.TenantId == tenant && x.IsActive).OrderBy(x => x.FullName).ToListAsync(ct);
        var assignments = await Db.ChillingCentreUserAssignments.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.ChillingCentreId == centreId)
            .OrderByDescending(x => x.AssignedAtUtc).ToListAsync(ct);
        var output = new List<ChillingCentreStaffDetails>();
        foreach (var row in rows)
        {
            foreach (var type in new[] { ChillingCentreAssignmentType.Manager, ChillingCentreAssignmentType.Operator })
            {
                if (type == ChillingCentreAssignmentType.Manager && !await users.IsInRoleAsync(row, DairyRoles.Manager)) continue;
                if (type == ChillingCentreAssignmentType.Operator && !await users.IsInRoleAsync(row, DairyRoles.ChillingCentreOperator)) continue;
                var assignment = assignments.FirstOrDefault(x => x.UserId == row.Id && x.AssignmentType == type);
                if (assignment is null)
                    output.Add(new ChillingCentreStaffDetails(Guid.Empty, row.Id, row.FullName, row.Email ?? "", type,
                        false, DateTimeOffset.MinValue, "", null, null, ""));
                else
                    output.Add(ToStaffDetails(assignment, row.FullName, row.Email ?? ""));
            }
        }
        return output;
    }

    public async Task<ChillingCentreStaffDetails> AssignStaffAsync(Guid centreId, AssignChillingCentreStaffRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await EnsureCanManageCentreAsync(tenant, centreId, TenantMilkCollectionPermission.ChillingStaffManage, ct);
        if (!Enum.IsDefined(request.AssignmentType)) throw new OperationalOperationException("Choose a valid centre assignment type.");
        var centre = await Db.ChillingCentres.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == centreId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active centre in this dairy.");
        var user = await Db.Users.SingleOrDefaultAsync(x => x.Id == request.UserId && x.TenantId == tenant && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active user from this dairy.");
        if (request.AssignmentType == ChillingCentreAssignmentType.Manager
            ? !await users.IsInRoleAsync(user, DairyRoles.Manager)
            : !await users.IsInRoleAsync(user, DairyRoles.ChillingCentreOperator))
            throw new OperationalOperationException(request.AssignmentType == ChillingCentreAssignmentType.Manager
                ? "The selected user must have the Manager role." : "The selected user must have the Chilling Centre Operator role.");

        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (request.AssignmentType == ChillingCentreAssignmentType.Manager)
        {
            var existingManagers = await Db.ChillingCentreUserAssignments.Where(x => x.TenantId == tenant
                && x.ChillingCentreId == centreId && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive).ToListAsync(ct);
            foreach (var previous in existingManagers.Where(x => x.UserId != user.Id))
            {
                previous.IsActive = false; previous.RevokedAtUtc = DateTimeOffset.UtcNow; previous.RevokedBy = actor;
                Touch(previous);
                AddAudit(tenant, "ChillingCentreUserAssignment", previous.Id, "CentreManagerReassigned", actor,
                    $"Previous manager {previous.UserId} replaced by {user.Id}.");
            }
        }
        var assignment = await Db.ChillingCentreUserAssignments.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.ChillingCentreId == centreId && x.UserId == user.Id && x.AssignmentType == request.AssignmentType, ct);
        if (assignment is null)
        {
            assignment = NewAssignment(tenant, centre.Id, user.Id, request.AssignmentType, actor);
            Touch(assignment); Db.ChillingCentreUserAssignments.Add(assignment);
        }
        else
        {
            assignment.IsActive = true; assignment.AssignedAtUtc = DateTimeOffset.UtcNow;
            assignment.AssignedBy = actor; assignment.RevokedAtUtc = null; assignment.RevokedBy = null;
            Touch(assignment);
        }
        AddAudit(tenant, "ChillingCentreUserAssignment", assignment.Id, "CentreStaffAssigned", actor,
            $"User {user.Id}; assignment={request.AssignmentType}; centre={centre.CentreCode}.");
        await SaveWithConflictTranslationAsync(ct);
        await tx.CommitAsync(ct);
        return ToStaffDetails(assignment, user.FullName, user.Email ?? "");
    }

    public async Task<bool> RevokeStaffAsync(Guid centreId, Guid assignmentId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await EnsureCanManageCentreAsync(tenant, centreId, TenantMilkCollectionPermission.ChillingStaffManage, ct);
        var assignment = await Db.ChillingCentreUserAssignments.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.ChillingCentreId == centreId && x.Id == assignmentId, ct);
        if (assignment is null) return false;
        if (!assignment.IsActive) return true;
        assignment.IsActive = false; assignment.RevokedAtUtc = DateTimeOffset.UtcNow; assignment.RevokedBy = actor;
        Touch(assignment);
        AddAudit(tenant, "ChillingCentreUserAssignment", assignmentId, "CentreStaffRevoked", actor,
            $"User {assignment.UserId}; assignment={assignment.AssignmentType}.");
        await Db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<MilkStorageTankDetails>> GetTanksAsync(Guid centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await EnsureCentreAccessAsync(tenant, centreId, ct);
        var query = Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.ChillingCentreId == centreId)
            .OrderBy(x => x.TankCode);
        return await ProjectTanks(query).ToListAsync(ct);
    }

    public async Task<MilkStorageTankDetails> CreateTankAsync(Guid centreId, CreateMilkStorageTankRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await EnsureCanManageCentreAsync(tenant, centreId, TenantMilkCollectionPermission.ChillingTanksManage, ct);
        ValidateTankPolicy(request.CompatibilityPolicy);
        var code = NormalizeCode(request.TankCode, "Tank code");
        var name = RequiredText(request.TankName, 120, "Tank name");
        if (request.CapacityLitres <= 0) throw new OperationalOperationException("Tank capacity must be greater than zero.");
        var centre = await Db.ChillingCentres.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == centreId && x.IsActive, ct)
            ?? throw new OperationalOperationException("New tanks can be added only to an active centre.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await Db.MilkStorageTanks.AnyAsync(x => x.TenantId == tenant && x.ChillingCentreId == centreId && x.TankCode == code, ct))
            throw new OperationalOperationException("That tank code is already used at this centre.", isConflict: true);
        var tank = new MilkStorageTank
        {
            TenantId = tenant, ChillingCentreId = centre.Id, TankCode = code, TankName = name,
            CapacityLitres = request.CapacityLitres, CompatibilityPolicy = request.CompatibilityPolicy, CreatedBy = actor
        };
        Touch(tank); Db.MilkStorageTanks.Add(tank);
        AddAudit(tenant, "MilkStorageTank", tank.Id, "TankCreated", actor,
            $"Centre {centre.CentreCode}; tank {code}; capacity {tank.CapacityLitres:0.000} L; policy {tank.CompatibilityPolicy}.");
        await SaveWithConflictTranslationAsync(ct);
        await tx.CommitAsync(ct);
        return (await ProjectTanks(Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == tank.Id)).SingleAsync(ct));
    }

    public async Task<MilkStorageTankDetails?> UpdateTankAsync(Guid centreId, Guid tankId, UpdateMilkStorageTankRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await EnsureCanManageCentreAsync(tenant, centreId, TenantMilkCollectionPermission.ChillingTanksManage, ct);
        ValidateTankPolicy(request.CompatibilityPolicy);
        if (request.CapacityLitres <= 0) throw new OperationalOperationException("Tank capacity must be greater than zero.");
        var tank = await Db.MilkStorageTanks.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.ChillingCentreId == centreId && x.Id == tankId, ct);
        if (tank is null) return null;
        CheckVersion(request.ExpectedRowVersion, tank.RowVersion);
        var balance = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.TankId == tankId
                && x.LocationType == MilkStockLocationType.Tank)
            .SumAsync(x => (decimal?)(x.QuantityInLitres - x.QuantityOutLitres), ct) ?? 0m;
        if (request.CapacityLitres < balance)
            throw new OperationalOperationException($"Capacity cannot be reduced below the current {balance:0.000} L stock.");
        if (!request.IsActive && balance > 0)
            throw new OperationalOperationException("Empty the tank before deactivating it.");
        if (request.IsUnderMaintenance != tank.IsUnderMaintenance)
            throw new OperationalOperationException("Use the tank maintenance workflow to lock or reopen this tank.");
        var oldPolicy = tank.CompatibilityPolicy;
        if (oldPolicy != request.CompatibilityPolicy && balance > 0)
            throw new OperationalOperationException("A tank policy can change only when the tank is empty. Move or reconcile its stock first.");
        if (oldPolicy != request.CompatibilityPolicy)
            AddAudit(tenant, "MilkStorageTank", tank.Id, "TankCompatibilityPolicyApproved", actor,
                $"Approved empty-tank policy change {oldPolicy} -> {request.CompatibilityPolicy}.");
        tank.TankName = RequiredText(request.TankName, 120, "Tank name");
        tank.CapacityLitres = request.CapacityLitres; tank.CompatibilityPolicy = request.CompatibilityPolicy;
        tank.IsActive = request.IsActive; tank.IsUnderMaintenance = request.IsUnderMaintenance;
        tank.UpdatedAtUtc = DateTimeOffset.UtcNow; tank.UpdatedBy = actor;
        Touch(tank);
        AddAudit(tenant, "MilkStorageTank", tank.Id, "TankUpdated", actor,
            $"Name={tank.TankName}; capacity={tank.CapacityLitres:0.000} L; policy={tank.CompatibilityPolicy}; active={tank.IsActive}; maintenance={tank.IsUnderMaintenance}.");
        await Db.SaveChangesAsync(ct);
        return await ProjectTanks(Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == tank.Id)).SingleAsync(ct);
    }

    private async Task<ChillingCentreDetails> BuildDetailsAsync(ChillingCentre centre, Guid tenant, CancellationToken ct)
    {
        var staffRows = await (from assignment in Db.ChillingCentreUserAssignments.AsNoTracking()
            join user in Db.Users.AsNoTracking() on new { Id = assignment.UserId, assignment.TenantId }
                equals new { user.Id, TenantId = user.TenantMembershipKey }
            where assignment.TenantId == tenant && assignment.ChillingCentreId == centre.Id
            orderby assignment.AssignmentType, user.FullName
            select new { Assignment = assignment, user.FullName, Email = user.Email ?? "" }).ToListAsync(ct);
        var tankQuery = Db.MilkStorageTanks.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.ChillingCentreId == centre.Id).OrderBy(x => x.TankCode);
        var tanks = await ProjectTanks(tankQuery).ToListAsync(ct);
        var history = await GetHistoryAsync(tenant, "ChillingCentre", centre.Id, ct);
        return new ChillingCentreDetails(centre.Id, centre.CentreCode, centre.CentreName, centre.Address, centre.Village,
            centre.District, centre.State, centre.Latitude, centre.Longitude, centre.ContactNumber, centre.IsActive,
            centre.CreatedAtUtc, centre.CreatedBy, centre.UpdatedAtUtc, centre.UpdatedBy,
            Convert.ToBase64String(centre.RowVersion), staffRows.Select(x => ToStaffDetails(x.Assignment, x.FullName, x.Email)).ToArray(), tanks, history);
    }

    private IQueryable<MilkStorageTankDetails> ProjectTanks(IQueryable<MilkStorageTank> query) =>
        from tank in query
        join centre in Db.ChillingCentres.AsNoTracking() on new { tank.ChillingCentreId, tank.TenantId }
            equals new { ChillingCentreId = centre.Id, centre.TenantId }
        select new MilkStorageTankDetails(tank.Id, tank.ChillingCentreId, centre.CentreCode, tank.TankCode, tank.TankName,
            tank.CapacityLitres, tank.CompatibilityPolicy, tank.IsActive, tank.IsUnderMaintenance,
            tank.CreatedAtUtc, tank.CreatedBy, tank.UpdatedAtUtc, tank.UpdatedBy, Convert.ToBase64String(tank.RowVersion));

    private async Task EnsureCentreAccessAsync(Guid tenant, Guid centreId, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        await RequireCentreViewerAsync(tenant, ct);
        var userId = RequireUserId();
        if (!await Db.ChillingCentreUserAssignments.AnyAsync(x => x.TenantId == tenant && x.ChillingCentreId == centreId
                && x.UserId == userId && x.IsActive, ct))
            throw new UnauthorizedAccessException("You are not assigned to this chilling centre.");
    }

    private async Task EnsureCanManageCentreAsync(Guid tenant, Guid centreId, TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException("An Owner or a Manager with the required chilling-centre permission is required.");
        var userId = RequireUserId();
        var assignment = await Db.ChillingCentreUserAssignments.AnyAsync(x => x.TenantId == tenant
            && x.ChillingCentreId == centreId && x.UserId == userId && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive, ct);
        if (!assignment) throw new UnauthorizedAccessException("Managers can manage only centres where they are the assigned centre manager.");
    }

    private async Task RequireCentreViewerAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        var hasView = await permissions.HasAsync(TenantMilkCollectionPermission.ChillingView, ct);
        var hasCentreManagement = TenantContext.IsManager && await permissions.HasAsync(
            TenantMilkCollectionPermission.ChillingCentresManage, ct);
        var hasTankManagement = TenantContext.IsManager && await permissions.HasAsync(
            TenantMilkCollectionPermission.ChillingTanksManage, ct);
        var hasStaffManagement = TenantContext.IsManager && await permissions.HasAsync(
            TenantMilkCollectionPermission.ChillingStaffManage, ct);
        if (!(TenantContext.IsManager || TenantContext.IsChillingCentreOperator)
            || !(hasView || hasCentreManagement || hasTankManagement || hasStaffManagement))
            throw new UnauthorizedAccessException("An Owner or an assigned chilling-centre user with Chilling.View permission is required.");
    }

    private async Task RequireManageCentresAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.ChillingCentresManage, ct))
            throw new UnauthorizedAccessException("Only the Owner or a Manager with Chilling.CentresManage permission can create centres.");
    }

    private ChillingCentreUserAssignment NewAssignment(Guid tenant, Guid centreId, string userId,
        ChillingCentreAssignmentType type, string actor) => new()
    {
        TenantId = tenant, ChillingCentreId = centreId, UserId = userId,
        AssignmentType = type, AssignedBy = actor, AssignedAtUtc = DateTimeOffset.UtcNow
    };

    private static ChillingCentreStaffDetails ToStaffDetails(ChillingCentreUserAssignment assignment, string name, string email) =>
        new(assignment.Id, assignment.UserId, name, email, assignment.AssignmentType, assignment.IsActive,
            assignment.AssignedAtUtc, assignment.AssignedBy, assignment.RevokedAtUtc, assignment.RevokedBy,
            Convert.ToBase64String(assignment.RowVersion));

    private static void ValidateLocation(decimal? latitude, decimal? longitude)
    {
        if (latitude.HasValue != longitude.HasValue)
            throw new OperationalOperationException("Enter both latitude and longitude, or leave both empty.");
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
            throw new OperationalOperationException("Enter valid latitude and longitude coordinates.");
    }

    private static string NormalizeCode(string value, string label)
    {
        var code = value?.Trim().ToUpperInvariant() ?? "";
        if (code.Length is < 1 or > 24 || code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new OperationalOperationException($"{label} can contain only letters, numbers, hyphens, and underscores.");
        return code;
    }

    private static string RequiredText(string value, int maxLength, string label)
    {
        var result = value?.Trim() ?? "";
        if (result.Length == 0 || result.Length > maxLength) throw new OperationalOperationException($"Enter a valid {label.ToLowerInvariant()}.");
        return result;
    }

    private static void ValidateTankPolicy(MilkTankCompatibilityPolicy policy)
    {
        if (!Enum.IsDefined(policy)) throw new OperationalOperationException("Choose a supported tank milk compatibility policy.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void CheckVersion(string expected, byte[] actual)
    {
        byte[] supplied;
        try { supplied = Convert.FromBase64String(expected); }
        catch (FormatException) { throw new OperationalOperationException("Refresh this record and submit its concurrency token.", isConflict: true); }
        if (supplied.Length != actual.Length || !CryptographicOperations.FixedTimeEquals(supplied, actual))
            throw new OperationalOperationException("This record changed. Refresh it before saving again.", isConflict: true);
    }

    private void Touch(ChillingCentre centre) { if (!Db.Database.IsSqlServer()) centre.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(ChillingCentreUserAssignment assignment) { if (!Db.Database.IsSqlServer()) assignment.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(MilkStorageTank tank) { if (!Db.Database.IsSqlServer()) tank.RowVersion = RandomNumberGenerator.GetBytes(8); }

    private async Task SaveWithConflictTranslationAsync(CancellationToken ct)
    {
        try { await Db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException?.Message.Contains("UX_ChillingCentres_Tenant_Code", StringComparison.OrdinalIgnoreCase) == true
            || e.InnerException?.Message.Contains("UX_MilkStorageTanks_Tenant_Centre_Code", StringComparison.OrdinalIgnoreCase) == true
            || e.InnerException?.Message.Contains("UX_ChillingCentreAssignments_Active", StringComparison.OrdinalIgnoreCase) == true)
        { throw new OperationalOperationException("A centre code, tank code, or active centre staff assignment already exists.", isConflict: true); }
    }
}
