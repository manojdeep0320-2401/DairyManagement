using System.Security.Cryptography;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class MilkQualityWorkflowFeatureTests
{
    [Fact]
    public async Task Sample_and_test_retries_are_idempotent_and_retest_requires_owner_approval()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var collection = await AddCollectionAsync(fixture, owner.Id);
        var ownerService = NewService(fixture, fixture.TenantContext);

        var sampleRequest = new CreateMilkQualitySampleRequest(Guid.NewGuid(), collection.Id, "LAB-001", DateTimeOffset.UtcNow, "Morning sample");
        var sample = await ownerService.CreateSampleAsync(sampleRequest, Ct);
        var sampleReplay = await ownerService.CreateSampleAsync(sampleRequest, Ct);
        Assert.Equal(sample.Id, sampleReplay.Id);

        var testRequest = TestRequest(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var first = await ownerService.RecordTestAsync(sample.Id, testRequest, Ct);
        var storedTest = await fixture.Db.MilkQualityTestAttempts.AsNoTracking().Include(x => x.AdulterationTests)
            .SingleAsync(x => x.Id == first.Id, Ct);
        Assert.Equal(testRequest.TestedAtUtc.ToUniversalTime(), storedTest.TestedAtUtc);
        Assert.Equal(testRequest.TestMethod, storedTest.TestMethod);
        Assert.Equal(testRequest.DeviceId, storedTest.DeviceId);
        Assert.Equal(testRequest.AdulterationMethod, storedTest.AdulterationTests.Single().Method);
        Assert.Equal(owner.Id, storedTest.TestedBy);
        var firstReplay = await ownerService.RecordTestAsync(sample.Id, testRequest, Ct);
        Assert.Equal(first.Id, firstReplay.Id);
        Assert.Equal(MilkAdulterationResult.Negative, first.AdulterationResult);
        Assert.Equal(MilkQualityAssessmentStatus.NotConfigured, first.AssessmentStatus);

        var addedWaterRequest = new RecordMilkAdulterationTestRequest(Guid.NewGuid(), MilkAdulterationTestType.AddedWater,
            MilkAdulterationResult.Positive, "Freezing point test", DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
            "Flagged for manual review", "lab-report-001");
        var addedWater = await ownerService.RecordAdulterationTestAsync(sample.Id, first.Id, addedWaterRequest, Ct);
        var addedWaterReplay = await ownerService.RecordAdulterationTestAsync(sample.Id, first.Id, addedWaterRequest, Ct);
        Assert.Equal(addedWater.Id, addedWaterReplay.Id);
        Assert.Equal("lab-report-001", addedWater.EvidenceReference);
        await Assert.ThrowsAsync<OperationalOperationException>(() => ownerService.RecordAdulterationTestAsync(sample.Id,
            first.Id, addedWaterRequest with { IdempotencyKey = Guid.NewGuid() }, Ct));
        var qualityAlerts = await ownerService.SearchAlertsAsync(null, null, 1, 50, Ct);
        var positiveAlert = Assert.Single(qualityAlerts, x => x.Type == MilkQualityAlertType.PositiveAdulteration);
        Assert.Equal(addedWater.Id, positiveAlert.AssayId);

        var retest = await ownerService.RequestRetestAsync(sample.Id,
            new RequestMilkRetestRequest(Guid.NewGuid(), "Repeat because the first sample was near the cutoff."), Ct);
        Assert.Contains(retest.History!, x => x.Action == MilkQualityRetestHistoryAction.Requested);

        var manager = await fixture.CreateUserAsync("quality-reviewer@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerService = NewService(fixture, managerContext);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.ReviewRetestAsync(retest.Id,
            new ReviewMilkRetestRequest(true, "Approved for one repeat", retest.RowVersion), Ct));

        await new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext).GrantAsync(
            new TenantPermissionGrantRequest(manager.Id, TenantMilkCollectionPermission.QualityRetestApprove), Ct);
        var approved = await managerService.ReviewRetestAsync(retest.Id,
            new ReviewMilkRetestRequest(true, "Approved for one repeat", retest.RowVersion), Ct);
        Assert.Equal(MilkQualityRetestStatus.Approved, approved.Status);

        var second = await ownerService.RecordTestAsync(sample.Id, TestRequest(Guid.NewGuid(), DateTimeOffset.UtcNow), Ct);
        Assert.Equal(2, second.AttemptNumber);
        await Assert.ThrowsAsync<OperationalOperationException>(() => ownerService.RecordTestAsync(sample.Id,
            TestRequest(Guid.NewGuid(), DateTimeOffset.UtcNow), Ct));

        var details = (await ownerService.GetCollectionAsync(collection.Id, Ct))!;
        Assert.Equal(2, Assert.Single(details.Samples).Attempts.Count);
        Assert.Contains(details.RetestRequests.Single().History!, x => x.Action == MilkQualityRetestHistoryAction.Consumed);
    }

    [Fact]
    public async Task Decision_requires_exact_quantity_reconciliation_and_keeps_unpriced_accepted_milk_pending()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var collection = await AddCollectionAsync(fixture, owner.Id);
        var service = NewService(fixture, fixture.TenantContext);
        var sample = await service.CreateSampleAsync(new CreateMilkQualitySampleRequest(
            Guid.NewGuid(), collection.Id, "LAB-002", DateTimeOffset.UtcNow, null), Ct);
        var test = await service.RecordTestAsync(sample.Id, TestRequest(Guid.NewGuid(), DateTimeOffset.UtcNow), Ct);
        var staleCollectionVersion = Convert.ToBase64String(collection.RowVersion);

        var invalid = new RecordMilkQualityDecisionRequest(Guid.NewGuid(),
            [new MilkQualityDecisionAllocationRequest(test.Id, 6m)], 2m, 1m, "Split reviewed milk", null,
            Convert.ToBase64String(collection.RowVersion));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordDecisionAsync(collection.Id, invalid, Ct));

        var request = invalid with
        {
            IdempotencyKey = Guid.NewGuid(),
            HeldQuantityLitres = 2m
        };
        var decision = await service.RecordDecisionAsync(collection.Id, request, Ct);
        var replay = await service.RecordDecisionAsync(collection.Id, request, Ct);
        Assert.Equal(decision.Id, replay.Id);
        Assert.Equal(6m, decision.AcceptedQuantityLitres);
        Assert.Equal(2m, decision.RejectedQuantityLitres);
        Assert.Equal(2m, decision.HeldQuantityLitres);
        Assert.Equal(MilkQualityDecisionStatus.PartiallyAccepted, decision.Status);

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordDecisionAsync(collection.Id,
            request with { IdempotencyKey = Guid.NewGuid(), ExpectedCollectionRowVersion = staleCollectionVersion }, Ct));

        var persistedCollection = await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.Id == collection.Id, Ct);
        Assert.Equal(10m, persistedCollection.QuantityLitres);
        Assert.Equal(MilkPricingStatus.PendingPricing, persistedCollection.PricingStatus);
        Assert.Null(persistedCollection.RatePerLitre);
        Assert.Null(persistedCollection.TotalAmount);
        Assert.Empty(await fixture.Db.MilkQualityPriceSegments.AsNoTracking().ToListAsync(Ct));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordDecisionAsync(collection.Id,
            request with
            {
                IdempotencyKey = Guid.NewGuid(), RejectedQuantityLitres = -1m, HeldQuantityLitres = 5m,
                ExpectedCollectionRowVersion = Convert.ToBase64String(persistedCollection.RowVersion)
            }, Ct));
    }

    [Fact]
    public async Task Collector_quality_access_requires_permission_and_is_limited_to_assigned_collections()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var collectorUser = await fixture.CreateUserAsync("quality-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var otherUser = await fixture.CreateUserAsync("other-quality-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var collector = new Collector
        {
            TenantId = fixture.Tenant.Id, ApplicationUserId = collectorUser.Id, CollectorCode = "QC-001",
            FullName = "Quality Collector", MobileNumber = "9876500101", JoiningDate = DateOnly.FromDateTime(DateTime.UtcNow),
            EmploymentType = EmploymentType.Regular, CreatedBy = owner.Id
        };
        var otherCollector = new Collector
        {
            TenantId = fixture.Tenant.Id, ApplicationUserId = otherUser.Id, CollectorCode = "QC-002",
            FullName = "Other Collector", MobileNumber = "9876500102", JoiningDate = DateOnly.FromDateTime(DateTime.UtcNow),
            EmploymentType = EmploymentType.Regular, CreatedBy = owner.Id
        };
        fixture.Db.Collectors.AddRange(collector, otherCollector);
        await fixture.Db.SaveChangesAsync(Ct);
        var assignedCollection = await AddCollectionAsync(fixture, owner.Id, collector.Id);
        var otherCollection = await AddCollectionAsync(fixture, owner.Id, otherCollector.Id);
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        await permissions.GrantAsync(new TenantPermissionGrantRequest(collectorUser.Id,
            TenantMilkCollectionPermission.QualityRecordTests), Ct);

        var collectorContext = new TestTenantContext
        {
            TenantId = fixture.Tenant.Id, UserId = collectorUser.Id, IsCollector = true
        };
        var service = NewService(fixture, collectorContext);
        var sample = await service.CreateSampleAsync(new CreateMilkQualitySampleRequest(Guid.NewGuid(),
            assignedCollection.Id, "QC-ASSIGNED", DateTimeOffset.UtcNow, null), Ct);
        Assert.Equal(assignedCollection.Id, sample.MilkCollectionId);
        Assert.Null(await service.GetCollectionAsync(otherCollection.Id, Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateSampleAsync(
            new CreateMilkQualitySampleRequest(Guid.NewGuid(), otherCollection.Id, "QC-OTHER", DateTimeOffset.UtcNow, null), Ct));
    }

    [Fact]
    public async Task Quality_service_does_not_read_or_create_samples_for_another_tenant_collection()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var otherTenant = new Tenant
        {
            DairyName = "Other Dairy", TenantCode = "OTHER-QUALITY", OwnerName = "Other Owner", MobileNumber = "9000000099"
        };
        var otherFarmer = new Farmer
        {
            TenantId = otherTenant.Id, FarmerCode = "OTHER-Q-01", FullName = "Other Tenant Farmer",
            MobileNumber = "9111111100", Village = "Other Village", District = "Other District",
            State = "Haryana", Pincode = "132001", RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedBy = owner.Id
        };
        var otherCollection = new MilkCollection
        {
            TenantId = otherTenant.Id, FarmerId = otherFarmer.Id, CollectionDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CollectionTimeUtc = DateTimeOffset.UtcNow, ShiftType = ShiftType.Morning, MilkType = MilkType.Cow,
            QuantityLitres = 10m, FatPercentage = 4m, SNFPercentage = 8.5m,
            PricingStatus = MilkPricingStatus.PendingPricing, CollectionStatus = MilkCollectionStatus.Recorded,
            SyncStatus = MilkCollectionSyncStatus.ServerRecorded, ClientEntryId = Guid.NewGuid(),
            ServerReceivedAtUtc = DateTimeOffset.UtcNow, CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = owner.Id, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.Tenants.Add(otherTenant);
        fixture.TenantContext.IsPlatformAdmin = true;
        await fixture.Db.SaveChangesAsync(Ct);
        var otherOwner = await fixture.CreateUserAsync("other-owner@example.test", DairyRoles.Owner, otherTenant.Id);
        otherFarmer.CreatedBy = otherOwner.Id;
        otherCollection.CreatedBy = otherOwner.Id;
        fixture.Db.Farmers.Add(otherFarmer);
        fixture.Db.MilkCollections.Add(otherCollection);
        await fixture.Db.SaveChangesAsync(Ct);
        fixture.TenantContext.IsPlatformAdmin = false;

        var service = NewService(fixture, fixture.TenantContext);
        Assert.Null(await service.GetCollectionAsync(otherCollection.Id, Ct));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateSampleAsync(
            new CreateMilkQualitySampleRequest(Guid.NewGuid(), otherCollection.Id, "FOREIGN-Q-01", DateTimeOffset.UtcNow, null), Ct));
    }

    [Fact]
    public async Task Unit_mismatch_marks_test_incomplete_and_prevents_accepting_its_quantity()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var qualityPermissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var configuration = new MilkQualityConfigurationService(fixture.Db, fixture.TenantContext, qualityPermissions);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var draft = await configuration.CreateStandardDraftAsync(new MilkQualityStandardRequest(MilkType.Cow,
            day, null, MinimumFatPercentage: 3m, MaximumFatPercentage: 7m,
            MinimumDensity: 1.01m, MaximumDensity: 1.04m, DensityUnit: "g/mL"), Ct);
        await configuration.ApproveStandardAsync(draft.Id, new MilkQualityStandardApprovalRequest(draft.RowVersion), Ct);

        var collection = await AddCollectionAsync(fixture, owner.Id);
        var service = NewService(fixture, fixture.TenantContext);
        var sample = await service.CreateSampleAsync(new CreateMilkQualitySampleRequest(Guid.NewGuid(),
            collection.Id, "UNIT-MISMATCH", DateTimeOffset.UtcNow, null), Ct);
        var request = TestRequest(Guid.NewGuid(), DateTimeOffset.UtcNow) with
        {
            Density = 1.03m,
            DensityUnit = "kg/m3"
        };
        var test = await service.RecordTestAsync(sample.Id, request, Ct);
        Assert.Equal(MilkQualityAssessmentStatus.Incomplete, test.AssessmentStatus);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordDecisionAsync(collection.Id,
            new RecordMilkQualityDecisionRequest(Guid.NewGuid(), [new(test.Id, collection.QuantityLitres)],
                0m, 0m, "Review unit mismatch", null, Convert.ToBase64String(collection.RowVersion)), Ct));
    }

    private static MilkQualityService NewService(IdentityFixture fixture, TestTenantContext context) =>
        new(fixture.Db, context, new TenantMilkCollectionPermissionService(fixture.Db, context), new MilkRateCalculator(fixture.Db));

    private static RecordMilkQualityTestRequest TestRequest(Guid key, DateTimeOffset at) =>
        new(key, 4.2m, 8.6m, 5m, null, null, null, null, null,
            MilkAdulterationResult.Negative, "Rapid strip", "Analyzer", "device-test",
            DateTimeOffset.FromUnixTimeMilliseconds(at.ToUnixTimeMilliseconds()), null);

    private static async Task<MilkCollection> AddCollectionAsync(IdentityFixture fixture, string ownerId, Guid? collectorId = null)
    {
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id,
            FarmerCode = $"Q{Guid.NewGuid():N}"[..10],
            FullName = "Quality Test Farmer",
            MobileNumber = $"9{RandomNumberGenerator.GetInt32(100000000, 999999999)}",
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow), CreatedBy = ownerId
        };
        var collection = new MilkCollection
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, CollectorId = collectorId, CollectionDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CollectionTimeUtc = DateTimeOffset.UtcNow, ShiftType = ShiftType.Morning, MilkType = MilkType.Cow,
            QuantityLitres = 10m, FatPercentage = 4m, SNFPercentage = 8.5m,
            PricingStatus = MilkPricingStatus.PendingPricing, CollectionStatus = MilkCollectionStatus.Recorded,
            SyncStatus = MilkCollectionSyncStatus.ServerRecorded, ClientEntryId = Guid.NewGuid(),
            ServerReceivedAtUtc = DateTimeOffset.UtcNow, CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = ownerId, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.Farmers.Add(farmer);
        fixture.Db.MilkCollections.Add(collection);
        await fixture.Db.SaveChangesAsync(Ct);
        return collection;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
