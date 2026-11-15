using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class ChillingCentreFeatureTests
{
    [Fact]
    public async Task Owner_can_create_centres_and_tanks_with_tenant_scoped_unique_codes_and_audit()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        var service = NewService(fixture, fixture.TenantContext);

        var centre = await service.CreateCentreAsync(Centre("cc-north", "North Milk Point"), Ct);
        Assert.Equal("CC-NORTH", centre.CentreCode);
        Assert.Equal("North Milk Point", centre.CentreName);
        Assert.NotEmpty(centre.RowVersion);

        var conflict = await Assert.ThrowsAsync<OperationalOperationException>(() =>
            service.CreateCentreAsync(Centre("CC-NORTH", "Duplicate"), Ct));
        Assert.True(conflict.IsConflict);

        var tank = await service.CreateTankAsync(centre.Id,
            new CreateMilkStorageTankRequest("tank-a", "Tank A", 1200.5m, MilkTankCompatibilityPolicy.CowOnly), Ct);
        Assert.Equal("TANK-A", tank.TankCode);
        Assert.Equal(1200.5m, tank.CapacityLitres);
        Assert.Equal(MilkTankCompatibilityPolicy.CowOnly, tank.CompatibilityPolicy);

        var updatedTank = await service.UpdateTankAsync(centre.Id, tank.Id,
            new UpdateMilkStorageTankRequest(tank.TankName, tank.CapacityLitres, MilkTankCompatibilityPolicy.MixedAllowed,
                tank.IsActive, tank.IsUnderMaintenance, tank.RowVersion), Ct);
        Assert.Equal(MilkTankCompatibilityPolicy.MixedAllowed, updatedTank!.CompatibilityPolicy);
        var staleTank = await Assert.ThrowsAsync<OperationalOperationException>(() => service.UpdateTankAsync(centre.Id, tank.Id,
            new UpdateMilkStorageTankRequest(tank.TankName, tank.CapacityLitres, tank.CompatibilityPolicy,
                tank.IsActive, tank.IsUnderMaintenance, tank.RowVersion), Ct));
        Assert.True(staleTank.IsConflict);

        var updatedCentre = await service.UpdateCentreAsync(centre.Id, Update(centre, "North Milk Point Updated"), Ct);
        Assert.Equal("North Milk Point Updated", updatedCentre!.CentreName);
        var staleCentre = await Assert.ThrowsAsync<OperationalOperationException>(() => service.UpdateCentreAsync(centre.Id,
            Update(centre, "Stale centre edit"), Ct));
        Assert.True(staleCentre.IsConflict);

        var invalidCapacity = await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateTankAsync(centre.Id,
            new CreateMilkStorageTankRequest("TANK-B", "Tank B", 0m, MilkTankCompatibilityPolicy.BuffaloOnly), Ct));
        Assert.Contains("capacity", invalidCapacity.Message, StringComparison.OrdinalIgnoreCase);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateTankAsync(centre.Id,
            new CreateMilkStorageTankRequest("TANK-A", "Duplicate", 100m, MilkTankCompatibilityPolicy.MixedAllowed), Ct));

        var tanks = await service.GetTanksAsync(centre.Id, Ct);
        Assert.Single(tanks);
        Assert.Contains(fixture.Db.OperationalAuditLogs, x => x.TenantId == fixture.Tenant.Id
            && x.EntityType == "ChillingCentre" && x.EntityId == centre.Id && x.ActionName == "CentreCreated");
        Assert.Contains(fixture.Db.OperationalAuditLogs, x => x.TenantId == fixture.Tenant.Id
            && x.EntityType == "MilkStorageTank" && x.EntityId == tank.Id && x.ActionName == "TankCreated");
        Assert.Contains(fixture.Db.OperationalAuditLogs, x => x.TenantId == fixture.Tenant.Id
            && x.EntityType == "MilkStorageTank" && x.EntityId == tank.Id && x.ActionName == "TankCompatibilityPolicyApproved");
        Assert.Equal(owner.Id, centre.CreatedBy);
    }

    [Fact]
    public async Task Centre_codes_are_tenant_scoped_and_other_tenants_cannot_read_each_others_centres()
    {
        await using var first = await IdentityFixture.CreateAsync();
        await using var second = await IdentityFixture.CreateAsync();
        first.TenantContext.IsOwner = true;
        second.TenantContext.IsOwner = true;
        var firstService = NewService(first, first.TenantContext);
        var secondService = NewService(second, second.TenantContext);

        var firstCentre = await firstService.CreateCentreAsync(Centre("SHARED-CODE", "First dairy centre"), Ct);
        var secondCentre = await secondService.CreateCentreAsync(Centre("SHARED-CODE", "Second dairy centre"), Ct);
        Assert.NotEqual(firstCentre.Id, secondCentre.Id);
        Assert.Null(await firstService.GetCentreAsync(secondCentre.Id, Ct));
        Assert.Null(await secondService.GetCentreAsync(firstCentre.Id, Ct));
        Assert.Single((await firstService.SearchCentresAsync(null, null, 1, 25, Ct)).Items);
        Assert.Single((await secondService.SearchCentresAsync(null, null, 1, 25, Ct)).Items);
    }

    [Fact]
    public async Task Manager_needs_explicit_permissions_and_can_manage_only_an_assigned_centre()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        var ownerService = NewService(fixture, fixture.TenantContext);
        var privateCentre = await ownerService.CreateCentreAsync(Centre("OWNER-CENTRE", "Owner Centre"), Ct);
        var manager = await fixture.CreateUserAsync("chilling-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerService = NewService(fixture, managerContext);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.CreateCentreAsync(Centre("NO-PERM", "No permission"), Ct));
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        await permissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id, TenantMilkCollectionPermission.ChillingCentresManage), Ct);
        var managedCentre = await managerService.CreateCentreAsync(Centre("MGR-CENTRE", "Manager Centre"), Ct);
        Assert.Contains(managedCentre.Staff, x => x.UserId == manager.Id && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.UpdateCentreAsync(privateCentre.Id,
            Update(privateCentre, "Attempt outside assignment"), Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.CreateTankAsync(managedCentre.Id,
            new CreateMilkStorageTankRequest("MGR-TANK", "Manager Tank", 500m, MilkTankCompatibilityPolicy.MixedAllowed), Ct));

        await permissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id, TenantMilkCollectionPermission.ChillingTanksManage), Ct);
        var tank = await managerService.CreateTankAsync(managedCentre.Id,
            new CreateMilkStorageTankRequest("MGR-TANK", "Manager Tank", 500m, MilkTankCompatibilityPolicy.MixedAllowed), Ct);
        Assert.Equal(managedCentre.Id, tank.ChillingCentreId);
        Assert.Equal(owner.Id, privateCentre.CreatedBy);
    }

    [Fact]
    public async Task Centre_staff_assignments_limit_operator_reads_and_retain_revocation_history()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        var ownerService = NewService(fixture, fixture.TenantContext);
        var assignedCentre = await ownerService.CreateCentreAsync(Centre("ASSIGNED", "Assigned Centre"), Ct);
        var otherCentre = await ownerService.CreateCentreAsync(Centre("OTHER", "Other Centre"), Ct);
        var operatorUser = await fixture.CreateUserAsync("chilling-operator@example.test", DairyRoles.ChillingCentreOperator, fixture.Tenant.Id);

        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        await permissions.GrantAsync(new TenantPermissionGrantRequest(operatorUser.Id, TenantMilkCollectionPermission.ChillingView), Ct);
        var assignment = await ownerService.AssignStaffAsync(assignedCentre.Id,
            new AssignChillingCentreStaffRequest(operatorUser.Id, ChillingCentreAssignmentType.Operator), Ct);
        Assert.True(assignment.IsActive);

        var operatorContext = new TestTenantContext
        {
            TenantId = fixture.Tenant.Id, UserId = operatorUser.Id, IsChillingCentreOperator = true
        };
        var operatorService = NewService(fixture, operatorContext);
        var visible = await operatorService.SearchCentresAsync(null, true, 1, 25, Ct);
        Assert.Single(visible.Items);
        Assert.Equal(assignedCentre.Id, visible.Items[0].Id);
        Assert.NotNull(await operatorService.GetCentreAsync(assignedCentre.Id, Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => operatorService.GetCentreAsync(otherCentre.Id, Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => operatorService.GetAssignableUsersAsync(assignedCentre.Id, Ct));

        Assert.True(await ownerService.RevokeStaffAsync(assignedCentre.Id, assignment.AssignmentId, Ct));
        var updated = await ownerService.GetCentreAsync(assignedCentre.Id, Ct);
        var retained = Assert.Single(updated!.Staff);
        Assert.False(retained.IsActive);
        Assert.NotNull(retained.RevokedAtUtc);
        Assert.Contains(fixture.Db.OperationalAuditLogs, x => x.TenantId == fixture.Tenant.Id
            && x.EntityType == "ChillingCentreUserAssignment" && x.EntityId == assignment.AssignmentId
            && x.ActionName == "CentreStaffRevoked");
    }

    [Fact]
    public async Task Only_manager_and_chilling_operator_accounts_can_be_assigned_to_matching_slots()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        var service = NewService(fixture, fixture.TenantContext);
        var centre = await service.CreateCentreAsync(Centre("STAFF-ROLES", "Staff Role Centre"), Ct);
        var collector = await fixture.CreateUserAsync("ordinary-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.AssignStaffAsync(centre.Id,
            new AssignChillingCentreStaffRequest(collector.Id, ChillingCentreAssignmentType.Operator), Ct));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.AssignStaffAsync(centre.Id,
            new AssignChillingCentreStaffRequest(collector.Id, ChillingCentreAssignmentType.Manager), Ct));
        Assert.Equal(owner.Id, centre.CreatedBy);
    }

    private static ChillingCentreService NewService(IdentityFixture fixture, TestTenantContext context) =>
        new(fixture.Db, context, new TenantMilkCollectionPermissionService(fixture.Db, context), fixture.Users);

    private static CreateChillingCentreRequest Centre(string code, string name) =>
        new(code, name, "Main road", "Rampur", "Karnal", "Haryana", 29.6857m, 76.9905m, "9876500000");

    private static UpdateChillingCentreRequest Update(ChillingCentreDetails centre, string name) =>
        new(name, centre.Address, centre.Village, centre.District, centre.State, centre.Latitude, centre.Longitude,
            centre.ContactNumber, centre.IsActive, centre.RowVersion);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
