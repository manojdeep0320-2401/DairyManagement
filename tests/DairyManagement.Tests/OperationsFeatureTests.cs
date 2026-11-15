using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace DairyManagement.Tests;

public sealed class OperationsFeatureTests
{
    [Fact]
    public async Task Collector_crud_generates_scoped_code_and_writes_audit_history()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var tenant = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var service = new CollectorService(fixture.Db, tenant, fixture.Users);

        var created = await service.CreateAsync(NewCollector("Ravi Kumar", "9876543210"), TestContext.Current.CancellationToken);
        Assert.Equal("COL000001", created.CollectorCode);
        Assert.Equal("+919876543210", created.MobileNumber);
        Assert.Contains(created.History, item => item.Action == "CollectorCreated");

        var updated = await service.UpdateAsync(created.Id, new UpdateCollectorRequest("Ravi Singh", null, "9876543210", null,
            null, "Rampur", "Karnal", "Haryana", null, DateOnly.FromDateTime(DateTime.UtcNow), EmploymentType.Contract, null, null), TestContext.Current.CancellationToken);
        Assert.Equal("Ravi Singh", updated?.FullName);
        Assert.Equal("Rampur", updated?.Village);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(NewCollector("Duplicate phone", "9876543210"), TestContext.Current.CancellationToken));
        Assert.True(await service.SetStatusAsync(created.Id, false, TestContext.Current.CancellationToken));
        Assert.False((await service.GetAsync(created.Id, TestContext.Current.CancellationToken))?.IsActive);

        var page = await service.SearchAsync("Ravi", false, "Rampur", null, "name", false, 1, 25, TestContext.Current.CancellationToken);
        Assert.Single(page.Items);
        Assert.Equal("COL000002", (await service.CreateAsync(NewCollector("Asha Devi", "9876543211"), TestContext.Current.CancellationToken)).CollectorCode);
    }

    [Fact]
    public async Task Collector_login_must_be_an_active_collector_in_the_same_tenant()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var linked = await fixture.CreateUserAsync("collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var service = new CollectorService(fixture.Db, new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id }, fixture.Users);
        var profile = await service.CreateAsync(NewCollector("Collector One", "9876543212") with { ApplicationUserId = linked.Id }, TestContext.Current.CancellationToken);
        Assert.Equal(linked.Id, profile.ApplicationUserId);

        var self = new CollectorService(fixture.Db, new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = linked.Id }, fixture.Users);
        Assert.Equal(profile.Id, (await self.GetCurrentCollectorAsync(TestContext.Current.CancellationToken))?.Id);

        var otherTenant = new Tenant { DairyName = "Second Dairy", TenantCode = "TEST-02", OwnerName = "Second Owner", MobileNumber = "9000000012" };
        fixture.Db.Tenants.Add(otherTenant);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var foreign = await fixture.CreateUserAsync("foreign-collector@example.test", DairyRoles.Collector, otherTenant.Id);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(
            NewCollector("Collector Two", "9876543213") with { ApplicationUserId = foreign.Id }, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(
            NewCollector("Collector Three", "9876543214") with { ApplicationUserId = linked.Id }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Route_villages_are_unique_and_stop_order_can_be_changed_safely()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var actor = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var routes = new RouteService(fixture.Db, actor);
        var villages = new VillageService(fixture.Db, actor);
        var route = await routes.CreateAsync(new CreateRouteRequest("North route", "Test route"), TestContext.Current.CancellationToken);
        Assert.Equal("RTE000001", route.RouteCode);
        var first = await villages.CreateAsync(new CreateVillageRequest("Rampur", "Karnal", "Haryana"), TestContext.Current.CancellationToken);
        var second = await villages.CreateAsync(new CreateVillageRequest("Shahpur", "Karnal", "Haryana"), TestContext.Current.CancellationToken);
        await routes.SetVillageAsync(route.Id, new RouteVillageRequest(first.Id, 1), TestContext.Current.CancellationToken);
        await routes.SetVillageAsync(route.Id, new RouteVillageRequest(second.Id, 1), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<OperationalOperationException>(() => routes.SetVillageAsync(route.Id,
            new RouteVillageRequest(first.Id, 3), TestContext.Current.CancellationToken));

        var details = await routes.GetAsync(route.Id, TestContext.Current.CancellationToken);
        Assert.Equal(second.Id, details?.Villages[0].VillageId);
        Assert.Equal(first.Id, details?.Villages[1].VillageId);
        await routes.UpdateVillageAsync(route.Id, first.Id, new UpdateRouteVillageRequest(1, true), TestContext.Current.CancellationToken);
        details = await routes.GetAsync(route.Id, TestContext.Current.CancellationToken);
        Assert.Equal(first.Id, details?.Villages[0].VillageId);
        Assert.Contains(details!.History, item => item.Action == "VillageAddedToRoute");
        await villages.UpdateAsync(second.Id, new UpdateVillageRequest("Shahpur", "Karnal", "Haryana", false), TestContext.Current.CancellationToken);
        details = await routes.GetAsync(route.Id, TestContext.Current.CancellationToken);
        Assert.Contains(details!.Villages, item => item.VillageId == second.Id && !item.IsActive);
    }

    [Fact]
    public async Task Collector_cannot_overlap_same_shift_assignments_but_other_shift_is_allowed_and_end_is_audited()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var actor = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var collectors = new CollectorService(fixture.Db, actor, fixture.Users);
        var routes = new RouteService(fixture.Db, actor);
        var collector = await collectors.CreateAsync(NewCollector("Suresh", "9876543215"), TestContext.Current.CancellationToken);
        var routeA = await routes.CreateAsync(new CreateRouteRequest("Route A", null), TestContext.Current.CancellationToken);
        var routeB = await routes.CreateAsync(new CreateRouteRequest("Route B", null), TestContext.Current.CancellationToken);
        var village = await new VillageService(fixture.Db, actor).CreateAsync(new CreateVillageRequest("Rampur", "Karnal", "Haryana"), TestContext.Current.CancellationToken);
        await routes.SetVillageAsync(routeA.Id, new RouteVillageRequest(village.Id, 1), TestContext.Current.CancellationToken);
        var assignments = new CollectorRouteAssignmentService(fixture.Db, actor);
        var end = DateOnly.FromDateTime(DateTime.UtcNow);
        var start = end.AddDays(-5);
        var morning = await assignments.CreateAsync(new CreateCollectorRouteAssignmentRequest(collector.Id, routeA.Id, ShiftType.Morning, start, end), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<OperationalOperationException>(() => assignments.CreateAsync(
            new CreateCollectorRouteAssignmentRequest(collector.Id, routeB.Id, ShiftType.Morning, end, null), TestContext.Current.CancellationToken));
        var evening = await assignments.CreateAsync(new CreateCollectorRouteAssignmentRequest(collector.Id, routeB.Id, ShiftType.Evening, start, null), TestContext.Current.CancellationToken);
        Assert.Equal(2, (await assignments.ForCollectorAsync(collector.Id, true, TestContext.Current.CancellationToken)).Count);
        var profile = await collectors.GetAsync(collector.Id, TestContext.Current.CancellationToken);
        Assert.Contains(profile!.Assignments, item => item.RouteId == routeA.Id && item.Villages.Any(stop => stop.VillageId == village.Id));
        Assert.True(await assignments.EndAsync(morning.Id, new EndCollectorRouteAssignmentRequest(end), TestContext.Current.CancellationToken));
        var history = await assignments.ForCollectorAsync(collector.Id, true, TestContext.Current.CancellationToken);
        Assert.Contains(history, item => item.Id == morning.Id && !item.IsActive && item.EffectiveTo == end);
        Assert.Contains((await collectors.GetAsync(collector.Id, TestContext.Current.CancellationToken))!.History,
            item => item.Action == "AssignmentCreated" || item.Action == "CollectorCreated");
        Assert.True(await fixture.Db.OperationalAuditLogs.AnyAsync(item => item.TenantId == fixture.Tenant.Id
            && item.EntityType == "CollectorRouteAssignment" && item.EntityId == morning.Id && item.ActionName == "AssignmentEnded",
            TestContext.Current.CancellationToken));
        Assert.NotEqual(morning.Id, evening.Id);
    }

    [Fact]
    public async Task Tenant_context_is_required_even_when_a_record_id_is_known()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var actor = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var service = new CollectorService(fixture.Db, actor, fixture.Users);
        var created = await service.CreateAsync(NewCollector("Meera", "9876543216"), TestContext.Current.CancellationToken);
        var platform = new CollectorService(fixture.Db, new TestTenantContext { IsPlatformAdmin = true, UserId = owner.Id }, fixture.Users);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => platform.GetAsync(created.Id, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => platform.CreateAsync(NewCollector("Cross tenant", "9876543217"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Module_three_migration_generates_sql_without_connecting_to_the_database()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=MigrationScriptOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        await using var db = new ApplicationDbContext(options);
        var script = db.GetService<IMigrator>().GenerateScript();
        Assert.Contains("CREATE TABLE [Collectors]", script);
        Assert.Contains("CREATE TABLE [CollectionRoutes]", script);
        Assert.Contains("CREATE TABLE [Villages]", script);
        Assert.Contains("CREATE TABLE [CollectorRouteAssignments]", script);
        Assert.Contains("CREATE TABLE [MilkCollections]", script);
        Assert.Contains("CREATE TABLE [TenantMilkCollectionSettings]", script);
        Assert.Contains("CREATE TABLE [MilkCollectionCorrections]", script);
        Assert.Contains("CREATE TABLE [AuditEvents]", script);
        Assert.Contains("CREATE TABLE [ApprovalRequests]", script);
        Assert.Contains("CREATE TABLE [TenantRoles]", script);
        Assert.Contains("CREATE TRIGGER [dbo].[TR_AuditEvents_Immutable]", script);
        Assert.Contains("CREATE TRIGGER [dbo].[TR_RetentionExecutionHistories_Immutable]", script);
        Assert.Contains("AK_AspNetUsers_Id_TenantId", script);
        Assert.Contains("AK_Farmers_Id_TenantId", script);
        Assert.Contains("UX_MilkCollections_Tenant_ClientEntryId", script);
        Assert.Contains("UX_RouteVillages_Active_StopOrder", script);
        Assert.True(script.IndexOf("CREATE TABLE [CollectionRoutes]", StringComparison.Ordinal)
            < script.IndexOf("CREATE TABLE [MilkCollections]", StringComparison.Ordinal));
        Assert.True(script.IndexOf("CREATE TABLE [MilkCollections]", StringComparison.Ordinal)
            < script.IndexOf("CREATE TABLE [MilkCollectionCorrections]", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Migration_snapshot_matches_the_current_sql_server_model()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=MigrationScriptOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        await using var db = new ApplicationDbContext(options);
        var assembly = db.GetService<IMigrationsAssembly>();
        var differ = db.GetService<IMigrationsModelDiffer>();
        var snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(assembly.ModelSnapshot!.Model, designTime: true);
        var current = db.GetService<IDesignTimeModel>().Model;
        var differences = differ.GetDifferences(snapshot.GetRelationalModel(), current.GetRelationalModel());
        Assert.Empty(differences.Select(operation => operation is CreateIndexOperation index ? $"{operation.GetType().Name}:{index.Name}" : operation.GetType().Name));
    }

    private static CreateCollectorRequest NewCollector(string name, string mobile) => new(name, null, mobile, null, null,
        "Rampur", "Karnal", "Haryana", "132001", DateOnly.FromDateTime(DateTime.UtcNow), EmploymentType.Regular, null, null);
}
