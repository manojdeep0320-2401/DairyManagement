using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Xunit;

namespace DairyManagement.Tests;

public sealed class MilkQualityConfigurationFeatureTests
{
    [Fact]
    public async Task Tenant_policy_versions_apply_by_business_date_and_keep_audited_history()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture, fixture.TenantContext);

        var history = await service.GetConfigurationHistoryAsync(Ct);
        var legacy = Assert.Single(history);
        Assert.False(legacy.QualityTestingRequired);
        Assert.True(legacy.IsSeededDefault);
        Assert.Equal(DateOnly.MinValue, legacy.EffectiveFrom);

        var starts = Today.AddDays(1);
        var scheduled = await service.CreateConfigurationVersionAsync(
            new TenantQualityConfigurationRequest(starts, true, legacy.RowVersion), Ct);
        Assert.Equal(2, scheduled.VersionNumber);
        Assert.False((await service.GetConfigurationForDateAsync(Today, Ct))!.QualityTestingRequired);
        Assert.True((await service.GetConfigurationForDateAsync(starts, Ct))!.QualityTestingRequired);
        Assert.Equal(2, (await service.GetConfigurationHistoryAsync(Ct)).Count);
        Assert.Equal(2, fixture.Db.OperationalAuditLogs.Count(x => x.EntityType == "TenantQualityConfiguration"));
    }

    [Fact]
    public async Task Managers_need_explicit_quality_permissions_to_view_and_change_policy_or_standards()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var ownerPermissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var manager = await fixture.CreateUserAsync("quality-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerService = NewService(fixture, managerContext);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.GetConfigurationHistoryAsync(Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.CreateStandardDraftAsync(Standard(Today), Ct));

        await ownerPermissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id,
            TenantMilkCollectionPermission.QualityConfigure), Ct);
        var history = await managerService.GetConfigurationHistoryAsync(Ct);
        Assert.Single(history);
        var config = await managerService.CreateConfigurationVersionAsync(
            new TenantQualityConfigurationRequest(Today.AddDays(1), true, history[0].RowVersion), Ct);
        Assert.True(config.QualityTestingRequired);

        await ownerPermissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id,
            TenantMilkCollectionPermission.QualityStandardsManage), Ct);
        var draft = await managerService.CreateStandardDraftAsync(Standard(Today.AddDays(2)), Ct);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.ApproveStandardAsync(draft.Id,
            new MilkQualityStandardApprovalRequest(draft.RowVersion), Ct));
    }

    [Fact]
    public async Task Approved_cow_and_buffalo_standards_are_separate_and_overlapping_periods_are_rejected()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture, fixture.TenantContext);
        var cowDraft = await service.CreateStandardDraftAsync(Standard(Today.AddDays(-3), Today.AddDays(10)), Ct);
        var cow = await service.ApproveStandardAsync(cowDraft.Id, new(cowDraft.RowVersion), Ct);
        Assert.Equal(MilkQualityStandardStatus.Approved, cow.Status);
        Assert.Equal(cow.Id, (await service.GetEffectiveStandardAsync(MilkType.Cow, Today, Ct))!.Id);
        Assert.Null(await service.GetEffectiveStandardAsync(MilkType.Buffalo, Today, Ct));

        var overlapDraft = await service.CreateStandardDraftAsync(Standard(Today.AddDays(5), Today.AddDays(20)), Ct);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.ApproveStandardAsync(overlapDraft.Id,
            new(overlapDraft.RowVersion), Ct));

        var buffaloDraft = await service.CreateStandardDraftAsync(Standard(Today.AddDays(-3), Today.AddDays(10), MilkType.Buffalo), Ct);
        var buffalo = await service.ApproveStandardAsync(buffaloDraft.Id, new(buffaloDraft.RowVersion), Ct);
        Assert.Equal(buffalo.Id, (await service.GetEffectiveStandardAsync(MilkType.Buffalo, Today, Ct))!.Id);
    }

    [Fact]
    public async Task Draft_standard_updates_use_row_version_and_require_unit_for_density_limit()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture, fixture.TenantContext);
        var request = Standard(Today.AddDays(1));
        var draft = await service.CreateStandardDraftAsync(request, Ct);
        var updated = await service.UpdateStandardDraftAsync(draft.Id,
            request with { Notes = "reviewed limits", ExpectedRowVersion = draft.RowVersion }, Ct);
        Assert.Equal("reviewed limits", updated.Notes);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.UpdateStandardDraftAsync(draft.Id,
            request with { Notes = "stale update", ExpectedRowVersion = draft.RowVersion }, Ct));

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateStandardDraftAsync(
            request with { MinimumDensity = 1.01m }, Ct));
    }

    private static MilkQualityConfigurationService NewService(IdentityFixture fixture, TestTenantContext context) =>
        new(fixture.Db, context, new TenantMilkCollectionPermissionService(fixture.Db, context));

    private static MilkQualityStandardRequest Standard(DateOnly from, DateOnly? to = null, MilkType type = MilkType.Cow) =>
        new(type, from, to, MinimumFatPercentage: 3m, MaximumFatPercentage: 7m,
            MinimumSNFPercentage: 8m, Notes: "Tenant configured example limits");

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
