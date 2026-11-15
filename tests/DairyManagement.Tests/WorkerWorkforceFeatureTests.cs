using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class WorkerWorkforceFeatureTests
{
    [Fact]
    public async Task Worker_role_sees_only_its_linked_profile()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var ownerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var ownerService = NewService(fixture, ownerContext);
        var employee = await fixture.CreateUserAsync("worker@example.test", DairyRoles.Worker, fixture.Tenant.Id);
        await ownerService.CreateWorkerAsync(new CreateWorkerRequest("WRK-001", "Asha Devi", "9000000001", null,
            WorkerType.Other, employee.Id, null, null, DateOnly.FromDateTime(DateTime.UtcNow)), TestContext.Current.CancellationToken);
        await ownerService.CreateWorkerAsync(new CreateWorkerRequest("WRK-002", "Ravi Kumar", "9000000002", null,
            WorkerType.Other, null, null, null, DateOnly.FromDateTime(DateTime.UtcNow)), TestContext.Current.CancellationToken);

        var selfContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = employee.Id, IsWorker = true };
        var page = await NewService(fixture, selfContext).SearchWorkersAsync(null, true, 1, 20, TestContext.Current.CancellationToken);

        var only = Assert.Single(page.Items);
        Assert.Equal("WRK-001", only.WorkerCode);
    }

    [Fact]
    public async Task Supervisor_cannot_manage_workers_or_generate_payroll_even_with_grants()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var supervisor = await fixture.CreateUserAsync("supervisor@example.test", DairyRoles.Supervisor, fixture.Tenant.Id);
        var ownerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var grantService = new DairyManagement.Data.Operations.TenantMilkCollectionPermissionService(fixture.Db, ownerContext);
        await grantService.GrantAsync(new TenantPermissionGrantRequest(supervisor.Id, TenantMilkCollectionPermission.WorkerManage), TestContext.Current.CancellationToken);
        await grantService.GrantAsync(new TenantPermissionGrantRequest(supervisor.Id, TenantMilkCollectionPermission.PayrollGenerate), TestContext.Current.CancellationToken);

        var supervisorContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = supervisor.Id, IsSupervisor = true };
        var service = NewService(fixture, supervisorContext);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateWorkerAsync(new CreateWorkerRequest(
            "WRK-003", "Blocked Worker", "9000000003", null, WorkerType.Other, null, null, null,
            DateOnly.FromDateTime(DateTime.UtcNow)), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GeneratePayrollAsync(
            new GenerateWorkerPayrollRequest(2026, 1, Guid.NewGuid()), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Strict_gps_checkin_requires_a_fresh_location_and_uses_idempotency_key()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata")).DateTime);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var service = NewService(fixture, context);
        var worker = await service.CreateWorkerAsync(new CreateWorkerRequest("WRK-GPS", "Asha Devi", "9000000004", null,
            WorkerType.Other, owner.Id, null, null, today), TestContext.Current.CancellationToken);
        await service.UpdateSettingsAsync(new TenantWorkforceSettingsRequest(WorkerGpsPolicy.Strict, false, 100m, 5,
            null, 120, 90, .5m, 1m, 15, "1111110", true), TestContext.Current.CancellationToken);
        var shift = await service.CreateShiftAsync(new CreateWorkShiftRequest("MORNING", "Morning", new TimeOnly(6, 0),
            new TimeOnly(14, 0), false, 10), TestContext.Current.CancellationToken);
        var assignment = await service.AssignShiftAsync(new WorkerShiftAssignmentRequest(worker.Worker.Id, shift.Id,
            today, null, false), TestContext.Current.CancellationToken);
        var idempotencyKey = Guid.NewGuid();
        var capturedAt = DateTimeOffset.UtcNow;
        var invalid = new RecordWorkerAttendanceEventRequest(idempotencyKey, WorkerAttendanceMethod.Gps, capturedAt,
            91m, 77m, 10m, capturedAt, WorkerLocationPermissionStatus.Granted, "test-device", null);

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CheckInAsync(worker.Worker.Id,
            assignment.Id, today, invalid, TestContext.Current.CancellationToken));

        var valid = invalid with { Latitude = 29m, Longitude = 77m };
        var first = await service.CheckInAsync(worker.Worker.Id, assignment.Id, today, valid, TestContext.Current.CancellationToken);
        var duplicate = await service.CheckInAsync(worker.Worker.Id, assignment.Id, today, valid, TestContext.Current.CancellationToken);

        Assert.Equal(first.Id, duplicate.Id);
        Assert.Single(await fixture.Db.WorkerAttendanceEvents.Where(x => x.TenantId == fixture.Tenant.Id
            && x.IdempotencyKey == idempotencyKey).ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(WorkerAttendanceMethod.Gps, first.CheckInMethod);

        var manager = await fixture.CreateUserAsync("gps-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var ownerPermissions = new TenantMilkCollectionPermissionService(fixture.Db, context);
        await ownerPermissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id,
            TenantMilkCollectionPermission.AttendanceManage), TestContext.Current.CancellationToken);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerService = NewService(fixture, managerContext);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.CheckOutAsync(first.Id,
            valid with { IdempotencyKey = Guid.NewGuid() }, TestContext.Current.CancellationToken));
    }

    private static WorkerWorkforceService NewService(IdentityFixture fixture, TestTenantContext tenant)
        => new(fixture.Db, tenant, new TenantMilkCollectionPermissionService(fixture.Db, tenant));
}
