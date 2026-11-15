using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit;

namespace DairyManagement.Tests;

public sealed class MilkCollectionFeatureTests
{
    [Fact]
    public async Task Collection_requires_tenant_rules_and_validates_hard_quality_limits()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var tenant = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var service = NewService(fixture, tenant);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0001", "Asha Devi");
        var request = Request(farmer.Id, Today(), 10m, 4m, 8.5m);

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(request, TestContext.Current.CancellationToken));
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(request with { FatPercentage = 1.5m }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Valid_collection_is_unpriced_and_uses_server_timestamps_and_audit()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var service = NewService(fixture, new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id });
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0002", "Ravi Kumar");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);

        var created = await service.CreateAsync(Request(farmer.Id, Today(), 12.375m, 4.25m, 8.75m), TestContext.Current.CancellationToken);

        Assert.False(created.AlreadyProcessed);
        Assert.Equal(MilkPricingStatus.PendingPricing, created.Collection.PricingStatus);
        Assert.Null(created.Collection.RatePerLitre);
        Assert.Null(created.Collection.TotalAmount);
        Assert.Equal(MilkCollectionStatus.Recorded, created.Collection.CollectionStatus);
        Assert.Equal(fixture.Tenant.Id, created.Collection.TenantId);
        Assert.True(created.Collection.ServerReceivedAtUtc <= DateTimeOffset.UtcNow);
        Assert.Null(created.Collection.ClientCreatedAtUtc);
        Assert.True(await fixture.Db.OperationalAuditLogs.AnyAsync(x => x.EntityType == "MilkCollection"
            && x.EntityId == created.Collection.Id && x.ActionName == "CollectionRecorded", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Unusual_reading_is_saved_for_review_and_duplicate_client_id_is_idempotent()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var service = NewService(fixture, new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id });
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0003", "Meera Singh");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var request = Request(farmer.Id, Today(), 65m, 7m, 8.5m);

        var first = await service.CreateAsync(request, TestContext.Current.CancellationToken);
        var retry = await service.CreateAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(MilkCollectionStatus.RequiresReview, first.Collection.CollectionStatus);
        Assert.Contains("review threshold", first.Collection.ReviewReasons, StringComparison.OrdinalIgnoreCase);
        Assert.True(retry.AlreadyProcessed);
        Assert.Equal(first.Collection.Id, retry.Collection.Id);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(
            request with { QuantityLitres = 66m }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Collector_can_create_only_as_own_profile_and_on_assigned_route()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var collectorUser = await fixture.CreateUserAsync("milk-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var collectorService = new CollectorService(fixture.Db, managerContext, fixture.Users);
        var routeService = new RouteService(fixture.Db, managerContext);
        var collector = await collectorService.CreateAsync(new CreateCollectorRequest("Collector One", null, "9876543201", null,
            null, null, null, null, null, Today(), EmploymentType.Regular, null, collectorUser.Id), TestContext.Current.CancellationToken);
        var route = await routeService.CreateAsync(new CreateRouteRequest("Milk route", null), TestContext.Current.CancellationToken);
        var village = await new VillageService(fixture.Db, managerContext).CreateAsync(
            new CreateVillageRequest("Rampur", "Karnal", "Haryana"), TestContext.Current.CancellationToken);
        await routeService.SetVillageAsync(route.Id, new RouteVillageRequest(village.Id, 1), TestContext.Current.CancellationToken);
        await new CollectorRouteAssignmentService(fixture.Db, managerContext).CreateAsync(
            new CreateCollectorRouteAssignmentRequest(collector.Id, route.Id, ShiftType.Morning, Today(), null), TestContext.Current.CancellationToken);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0004", "Sunita Devi", "Rampur", "Karnal", "Haryana");
        await NewService(fixture, managerContext).SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var collectorContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = collectorUser.Id, IsCollector = true };
        var service = NewService(fixture, collectorContext);
        var request = Request(farmer.Id, Today(), 9m, 4m, 8.5m) with { ShiftType = ShiftType.Morning };

        var created = await service.CreateAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(collector.Id, created.Collection.CollectorId);
        Assert.Equal(route.Id, created.Collection.RouteId);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync(
            request with { CollectorId = Guid.NewGuid(), ClientEntryId = Guid.NewGuid() }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Inactive_and_cross_tenant_farmers_are_not_collectable()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var tenantOneContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id };
        var service = NewService(fixture, tenantOneContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0005", "Inactive Farmer");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);

        var tenantOneCollection = await service.CreateAsync(Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken);
        var secondTenant = new Tenant { DairyName = "Other Dairy", TenantCode = "TEST-02", OwnerName = "Other Owner", MobileNumber = "9000000012" };
        fixture.Db.Tenants.Add(secondTenant);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var secondOwner = await fixture.CreateUserAsync("second-owner@example.test", DairyRoles.Owner, secondTenant.Id);
        fixture.TenantContext.TenantId = secondTenant.Id;
        fixture.TenantContext.UserId = secondOwner.Id;
        var secondTenantService = NewService(fixture, fixture.TenantContext);
        await secondTenantService.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        Assert.Null(await secondTenantService.GetAsync(tenantOneCollection.Collection.Id, TestContext.Current.CancellationToken));
        Assert.Equal(0, (await secondTenantService.SearchAsync(null, null, null, null, null, null, null, null,
            null, "date", true, 1, 25, TestContext.Current.CancellationToken)).TotalCount);
        await Assert.ThrowsAsync<OperationalOperationException>(() => secondTenantService.CreateAsync(
            Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken));

        fixture.TenantContext.TenantId = fixture.Tenant.Id;
        fixture.TenantContext.UserId = owner.Id;
        farmer.IsActive = false;
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(
            Request(farmer.Id, Today(), 10m, 4m, 8.5m) with { ClientEntryId = Guid.NewGuid() }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Owner_correction_applies_with_reason_and_keeps_before_and_after_values()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await GrantPermissionAsync(fixture, fixture.TenantContext, owner.Id, TenantMilkCollectionPermission.CorrectCollections);
        var service = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0006", "Correction Farmer");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var created = await service.CreateAsync(Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken);
        var correctionService = new MilkCollectionCorrectionService(fixture.Db, fixture.TenantContext, service);

        var result = await correctionService.RequestAsync(created.Collection.Id,
            CorrectionRequest(created.Collection, "Scale reading was entered incorrectly", 11m), TestContext.Current.CancellationToken);

        Assert.True(result.AppliedImmediately);
        Assert.Equal(MilkCollectionCorrectionStatus.Applied, result.Correction.Status);
        Assert.Equal(10m, result.Correction.BeforeValues.QuantityLitres);
        Assert.Equal(11m, result.Correction.ProposedValues.QuantityLitres);
        var current = await service.GetAsync(created.Collection.Id, TestContext.Current.CancellationToken);
        Assert.Equal(11m, current?.QuantityLitres);
        Assert.Equal(MilkCollectionStatus.Corrected, current?.CollectionStatus);
        Assert.NotEqual(created.Collection.RowVersion, current?.RowVersion);
        var history = await correctionService.HistoryAsync(created.Collection.Id, TestContext.Current.CancellationToken);
        Assert.Single(history);
        Assert.Equal("Scale reading was entered incorrectly", history[0].Reason);
    }

    [Fact]
    public async Task Manager_correction_waits_for_owner_and_stale_request_cannot_overwrite_newer_values()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await GrantPermissionAsync(fixture, fixture.TenantContext, owner.Id, TenantMilkCollectionPermission.CorrectCollections);
        var ownerService = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0007", "Review Farmer");
        await ownerService.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var created = await ownerService.CreateAsync(Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken);
        var manager = await fixture.CreateUserAsync("correction-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerService = NewService(fixture, managerContext);
        var managerCorrections = new MilkCollectionCorrectionService(fixture.Db, managerContext, managerService);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerCorrections.RequestAsync(created.Collection.Id,
            CorrectionRequest(created.Collection, "No explicit permission yet", 11m), TestContext.Current.CancellationToken));
        await GrantPermissionAsync(fixture, fixture.TenantContext, manager.Id, TenantMilkCollectionPermission.CorrectCollections);
        var pending = await managerCorrections.RequestAsync(created.Collection.Id,
            CorrectionRequest(created.Collection, "Collector confirmed the corrected amount", 12m), TestContext.Current.CancellationToken);
        Assert.False(pending.AppliedImmediately);
        Assert.Equal(MilkCollectionCorrectionStatus.PendingApproval, pending.Correction.Status);
        Assert.Equal(10m, (await ownerService.GetAsync(created.Collection.Id, TestContext.Current.CancellationToken))?.QuantityLitres);
        Assert.Equal(MilkCollectionCorrectionStatus.PendingApproval,
            Assert.Single(await new MilkCollectionCorrectionService(fixture.Db, fixture.TenantContext, ownerService)
                .HistoryAsync(created.Collection.Id, TestContext.Current.CancellationToken)).Status);

        var ownerCorrections = new MilkCollectionCorrectionService(fixture.Db, fixture.TenantContext, ownerService);
        var approved = await ownerCorrections.ApproveAsync(pending.Correction.Id,
            new ReviewMilkCollectionCorrectionRequest("Verified with the collector log"), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionCorrectionStatus.Applied, approved?.Correction.Status);
        Assert.Equal(12m, (await ownerService.GetAsync(created.Collection.Id, TestContext.Current.CancellationToken))?.QuantityLitres);

        var afterApproval = await ownerService.GetAsync(created.Collection.Id, TestContext.Current.CancellationToken);
        Assert.NotNull(afterApproval);
        var stalePending = await managerCorrections.RequestAsync(created.Collection.Id,
            CorrectionRequest(afterApproval, "Second manager request before owner update", 14m), TestContext.Current.CancellationToken);
        var directOwnerCorrection = await new MilkCollectionCorrectionService(fixture.Db, fixture.TenantContext, ownerService)
            .RequestAsync(created.Collection.Id, CorrectionRequest(afterApproval, "Owner verified a new scale reading", 13m), TestContext.Current.CancellationToken);
        Assert.True(directOwnerCorrection.AppliedImmediately);
        await Assert.ThrowsAsync<OperationalOperationException>(() => ownerCorrections.ApproveAsync(
            stalePending.Correction.Id, new ReviewMilkCollectionCorrectionRequest("Stale request"), TestContext.Current.CancellationToken));
        Assert.True(await ownerCorrections.RejectAsync(stalePending.Correction.Id,
            new ReviewMilkCollectionCorrectionRequest("Superseded by an Owner correction"), TestContext.Current.CancellationToken));
        Assert.Equal(13m, (await ownerService.GetAsync(created.Collection.Id, TestContext.Current.CancellationToken))?.QuantityLitres);
    }

    [Fact]
    public async Task Settled_collection_and_collector_cannot_be_corrected()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await GrantPermissionAsync(fixture, fixture.TenantContext, owner.Id, TenantMilkCollectionPermission.CorrectCollections);
        var ownerService = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0008", "Settled Farmer");
        await ownerService.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var created = await ownerService.CreateAsync(Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken);
        var collection = await fixture.Db.MilkCollections.SingleAsync(x => x.Id == created.Collection.Id, TestContext.Current.CancellationToken);
        collection.CollectionStatus = MilkCollectionStatus.Settled;
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var correctionService = new MilkCollectionCorrectionService(fixture.Db, fixture.TenantContext, ownerService);
        await Assert.ThrowsAsync<OperationalOperationException>(() => correctionService.RequestAsync(collection.Id,
            CorrectionRequest(created.Collection, "Attempted change after settlement", 11m), TestContext.Current.CancellationToken));

        var collectorContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsCollector = true };
        var collectorService = new MilkCollectionCorrectionService(fixture.Db, collectorContext, ownerService);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => collectorService.RequestAsync(collection.Id,
            CorrectionRequest(created.Collection, "Collector is not permitted to correct", 11m), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Multiple_same_shift_collections_remain_separate_transactions()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var service = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0013", "Multiple Entry Farmer");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);

        var first = await service.CreateAsync(Request(farmer.Id, Today(), 8m, 4m, 8.5m), TestContext.Current.CancellationToken);
        var second = await service.CreateAsync(Request(farmer.Id, Today(), 9m, 4.1m, 8.6m), TestContext.Current.CancellationToken);

        Assert.NotEqual(first.Collection.Id, second.Collection.Id);
        Assert.Equal(first.Collection.CollectionDate, second.Collection.CollectionDate);
        Assert.Equal(first.Collection.ShiftType, second.Collection.ShiftType);
        Assert.Equal(2, await fixture.Db.MilkCollections.CountAsync(x => x.FarmerId == farmer.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Tenant_GPS_policy_requires_explicit_unavailable_status_and_hides_coordinates_without_permission()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0014", "GPS Policy Farmer");
        var required = Rules() with
        {
            GpsPolicy = TenantGpsPolicy.RequireWhenAvailable,
            MaximumGpsAccuracyMeters = 50m,
            GpsRetentionDays = 30
        };
        var firstSettings = await service.SaveSettingsAsync(required, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(
            Request(farmer.Id, Today(), 8m, 4m, 8.5m), TestContext.Current.CancellationToken));
        var denied = await service.CreateAsync(Request(farmer.Id, Today(), 8m, 4m, 8.5m) with
        {
            LocationCaptureStatus = GpsCaptureStatus.PermissionDenied
        }, TestContext.Current.CancellationToken);
        Assert.Equal(GpsCaptureStatus.PermissionDenied,
            (await fixture.Db.MilkCollections.SingleAsync(x => x.Id == denied.Collection.Id, TestContext.Current.CancellationToken)).LocationCaptureStatus);

        var inaccurate = await service.CreateAsync(Request(farmer.Id, Today(), 9m, 4m, 8.5m) with
        {
            Latitude = 29.6857m, Longitude = 76.9905m, LocationAccuracyMeters = 75m,
            LocationCapturedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1)
        }, TestContext.Current.CancellationToken);
        var saved = await fixture.Db.MilkCollections.SingleAsync(x => x.Id == inaccurate.Collection.Id, TestContext.Current.CancellationToken);
        Assert.Equal(GpsCaptureStatus.Inaccurate, saved.LocationCaptureStatus);
        Assert.Equal(29.6857m, saved.Latitude);
        Assert.Null((await service.GetAsync(saved.Id, TestContext.Current.CancellationToken))?.Latitude);

        await GrantPermissionAsync(fixture, fixture.TenantContext, owner.Id, TenantMilkCollectionPermission.ViewGps);
        Assert.Equal(29.6857m, (await service.GetAsync(saved.Id, TestContext.Current.CancellationToken))?.Latitude);

        var strict = await service.SaveSettingsAsync(required with { GpsPolicy = TenantGpsPolicy.Strict }, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateAsync(
            Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken));
        var validStrict = Request(farmer.Id, Today(), 11m, 4m, 8.5m) with
        {
            Latitude = 29.6858m, Longitude = 76.9906m, LocationAccuracyMeters = 20m,
            LocationCapturedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
            LocationCaptureStatus = GpsCaptureStatus.Captured, GpsPolicyRevision = strict.GpsPolicyRevision
        };
        var sync = new MilkCollectionSyncService(fixture.Db, fixture.TenantContext, service);
        var conflict = await sync.SyncAsync(new SyncMilkCollectionsRequest([validStrict with
        {
            ClientEntryId = Guid.NewGuid(), GpsPolicyRevision = firstSettings.GpsPolicyRevision
        }]), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionSyncOutcome.Conflict, Assert.Single(conflict.Results).Outcome);

        var accepted = await service.CreateAsync(validStrict, TestContext.Current.CancellationToken);
        Assert.Equal(GpsCaptureStatus.Captured, accepted.Collection.LocationCaptureStatus);
        Assert.Equal(strict.GpsPolicyRevision, accepted.Collection.GpsPolicyRevision);
    }

    [Fact]
    public async Task Settled_adjustment_is_approved_as_a_separate_record_without_mutating_original()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await GrantPermissionAsync(fixture, fixture.TenantContext, owner.Id, TenantMilkCollectionPermission.CorrectCollections);
        var ownerService = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0015", "Adjustment Farmer");
        await ownerService.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var created = await ownerService.CreateAsync(Request(farmer.Id, Today(), 10m, 4m, 8.5m), TestContext.Current.CancellationToken);
        var collection = await fixture.Db.MilkCollections.SingleAsync(x => x.Id == created.Collection.Id, TestContext.Current.CancellationToken);
        collection.CollectionStatus = MilkCollectionStatus.Settled;
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var manager = await fixture.CreateUserAsync("adjustment-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        await GrantPermissionAsync(fixture, fixture.TenantContext, manager.Id, TenantMilkCollectionPermission.CorrectCollections);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerAdjustments = new MilkCollectionAdjustmentService(fixture.Db, managerContext);
        var pending = await managerAdjustments.RequestAsync(collection.Id, new MilkCollectionAdjustmentRequest(
            "Scale calibration adjustment", created.Collection.RowVersion, farmer.Id, Today(), ShiftType.Morning,
            MilkType.Cow, 12m, 4.2m, 8.6m, null, null), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionAdjustmentStatus.PendingApproval, pending.Adjustment.Status);
        Assert.Equal(10m, (await fixture.Db.MilkCollections.SingleAsync(x => x.Id == collection.Id, TestContext.Current.CancellationToken)).QuantityLitres);

        var ownerAdjustments = new MilkCollectionAdjustmentService(fixture.Db, fixture.TenantContext);
        var approved = await ownerAdjustments.ApproveAsync(pending.Adjustment.Id,
            new ReviewMilkCollectionCorrectionRequest("Verified against signed settlement sheet"), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionAdjustmentStatus.Approved, approved?.Adjustment.Status);
        Assert.Equal(10m, (await fixture.Db.MilkCollections.SingleAsync(x => x.Id == collection.Id, TestContext.Current.CancellationToken)).QuantityLitres);
        Assert.Equal(12m, approved!.Adjustment.ProposedValues.QuantityLitres);
    }

    [Fact]
    public async Task GPS_retention_scrubs_coordinates_and_writes_audit_without_deleting_collection()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var service = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0016", "Retention Farmer");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var request = Request(farmer.Id, Today(), 7m, 4m, 8.5m) with
        {
            Latitude = 29.6857m, Longitude = 76.9905m, LocationAccuracyMeters = 15m,
            LocationCapturedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-2)
        };
        var created = await service.CreateAsync(request, TestContext.Current.CancellationToken);
        var collection = await fixture.Db.MilkCollections.SingleAsync(x => x.Id == created.Collection.Id, TestContext.Current.CancellationToken);
        collection.ServerReceivedAtUtc = DateTimeOffset.UtcNow.AddDays(-100);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var scrubbedCount = await new LocationRetentionService(fixture.DbOptions).ScrubExpiredGpsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, scrubbedCount);
        await fixture.Db.Entry(collection).ReloadAsync(TestContext.Current.CancellationToken);
        var retainedFinancialRow = await fixture.Db.MilkCollections.SingleAsync(x => x.Id == collection.Id, TestContext.Current.CancellationToken);
        Assert.Equal(7m, retainedFinancialRow.QuantityLitres);
        Assert.Null(retainedFinancialRow.Latitude);
        Assert.Null(retainedFinancialRow.Longitude);
        Assert.Equal(GpsCaptureStatus.RetentionExpired, retainedFinancialRow.LocationCaptureStatus);
        Assert.True(await fixture.Db.MilkCollectionLocationScrubAudits.AnyAsync(x => x.MilkCollectionId == collection.Id,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Collection_permissions_are_owner_managed_tenant_scoped_and_revocable()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var manager = await fixture.CreateUserAsync("permissions-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var ownerPermissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        await ownerPermissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id,
            TenantMilkCollectionPermission.CorrectCollections), TestContext.Current.CancellationToken);
        var managerPermissions = new TenantMilkCollectionPermissionService(fixture.Db,
            new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true });

        Assert.True(await managerPermissions.HasAsync(TenantMilkCollectionPermission.CorrectCollections, TestContext.Current.CancellationToken));
        var listed = await ownerPermissions.ListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(manager.Id, Assert.Single(listed).UserId);
        await ownerPermissions.RevokeAsync(listed[0].Id, TestContext.Current.CancellationToken);
        Assert.False(await managerPermissions.HasAsync(TenantMilkCollectionPermission.CorrectCollections, TestContext.Current.CancellationToken));
        Assert.Empty(await ownerPermissions.ListAsync(TestContext.Current.CancellationToken));

        var otherTenant = new Tenant { DairyName = "Other Permissions Dairy", TenantCode = "PERM-02",
            OwnerName = "Other Owner", MobileNumber = "9000000002" };
        fixture.Db.Tenants.Add(otherTenant);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var otherUser = await fixture.CreateUserAsync("other-permissions-manager@example.test", DairyRoles.Manager, otherTenant.Id);
        await Assert.ThrowsAsync<OperationalOperationException>(() => ownerPermissions.GrantAsync(
            new TenantPermissionGrantRequest(otherUser.Id, TenantMilkCollectionPermission.ViewGps), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Offline_sync_is_idempotent_preserves_GPS_and_returns_conflicts_per_entry()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var tenant = fixture.TenantContext;
        var collections = NewService(fixture, tenant);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0009", "Offline Farmer");
        await collections.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var request = Request(farmer.Id, Today(), 14.125m, 4.25m, 8.75m) with
        {
            Latitude = 29.6857m,
            Longitude = 76.9905m,
            LocationAccuracyMeters = 18.5m,
            LocationCapturedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-2),
            DeviceId = "device-test-01",
            ClientCreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-3)
        };
        var sync = new MilkCollectionSyncService(fixture.Db, tenant, collections);

        var first = await sync.SyncAsync(new SyncMilkCollectionsRequest([request]), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionSyncOutcome.Accepted, Assert.Single(first.Results).Outcome);
        var stored = await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.ClientEntryId == request.ClientEntryId,
            TestContext.Current.CancellationToken);
        Assert.Equal(request.FarmerId, stored.FarmerId);
        Assert.Equal(request.CollectionDate, stored.CollectionDate);
        Assert.Equal(request.ShiftType, stored.ShiftType);
        Assert.Equal(request.MilkType, stored.MilkType);
        Assert.Equal(request.QuantityLitres, stored.QuantityLitres);
        Assert.Equal(request.FatPercentage, stored.FatPercentage);
        Assert.Equal(request.SNFPercentage, stored.SNFPercentage);
        Assert.Equal(request.CollectorId, stored.CollectorId);
        Assert.Equal(request.RouteId, stored.RouteId);
        Assert.Equal(request.Latitude, stored.Latitude);
        Assert.Equal(request.Longitude, stored.Longitude);
        Assert.Equal(request.LocationAccuracyMeters, stored.LocationAccuracyMeters);
        Assert.Equal(NormalizePersistedTimestamp(request.LocationCapturedAtUtc), stored.LocationCapturedAtUtc);
        Assert.Equal(request.DeviceId, stored.DeviceId);
        Assert.Equal(NormalizePersistedTimestamp(request.ClientCreatedAtUtc), stored.ClientCreatedAtUtc);

        var retry = await sync.SyncAsync(new SyncMilkCollectionsRequest([request]), TestContext.Current.CancellationToken);
        var retryResult = Assert.Single(retry.Results);
        Assert.True(retryResult.Outcome == MilkCollectionSyncOutcome.AlreadyProcessed, retryResult.Message);
        var status = await sync.GetStatusAsync([request.ClientEntryId], TestContext.Current.CancellationToken);
        Assert.Equal(stored.Id, Assert.Single(status.Results).CollectionId);

        var conflict = await sync.SyncAsync(new SyncMilkCollectionsRequest([request with { QuantityLitres = 15m }]),
            TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionSyncOutcome.Conflict, Assert.Single(conflict.Results).Outcome);

        var badGps = await sync.SyncAsync(new SyncMilkCollectionsRequest([request with
        {
            ClientEntryId = Guid.NewGuid(), Latitude = 91m
        }]), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionSyncOutcome.Rejected, Assert.Single(badGps.Results).Outcome);
    }

    [Fact]
    public async Task Collector_offline_farmer_cache_contains_only_assigned_route_villages()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var ownerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var collectorUser = await fixture.CreateUserAsync("cache-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var collector = await new CollectorService(fixture.Db, ownerContext, fixture.Users).CreateAsync(
            new CreateCollectorRequest("Cache Collector", null, "9876543210", null, null, null, null, null,
                null, Today(), EmploymentType.Regular, null, collectorUser.Id), TestContext.Current.CancellationToken);
        var routes = new RouteService(fixture.Db, ownerContext);
        var route = await routes.CreateAsync(new CreateRouteRequest("Cache route", null), TestContext.Current.CancellationToken);
        var village = await new VillageService(fixture.Db, ownerContext).CreateAsync(
            new CreateVillageRequest("Rampur", "Karnal", "Haryana"), TestContext.Current.CancellationToken);
        await routes.SetVillageAsync(route.Id, new RouteVillageRequest(village.Id, 1), TestContext.Current.CancellationToken);
        await new CollectorRouteAssignmentService(fixture.Db, ownerContext).CreateAsync(
            new CreateCollectorRouteAssignmentRequest(collector.Id, route.Id, ShiftType.Morning, Today(), null),
            TestContext.Current.CancellationToken);
        var assigned = await AddFarmerAsync(fixture, owner.Id, "FAR0010", "Assigned Farmer");
        var outside = await AddFarmerAsync(fixture, owner.Id, "FAR0011", "Outside Farmer", "Other", "Karnal", "Haryana");
        var collectorContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = collectorUser.Id, IsCollector = true };
        var service = NewService(fixture, collectorContext);
        await NewService(fixture, ownerContext).SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);

        var cached = await service.GetOfflineFarmersAsync(Today(), 5000, TestContext.Current.CancellationToken);

        Assert.Contains(cached, item => item.Id == assigned.Id);
        Assert.DoesNotContain(cached, item => item.Id == outside.Id);
    }

    [Fact]
    public async Task Sync_batch_isolates_rejected_entry_and_daily_summary_uses_saved_rows()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture, fixture.TenantContext);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "FAR0012", "Batch Farmer");
        await service.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var invalid = Request(farmer.Id, Today(), 0m, 4m, 8.5m);
        var valid = Request(farmer.Id, Today(), 21.5m, 4m, 8.5m);
        var sync = new MilkCollectionSyncService(fixture.Db, fixture.TenantContext, service);

        var response = await sync.SyncAsync(new SyncMilkCollectionsRequest([invalid, valid]), TestContext.Current.CancellationToken);
        Assert.Equal(MilkCollectionSyncOutcome.Rejected, response.Results[0].Outcome);
        Assert.Equal(MilkCollectionSyncOutcome.Accepted, response.Results[1].Outcome);
        Assert.NotNull(response.Results[1].ServerReceivedAtUtc);
        var summary = await service.GetDailySummaryAsync(Today(), TestContext.Current.CancellationToken);
        Assert.Equal(1, summary.CollectionCount);
        Assert.Equal(21.5m, summary.TotalQuantityLitres);
        Assert.Equal(1, summary.PendingPricingCount);
    }

    private static MilkCollectionService NewService(IdentityFixture fixture, TestTenantContext tenant) =>
        new(fixture.Db, tenant, new MilkRateCalculator(fixture.Db));

    private static Task GrantPermissionAsync(IdentityFixture fixture, TestTenantContext ownerContext,
        string targetUserId, TenantMilkCollectionPermission permission) =>
        new TenantMilkCollectionPermissionService(fixture.Db, ownerContext)
            .GrantAsync(new TenantPermissionGrantRequest(targetUserId, permission), TestContext.Current.CancellationToken);

    private static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata")).DateTime);

    private static CreateMilkCollectionRequest Request(Guid farmerId, DateOnly day, decimal quantity, decimal fat, decimal snf) =>
        new(farmerId, day, ShiftType.Morning, MilkType.Cow, quantity, fat, snf, null, null, Guid.NewGuid());

    private static DateTimeOffset? NormalizePersistedTimestamp(DateTimeOffset? value)
    {
        if (!value.HasValue) return null;
        var converter = new DateTimeOffsetToBinaryConverter();
        var utc = value.Value.ToUniversalTime();
        return converter.ConvertFromProviderTyped(converter.ConvertToProviderTyped(utc));
    }

    private static CreateMilkCollectionCorrectionRequest CorrectionRequest(MilkCollectionDetails item, string reason, decimal quantity) =>
        new(reason, item.RowVersion, item.FarmerId, item.CollectionDate, item.ShiftType, item.MilkType,
            quantity, item.FatPercentage, item.SNFPercentage, item.CollectorId, item.RouteId);

    private static MilkCollectionSettingsRequest Rules() => new("Asia/Kolkata", 3, 0,
        2m, 8m, 3m, 6m, 7m, 12m, 8m, 10m, 60m,
        TenantGpsPolicy.Optional, null, 90);

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string createdBy, string farmerCode,
        string name, string village = "Rampur", string district = "Karnal", string state = "Haryana")
    {
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id,
            FarmerCode = farmerCode,
            FullName = name,
            MobileNumber = $"+91987654{farmerCode[^2..]}00",
            Village = village,
            District = district,
            State = state,
            Pincode = "132001",
            RegistrationDate = Today(),
            CreatedBy = createdBy
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }
}
