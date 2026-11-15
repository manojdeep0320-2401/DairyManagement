using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Security;

public sealed partial class SecurityComplianceService : ISecurityComplianceService
{
    private readonly ApplicationDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly UserManager<ApplicationUser> _users;
    private readonly RoleManager<ApplicationRole> _roles;
    private readonly IComplianceEvidenceStorage _evidenceStorage;

    public SecurityComplianceService(ApplicationDbContext db, ITenantContext tenant,
        UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles,
        IComplianceEvidenceStorage evidenceStorage)
    {
        _db = db;
        _tenant = tenant;
        _users = users;
        _roles = roles;
        _evidenceStorage = evidenceStorage;
    }

    private Guid RequireTenantId() => _tenant.TenantId is Guid id && !_tenant.IsPlatformAdmin
        ? id : throw new UnauthorizedAccessException("A tenant workspace is required for this operation.");

    private string RequireActorId() => _tenant.UserId
        ?? throw new UnauthorizedAccessException("An authenticated user is required for this operation.");

    private async Task<ApplicationUser> RequireActiveOwnerAsync(Guid tenantId, CancellationToken ct)
    {
        var actorId = RequireActorId();
        var actor = await _users.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actorId
            && x.TenantId == tenantId && x.IsActive, ct);
        if (actor is null || !await _users.IsInRoleAsync(actor, DairyRoles.Owner))
            throw new UnauthorizedAccessException("An active Owner account is required for security administration.");
        return actor;
    }

    private async Task EnsureCatalogAsync(CancellationToken ct)
    {
        var definitions = DefaultPermissionDefinitions();
        var existing = await _db.PermissionDefinitions.Select(x => x.Code).ToListAsync(ct);
        var existingSet = existing.ToHashSet(StringComparer.Ordinal);
        var missing = definitions.Where(x => !existingSet.Contains(x.Code)).ToList();
        if (missing.Count == 0) return;
        _db.PermissionDefinitions.AddRange(missing.Select(x => new PermissionDefinition
        {
            Code = x.Code, ModuleCode = x.ModuleCode, DisplayName = x.DisplayName,
            Description = x.Description, IsSensitive = x.IsSensitive, IsPlatformPermission = x.IsPlatformPermission,
            IsEnabled = true
        }));
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            var seeded = await _db.PermissionDefinitions.Select(x => x.Code).ToListAsync(ct);
            if (definitions.Any(x => !seeded.Contains(x.Code, StringComparer.Ordinal))) throw;
        }
    }

    private static IReadOnlyList<PermissionDefinitionView> DefaultPermissionDefinitions()
    {
        var rows = new List<PermissionDefinitionView>();
        void Add(string module, params (string Code, string Name, bool Sensitive)[] permissions)
        {
            rows.AddRange(permissions.Select(p => new PermissionDefinitionView(p.Code, module, p.Name,
                null, p.Sensitive, false, true)));
        }
        Add("Farmers", ("Farmers.View", "View farmers", false), ("Farmers.Create", "Create farmers", false), ("Farmers.Edit", "Edit farmers", false));
        Add("Collectors", ("Collectors.View", "View collectors", false), ("Collectors.Manage", "Manage collectors", true));
        Add("Routes", ("Routes.View", "View routes", false), ("Routes.Manage", "Manage routes", true));
        Add("MilkCollection", ("MilkCollection.View", "View milk collections", false), ("MilkCollection.Create", "Record milk collections", false),
            ("MilkCollection.Correct", "Correct milk collections", true), ("MilkCollection.Gps.View", "View collection GPS", true));
        Add("RateChart", ("RateChart.Approve", "Approve milk rate charts", true));
        Add("FarmerLedger", ("FarmerLedger.View", "View farmer ledger", true), ("FarmerPayments.Record", "Record farmer payments", true),
            ("FarmerPayments.Approve", "Approve farmer payments", true), ("FarmerPayments.Reverse", "Reverse farmer payments", true));
        Add("Reports", ("Reports.View", "View reports", false), ("Reports.Export", "Export reports", true));
        Add("Advances", ("Advances.View", "View farmer advances", false), ("Advances.Create", "Create farmer advances", true),
            ("Advances.Approve", "Approve farmer advances", true), ("Advances.Disburse", "Disburse farmer advances", true),
            ("Advances.ConfigureRecovery", "Configure recovery", true), ("Advances.RecordRepayment", "Record repayments", true), ("Advances.Reverse", "Reverse advances", true));
        Add("Inventory", ("Inventory.View", "View inventory", false), ("Inventory.Manage", "Manage inventory", true),
            ("Inventory.Adjust", "Adjust stock", true), ("Inventory.ApproveWriteOff", "Approve stock write-offs", true));
        Add("Quality", ("Quality.View", "View quality records", false), ("Quality.Configure", "Configure quality", true),
            ("Quality.StandardsManage", "Manage quality standards", true), ("Quality.StandardsApprove", "Approve quality standards", true),
            ("Quality.RecordTests", "Record quality tests", false), ("Quality.Decide", "Decide quality outcomes", true),
            ("Quality.RetestApprove", "Approve quality retests", true));
        Add("Chilling", ("Chilling.View", "View chilling records", false), ("Chilling.CentresManage", "Manage chilling centres", true),
            ("Chilling.TanksManage", "Manage tanks", true), ("Chilling.StaffManage", "Manage chilling staff", true),
            ("Chilling.ReceiptsManage", "Manage milk receipts", true), ("Chilling.TemperatureRecord", "Record tank temperature", false),
            ("Chilling.MaintenanceManage", "Manage tank maintenance", true), ("Chilling.TransfersApprove", "Approve milk transfers", true));
        Add("Workforce", ("Workforce.View", "View workforce", false), ("Workforce.Manage", "Manage workforce", true),
            ("Workforce.AttendanceCorrect", "Correct attendance", true), ("Workforce.PayrollApprove", "Approve payroll", true));
        Add("Expenses", ("Expenses.View", "View expenses", false), ("Expenses.Manage", "Manage expenses", true), ("Expenses.Approve", "Approve expenses", true));
        Add("BankPayments", ("BankPayments.View", "View bank payments", true), ("BankPayments.Approve", "Approve bank payments", true), ("BankPayments.Reverse", "Reverse bank payments", true));
        Add("Distribution", ("Distribution.View", "View distribution", false), ("Distribution.ApproveDispatch", "Approve dispatch", true),
            ("Distribution.OverrideCredit", "Override customer credit", true));
        Add("Livestock", ("Livestock.View", "View livestock", false), ("Livestock.ConfirmClinicalRecord", "Confirm clinical records", true),
            ("Livestock.ClearWithdrawal", "Clear milk withdrawal", true));
        Add("Subscriptions", ("Subscriptions.Manage", "Manage subscriptions", true), ("Subscriptions.AdjustBilling", "Adjust subscription billing", true));
        Add("Audit", ("Audit.View", "View audit history", true), ("Audit.Export", "Export audit history", true));
        Add("Security", ("Security.View", "View security administration", true), ("Security.ManageRoles", "Manage tenant roles", true),
            ("Security.ManagePermissions", "Manage granular permissions", true), ("Security.ReviewAlerts", "Review security alerts", true));
        Add("Compliance", ("Compliance.View", "View compliance evidence", true), ("Compliance.Manage", "Manage compliance records", true));
        Add("Backups", ("Backups.View", "View backup status", true), ("Backups.Manage", "Manage backup evidence", true));
        Add("Retention", ("Retention.View", "View retention policies", true), ("Retention.Manage", "Manage retention policies", true));

        foreach (var field in typeof(TenantMilkCollectionPermission).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var value = field.GetCustomAttribute<DisplayAttribute>()?.Name;
            var code = value?.Contains('.', StringComparison.Ordinal) == true ? value : LegacyPermissionCode(field.Name);
            if (!rows.Any(x => string.Equals(x.Code, code, StringComparison.Ordinal)))
                rows.Add(new PermissionDefinitionView(code, code.Split('.')[0], value ?? field.Name, null, true, false, true));
        }
        rows.AddRange(new[]
        {
            new PermissionDefinitionView("Platform.Security.Manage", "Platform", "Manage platform security", null, true, true, true),
            new PermissionDefinitionView("Platform.Subscriptions.Adjust", "Platform", "Adjust subscriptions", null, true, true, true),
            new PermissionDefinitionView("Platform.Audit.View", "Platform", "View platform audit", null, true, true, true)
        });
        return rows;
    }

    private static string LegacyPermissionCode(string enumName) => enumName switch
    {
        nameof(TenantMilkCollectionPermission.CorrectCollections) => "MilkCollection.Correct",
        nameof(TenantMilkCollectionPermission.ViewGps) => "MilkCollection.Gps.View",
        nameof(TenantMilkCollectionPermission.ViewFarmerLedger) => "FarmerLedger.View",
        nameof(TenantMilkCollectionPermission.RecordFarmerPayments) => "FarmerPayments.Record",
        _ => "Legacy." + enumName
    };

    private static string LegacyPermissionCode(TenantMilkCollectionPermission permission)
    {
        var field = typeof(TenantMilkCollectionPermission).GetField(permission.ToString());
        var display = field?.GetCustomAttribute<DisplayAttribute>()?.Name;
        return display?.Contains('.', StringComparison.Ordinal) == true ? display : LegacyPermissionCode(permission.ToString());
    }

    public async Task<IReadOnlyList<PermissionDefinitionView>> GetPermissionCatalogAsync(CancellationToken ct)
    {
        await EnsureCatalogAsync(ct);
        var tenantId = _tenant.IsPlatformAdmin ? (Guid?)null : RequireTenantId();
        if (tenantId.HasValue) await RequirePermissionAsync("Security.View", ct);
        return await _db.PermissionDefinitions.AsNoTracking().Where(x => x.IsEnabled)
            .OrderBy(x => x.ModuleCode).ThenBy(x => x.Code)
            .Select(x => new PermissionDefinitionView(x.Code, x.ModuleCode, x.DisplayName, x.Description,
                x.IsSensitive, x.IsPlatformPermission, x.IsEnabled)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantRoleView>> GetTenantRolesAsync(CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        await RequirePermissionAsync("Security.View", ct);
        var custom = await _db.TenantRoles.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DisplayName).ToListAsync(ct);
        var builtInRoles = DairyRoles.All.Where(x => x is not DairyRoles.SuperAdmin and not DairyRoles.FarmerPortal).ToArray();
        var builtIn = new List<TenantRoleView>();
        foreach (var role in builtInRoles)
        {
            var count = await _db.TenantRolePermissions.AsNoTracking().CountAsync(x => x.TenantId == tenantId
                && x.RoleName == role && x.IsGranted, ct);
            builtIn.Add(new TenantRoleView(null, role, role, role, true, true, count));
        }
        var customViews = new List<TenantRoleView>();
        foreach (var role in custom)
        {
            var count = await _db.TenantRolePermissions.AsNoTracking().CountAsync(x => x.TenantId == tenantId
                && x.RoleName == role.IdentityRoleName && x.IsGranted, ct);
            customViews.Add(new TenantRoleView(role.Id, role.Code, role.DisplayName, role.IdentityRoleName,
                false, role.IsActive, count));
        }
        return builtIn.Concat(customViews).OrderBy(x => x.DisplayName).ToArray();
    }

    public async Task<Guid> CreateTenantRoleAsync(CreateTenantRoleCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var code = command.Code.Trim().ToUpperInvariant();
        if (code.Any(x => !char.IsAsciiLetterOrDigit(x) && x != '_' && x != '-'))
            throw new InvalidOperationException("Role code can use letters, numbers, underscore and hyphen only.");
        if (await _db.TenantRoles.AnyAsync(x => x.TenantId == tenantId && x.Code == code, ct))
            throw new InvalidOperationException("That tenant role code already exists.");
        var role = new TenantRole
        {
            TenantId = tenantId, Code = code, DisplayName = command.DisplayName.Trim(),
            Description = command.Description?.Trim(), CreatedByUserId = actor.Id,
            IdentityRoleName = $"TENANT_{tenantId:N}_{Guid.NewGuid():N}", RowVersion = NewVersion()
        };
        await using var transaction = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
        var identityResult = await _roles.CreateAsync(new ApplicationRole { Name = role.IdentityRoleName,
            Description = $"Tenant role {role.Code}: {role.DisplayName}" });
        if (!identityResult.Succeeded)
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            throw new InvalidOperationException("Unable to create Identity role: " + string.Join("; ", identityResult.Errors.Select(x => x.Code)));
        }
        _db.TenantRoles.Add(role);
        AddAudit(tenantId, actor.Id, "Security", "TenantRole", role.Id.ToString("N"), "Created",
            JsonSerializer.Serialize(new { role.Code, role.DisplayName }));
        await _db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return role.Id;
    }

    public async Task DeactivateTenantRoleAsync(Guid roleId, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var role = await _db.TenantRoles.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == roleId, ct)
            ?? throw new KeyNotFoundException("Tenant role was not found.");
        if (!role.IsActive) return;
        role.IsActive = false;
        role.UpdatedAtUtc = DateTimeOffset.UtcNow;
        role.RowVersion = NewVersion();
        AddAudit(tenantId, actor.Id, "Security", "TenantRole", role.Id.ToString("N"), "Deactivated",
            JsonSerializer.Serialize(new { role.Code }));
        await _db.SaveChangesAsync(ct);
    }

    public async Task<Guid> RequestTenantRoleAssignmentAsync(TenantRoleAssignmentCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        if (command.UserId == actor.Id) throw new UnauthorizedAccessException("You cannot change your own role membership.");
        var role = await _db.TenantRoles.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Id == command.TenantRoleId && x.IsActive, ct) ?? throw new KeyNotFoundException("Active tenant role was not found.");
        if (!await _users.Users.AnyAsync(x => x.Id == command.UserId && x.TenantId == tenantId && x.IsActive, ct))
            throw new KeyNotFoundException("An active user from this tenant was not found.");
        return await RequestPermissionChangeAsync(new PermissionChangeCommand("RoleAssignment", role.IdentityRoleName,
            command.UserId, "Security.ManageRoles", command.Assign ? PermissionEffect.Allow : PermissionEffect.Deny,
            "Tenant", null, command.Reason), ct);
    }

    public async Task<Guid> RequestPermissionChangeAsync(PermissionChangeCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        await EnsureCatalogAsync(ct);
        var permission = await _db.PermissionDefinitions.AsNoTracking().SingleOrDefaultAsync(x => x.Code == command.PermissionCode
            && x.IsEnabled && !x.IsPlatformPermission, ct)
            ?? throw new InvalidOperationException("The selected tenant permission is not available.");
        var changeType = command.ChangeType.Trim();
        var roleChange = changeType.Equals("RolePermission", StringComparison.Ordinal);
        var userChange = changeType.Equals("UserOverride", StringComparison.Ordinal);
        var roleAssignment = changeType.Equals("RoleAssignment", StringComparison.Ordinal);
        if (!roleChange && !userChange && !roleAssignment) throw new InvalidOperationException("Choose a role permission, role assignment or user override change.");
        if (roleChange)
        {
            if (string.IsNullOrWhiteSpace(command.RoleName) || command.TargetUserId is not null)
                throw new InvalidOperationException("A role permission change needs a role only.");
            if (command.ScopeType != "Tenant" || command.ScopeId.HasValue)
                throw new InvalidOperationException("Role permission grants are tenant wide. Use a user override for centre or route scope.");
            if (command.RoleName is DairyRoles.SuperAdmin or DairyRoles.FarmerPortal)
                throw new UnauthorizedAccessException("Platform and farmer portal roles cannot receive tenant permissions.");
            var builtInRole = DairyRoles.All.Contains(command.RoleName, StringComparer.Ordinal);
            var tenantRole = await _db.TenantRoles.AnyAsync(x => x.TenantId == tenantId
                && x.IdentityRoleName == command.RoleName && x.IsActive, ct);
            if ((!builtInRole && !tenantRole) || !await _roles.RoleExistsAsync(command.RoleName))
                throw new InvalidOperationException("Choose an active role from this tenant.");
        }
        else if (userChange)
        {
            if (string.IsNullOrWhiteSpace(command.TargetUserId) || command.RoleName is not null)
                throw new InvalidOperationException("A user override needs a target user only.");
            if (command.TargetUserId == actor.Id) throw new UnauthorizedAccessException("You cannot request a permission override for your own account.");
            if (!await _users.Users.AnyAsync(x => x.Id == command.TargetUserId && x.TenantId == tenantId && x.IsActive, ct))
                throw new InvalidOperationException("Choose an active user from this tenant.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(command.RoleName) || string.IsNullOrWhiteSpace(command.TargetUserId)
                || command.ScopeType != "Tenant" || command.ScopeId.HasValue)
                throw new InvalidOperationException("A tenant role assignment needs a tenant role and user.");
            if (command.TargetUserId == actor.Id) throw new UnauthorizedAccessException("You cannot request a role change for your own account.");
            if (!await _db.TenantRoles.AnyAsync(x => x.TenantId == tenantId && x.IdentityRoleName == command.RoleName && x.IsActive, ct))
                throw new InvalidOperationException("Choose an active custom role from this tenant.");
            if (!await _users.Users.AnyAsync(x => x.Id == command.TargetUserId && x.TenantId == tenantId && x.IsActive, ct))
                throw new InvalidOperationException("Choose an active user from this tenant.");
        }
        await ValidateScopeAsync(tenantId, command.ScopeType, command.ScopeId, ct);
        var request = new PermissionChangeRequest
        {
            TenantId = tenantId, ChangeType = changeType, RoleName = command.RoleName?.Trim(),
            TargetUserId = command.TargetUserId?.Trim(), PermissionCode = permission.Code, Effect = command.Effect,
            ScopeType = command.ScopeType, ScopeId = command.ScopeId, Reason = command.Reason.Trim(),
            RequestedByUserId = actor.Id, RowVersion = NewVersion()
        };
        _db.PermissionChangeRequests.Add(request);
        _db.PermissionChangeHistories.Add(new PermissionChangeHistory
        {
            TenantId = tenantId, RequestId = request.Id, Action = "Requested", ActorUserId = actor.Id,
            Reason = request.Reason
        });
        AddAudit(tenantId, actor.Id, "Security", "PermissionChange", request.Id.ToString("N"), "Requested",
            JsonSerializer.Serialize(new { request.PermissionCode, request.ChangeType }));
        await _db.SaveChangesAsync(ct);
        return request.Id;
    }

    public async Task<IReadOnlyList<PermissionChangeView>> GetPermissionChangesAsync(bool pendingOnly, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        await RequirePermissionAsync("Security.ManagePermissions", ct);
        var query = _db.PermissionChangeRequests.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (pendingOnly) query = query.Where(x => x.State == PermissionChangeState.Pending);
        return await query.OrderByDescending(x => x.RequestedAtUtc).Take(500)
            .Select(x => new PermissionChangeView(x.Id, x.ChangeType, x.RoleName, x.TargetUserId, x.PermissionCode,
                x.Effect, x.ScopeType, x.ScopeId, x.State, x.Reason, x.RequestedByUserId, x.RequestedAtUtc,
                x.ReviewedByUserId, x.ReviewedAtUtc, x.ReviewReason)).ToListAsync(ct);
    }

    public async Task ReviewPermissionChangeAsync(Guid requestId, PermissionChangeReviewCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var request = await _db.PermissionChangeRequests.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Permission change request was not found.");
        if (request.State != PermissionChangeState.Pending) throw new InvalidOperationException("This permission change is no longer pending.");
        if (request.RequestedByUserId == actor.Id) throw new UnauthorizedAccessException("A different active Owner must review this request.");
        var requester = await _users.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.RequestedByUserId
            && x.TenantId == tenantId && x.IsActive, ct);
        if (requester is null || !await _users.IsInRoleAsync(requester, DairyRoles.Owner))
            throw new InvalidOperationException("The requesting Owner is no longer active; the request must be submitted again.");

        await using var transaction = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
        request.ReviewedByUserId = actor.Id;
        request.ReviewedAtUtc = DateTimeOffset.UtcNow;
        request.ReviewReason = command.Reason.Trim();
        request.State = command.Approve ? PermissionChangeState.Approved : PermissionChangeState.Rejected;
        request.RowVersion = NewVersion();
        if (command.Approve)
        {
            if (request.ChangeType == "RolePermission")
            {
                if (request.RoleName is not null && request.RoleName.StartsWith("TENANT_", StringComparison.Ordinal)
                    && !await _db.TenantRoles.AnyAsync(x => x.TenantId == tenantId && x.IdentityRoleName == request.RoleName && x.IsActive, ct))
                    throw new InvalidOperationException("The tenant role was deactivated before this permission change was reviewed.");
                var existing = await _db.TenantRolePermissions.SingleOrDefaultAsync(x => x.TenantId == tenantId
                    && x.RoleName == request.RoleName && x.PermissionCode == request.PermissionCode, ct);
                if (existing is null)
                    _db.TenantRolePermissions.Add(new TenantRolePermission
                    {
                        TenantId = tenantId, RoleName = request.RoleName!, PermissionCode = request.PermissionCode,
                        IsGranted = request.Effect == PermissionEffect.Allow, UpdatedByUserId = actor.Id, RowVersion = NewVersion()
                    });
                else
                {
                    existing.IsGranted = request.Effect == PermissionEffect.Allow;
                    existing.UpdatedAtUtc = DateTimeOffset.UtcNow;
                    existing.UpdatedByUserId = actor.Id;
                    existing.RowVersion = NewVersion();
                }
            }
            else if (request.ChangeType == "UserOverride")
            {
                var existingOverrides = await _db.TenantUserPermissionOverrides.Where(x => x.TenantId == tenantId
                    && x.UserId == request.TargetUserId && x.PermissionCode == request.PermissionCode
                    && x.ScopeType == request.ScopeType && x.ScopeId == request.ScopeId && x.IsActive).ToListAsync(ct);
                foreach (var old in existingOverrides) { old.IsActive = false; old.RowVersion = NewVersion(); }
                _db.TenantUserPermissionOverrides.Add(new TenantUserPermissionOverride
                {
                    TenantId = tenantId, UserId = request.TargetUserId!, PermissionCode = request.PermissionCode,
                    Effect = request.Effect, ScopeType = request.ScopeType, ScopeId = request.ScopeId,
                    ApprovedByUserId = actor.Id, ApprovedAtUtc = DateTimeOffset.UtcNow,
                    ChangeRequestId = request.Id, RowVersion = NewVersion()
                });
            }
            else if (request.ChangeType == "RoleAssignment")
            {
                var role = await _db.TenantRoles.SingleOrDefaultAsync(x => x.TenantId == tenantId
                    && x.IdentityRoleName == request.RoleName && x.IsActive, ct)
                    ?? throw new InvalidOperationException("The requested tenant role was deactivated before approval.");
                var user = await _users.Users.SingleOrDefaultAsync(x => x.Id == request.TargetUserId
                    && x.TenantId == tenantId && x.IsActive, ct)
                    ?? throw new InvalidOperationException("The target user is no longer active in this tenant.");
                var addRole = request.Effect == PermissionEffect.Allow;
                var current = await _users.IsInRoleAsync(user, role.IdentityRoleName);
                if (addRole && !current)
                {
                    var result = await _users.AddToRoleAsync(user, role.IdentityRoleName);
                    if (!result.Succeeded) throw new InvalidOperationException("Could not assign the custom tenant role.");
                }
                else if (!addRole && current)
                {
                    var result = await _users.RemoveFromRoleAsync(user, role.IdentityRoleName);
                    if (!result.Succeeded) throw new InvalidOperationException("Could not remove the custom tenant role.");
                }
                await _users.UpdateSecurityStampAsync(user);
                _db.RoleAssignmentHistories.Add(new RoleAssignmentHistory
                {
                    TenantId = tenantId, UserId = user.Id, RoleName = role.Code,
                    Action = addRole ? "Assigned" : "Removed", ActorUserId = actor.Id,
                    Reason = command.Reason.Trim()
                });
            }
        }
        _db.PermissionChangeHistories.Add(new PermissionChangeHistory
        {
            TenantId = tenantId, RequestId = request.Id, Action = command.Approve ? "Approved" : "Rejected",
            ActorUserId = actor.Id, Reason = command.Reason.Trim()
        });
        AddAudit(tenantId, actor.Id, "Security", "PermissionChange", request.Id.ToString("N"),
            command.Approve ? "Approved" : "Rejected", JsonSerializer.Serialize(new { request.PermissionCode, request.ChangeType }));
        await RecordSecurityEventAsync(new RecordSecurityEventCommand(tenantId, actor.Id,
            request.ChangeType == "RoleAssignment" ? "Security.RoleChanged" : "Security.PermissionChanged",
            "Succeeded", SecuritySeverity.High, request.TargetUserId ?? request.RoleName ?? request.PermissionCode), ct);
        await _db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<UserPermissionView>> GetUserPermissionsAsync(string userId, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        await RequirePermissionAsync("Security.ManagePermissions", ct);
        if (!await _users.Users.AnyAsync(x => x.Id == userId && x.TenantId == tenantId, ct))
            throw new KeyNotFoundException("User was not found in this tenant.");
        var roles = await GetTenantUserRolesAsync(userId, tenantId, ct);
        var now = DateTimeOffset.UtcNow;
        var rolePermissions = await _db.TenantRolePermissions.AsNoTracking().Where(x => x.TenantId == tenantId
            && roles.Contains(x.RoleName)).Select(x => new { x.PermissionCode, x.IsGranted }).ToListAsync(ct);
        var grants = rolePermissions.Select(x => new UserPermissionView(x.PermissionCode, "Role",
            x.IsGranted ? "Allow" : "Deny", "Tenant", null, null));
        var overrides = await _db.TenantUserPermissionOverrides.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.UserId == userId && x.IsActive && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
            .Select(x => new UserPermissionView(x.PermissionCode, "ApprovedOverride", x.Effect.ToString(), x.ScopeType, x.ScopeId, x.EffectiveToUtc)).ToListAsync(ct);
        var legacy = await _db.TenantUserPermissionGrants.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.UserId == userId && x.RevokedAtUtc == null).Select(x => x.Permission).ToListAsync(ct);
        var legacyViews = legacy.Select(x => new UserPermissionView(LegacyPermissionCode(x), "LegacyApprovedGrant", "Allow", "Tenant", null, null));
        return grants.Concat(legacyViews).Concat(overrides).DistinctBy(x => (x.PermissionCode, x.Source, x.Effect, x.ScopeType, x.ScopeId)).ToArray();
    }

    public async Task<bool> HasPermissionAsync(string permissionCode, string? scopeType, Guid? scopeId, CancellationToken ct)
    {
        if (_tenant.IsPlatformAdmin)
            return await _db.PermissionDefinitions.AsNoTracking().AnyAsync(x => x.Code == permissionCode && x.IsEnabled && x.IsPlatformPermission, ct);
        var tenantId = RequireTenantId();
        var userId = RequireActorId();
        if (_tenant.IsOwner && permissionCode is "Security.View" or "Security.ManageRoles" or "Security.ManagePermissions"
            or "Security.ReviewAlerts" or "Audit.View" or "Audit.Export" or "Compliance.View" or "Backups.View" or "Retention.View") return true;
        var definition = await _db.PermissionDefinitions.AsNoTracking().SingleOrDefaultAsync(x => x.Code == permissionCode && x.IsEnabled, ct);
        if (definition?.IsPlatformPermission == true) return false;
        var roles = await GetTenantUserRolesAsync(userId, tenantId, ct);
        var now = DateTimeOffset.UtcNow;
        var matchingOverrides = await _db.TenantUserPermissionOverrides.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.UserId == userId && x.PermissionCode == permissionCode && x.IsActive
            && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now)
            && (x.ScopeType == "Tenant" || (scopeType != null && x.ScopeType == scopeType && x.ScopeId == scopeId)))
            .Select(x => x.Effect).ToListAsync(ct);
        if (matchingOverrides.Contains(PermissionEffect.Deny)) return false;
        if (matchingOverrides.Contains(PermissionEffect.Allow)) return true;
        if (definition is not null && roles.Count > 0)
        {
            var roleEffects = await _db.TenantRolePermissions.AsNoTracking().Where(x => x.TenantId == tenantId
                && roles.Contains(x.RoleName) && x.PermissionCode == permissionCode).Select(x => x.IsGranted).ToListAsync(ct);
            if (roleEffects.Contains(false)) return false;
            if (roleEffects.Contains(true)) return true;
        }
        var legacyPermissions = Enum.GetValues<TenantMilkCollectionPermission>()
            .Where(x => string.Equals(LegacyPermissionCode(x), permissionCode, StringComparison.Ordinal)).ToArray();
        return legacyPermissions.Length > 0 && await _db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId
            && x.UserId == userId && legacyPermissions.Contains(x.Permission) && x.RevokedAtUtc == null, ct);
    }

    public async Task<AuditEventPage> SearchAuditEventsAsync(string? moduleCode, string? action,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int page, int pageSize, CancellationToken ct)
    {
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value) throw new InvalidOperationException("Start date must be before end date.");
        if (!_tenant.IsPlatformAdmin) await RequirePermissionAsync("Audit.View", ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.AuditEvents.AsNoTracking().AsQueryable();
        if (!_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == RequireTenantId());
        if (!string.IsNullOrWhiteSpace(moduleCode)) query = query.Where(x => x.ModuleCode == moduleCode.Trim());
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(x => x.Action == action.Trim());
        if (fromUtc.HasValue) query = query.Where(x => x.OccurredAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(x => x.OccurredAtUtc <= toUtc.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AuditEventView(x.Id, x.TenantId, x.ActorUserId, x.ActorType, x.ModuleCode,
                x.EntityType, x.EntityId, x.Action, x.Outcome, x.OccurredAtUtc, x.CorrelationId, x.RequestId, x.Reason, x.SafeDetailsJson))
            .ToListAsync(ct);
        return new AuditEventPage(rows, page, pageSize, total);
    }

    public async Task<AuditEventView?> GetAuditEventAsync(Guid eventId, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) await RequirePermissionAsync("Audit.View", ct);
        var query = _db.AuditEvents.AsNoTracking().Where(x => x.Id == eventId);
        if (!_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == RequireTenantId());
        return await query.Select(x => new AuditEventView(x.Id, x.TenantId, x.ActorUserId, x.ActorType, x.ModuleCode,
            x.EntityType, x.EntityId, x.Action, x.Outcome, x.OccurredAtUtc, x.CorrelationId, x.RequestId, x.Reason, x.SafeDetailsJson))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<AuditIntegrityStatus> VerifyAuditIntegrityAsync(CancellationToken ct)
    {
        IQueryable<AuditEvent> eventsQuery = _db.AuditEvents.AsNoTracking();
        IQueryable<AuditIntegrityRecord> recordsQuery = _db.AuditIntegrityRecords.AsNoTracking();
        if (!_tenant.IsPlatformAdmin)
        {
            await RequirePermissionAsync("Audit.View", ct);
            var tenantId = RequireTenantId();
            eventsQuery = eventsQuery.Where(x => x.TenantId == tenantId);
            recordsQuery = recordsQuery.Where(x => x.TenantId == tenantId);
        }
        var records = await recordsQuery.OrderBy(x => x.TenantId).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        var eventIds = records.Select(x => x.AuditEventId).ToArray();
        var auditEvents = await eventsQuery.Where(x => eventIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var expectedCounts = await eventsQuery.GroupBy(x => x.TenantId)
            .Select(x => new { TenantId = x.Key, Count = x.Count() }).ToListAsync(ct);
        foreach (var group in expectedCounts)
        {
            var actual = records.Count(x => x.TenantId == group.TenantId);
            if (actual != group.Count)
                return new AuditIntegrityStatus(false, records.Count, records.LastOrDefault()?.EventHash, null,
                    "Some audit events do not have a matching integrity record.");
        }

        var previousByTenant = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var record in records)
        {
            var chainKey = record.TenantId?.ToString("N") ?? "platform";
            previousByTenant.TryGetValue(chainKey, out var expectedPrevious);
            if (!string.Equals(record.PreviousHash, expectedPrevious, StringComparison.Ordinal))
                return new AuditIntegrityStatus(false, records.Count, record.EventHash, record.AuditEventId,
                    "An audit chain link does not match its preceding event.");
            if (!string.Equals(record.KeyId, AuditIntegrityHasher.KeyId, StringComparison.Ordinal)
                || !auditEvents.TryGetValue(record.AuditEventId, out var auditEvent))
                return new AuditIntegrityStatus(false, records.Count, record.EventHash, record.AuditEventId,
                    "An audit event or supported hash version is missing.");
            var computed = AuditIntegrityHasher.Compute(auditEvent, record.PreviousHash);
            if (!string.Equals(computed, record.EventHash, StringComparison.Ordinal))
                return new AuditIntegrityStatus(false, records.Count, record.EventHash, record.AuditEventId,
                    "An audit event hash does not match its stored integrity record.");
            previousByTenant[chainKey] = record.EventHash;
        }
        return new AuditIntegrityStatus(true, records.Count, records.LastOrDefault()?.EventHash, null,
            records.Count == 0 ? "No central audit events are recorded yet." : "The stored audit hash chains verified successfully.");
    }

    private async Task RequirePermissionAsync(string code, CancellationToken ct)
    {
        if (!await HasPermissionAsync(code, "Tenant", null, ct))
            throw new UnauthorizedAccessException($"The required permission is missing: {code}.");
    }

    private async Task<List<string>> GetTenantUserRolesAsync(string userId, Guid tenantId, CancellationToken ct)
    {
        var user = await _users.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId && x.TenantId == tenantId && x.IsActive, ct)
            ?? throw new UnauthorizedAccessException("An active user from this tenant is required.");
        var assigned = await _users.GetRolesAsync(user);
        var builtIn = assigned.Where(x => DairyRoles.All.Contains(x, StringComparer.Ordinal)
            && x != DairyRoles.SuperAdmin && x != DairyRoles.FarmerPortal).ToList();
        var activeCustom = await _db.TenantRoles.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive
            && assigned.Contains(x.IdentityRoleName)).Select(x => x.IdentityRoleName).ToListAsync(ct);
        builtIn.AddRange(activeCustom);
        return builtIn;
    }

    private async Task ValidateScopeAsync(Guid tenantId, string scopeType, Guid? scopeId, CancellationToken ct)
    {
        if (scopeType == "Tenant")
        {
            if (scopeId.HasValue) throw new InvalidOperationException("Tenant-wide access must not include a scope ID.");
            return;
        }
        if (!scopeId.HasValue) throw new InvalidOperationException("Centre and route scopes need an ID.");
        var exists = scopeType switch
        {
            "Centre" => await _db.ChillingCentres.AnyAsync(x => x.TenantId == tenantId && x.Id == scopeId.Value, ct),
            "Route" => await _db.DeliveryRoutes.AnyAsync(x => x.TenantId == tenantId && x.Id == scopeId.Value, ct),
            _ => false
        };
        if (!exists) throw new InvalidOperationException("The selected centre or route is outside this tenant or does not exist.");
    }

    private void AddAudit(Guid? tenantId, string? actorId, string module, string entityType, string? entityId,
        string action, string? safeDetailsJson = null)
    {
        var evt = new AuditEvent
        {
            TenantId = tenantId, ActorUserId = actorId, ActorType = actorId is null ? "System" : "User",
            ModuleCode = module, EntityType = entityType, EntityId = entityId, Action = action,
            Outcome = "Succeeded", SafeDetailsJson = safeDetailsJson,
            CorrelationId = System.Diagnostics.Activity.Current?.TraceId.ToString(),
            RequestId = System.Diagnostics.Activity.Current?.Id
        };
        _db.AuditEvents.Add(evt);
        _db.AuditOutbox.Add(new AuditOutbox { AuditEventId = evt.Id });
    }

    private void AddSecurityEvent(Guid? tenantId, string? actorId, string eventCode, string outcome,
        SecuritySeverity severity, string? subjectHash = null)
    {
        _db.SecurityEvents.Add(new SecurityEvent
        {
            TenantId = tenantId, ActorUserId = actorId, EventCode = eventCode, Outcome = outcome,
            Severity = severity, SubjectHash = subjectHash,
            CorrelationId = System.Diagnostics.Activity.Current?.TraceId.ToString()
        });
    }

    private static byte[] NewVersion() => RandomNumberGenerator.GetBytes(8);
}
