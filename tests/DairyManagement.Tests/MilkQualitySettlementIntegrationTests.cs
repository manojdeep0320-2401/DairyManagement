using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class MilkQualitySettlementIntegrationTests
{
    [Fact]
    public async Task Mandatory_testing_blocks_missing_results_while_optional_policy_allows_untested_settlement()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var qualityPermissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var configuration = new MilkQualityConfigurationService(fixture.Db, fixture.TenantContext, qualityPermissions);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var history = await configuration.GetConfigurationHistoryAsync(Ct);
        var requiredPolicy = await configuration.CreateConfigurationVersionAsync(
            new TenantQualityConfigurationRequest(today, true, Assert.Single(history).RowVersion), Ct);

        var requiredFarmer = await AddFarmerAsync(fixture, owner.Id, "Q-REQUIRED");
        var requiredCollection = await AddCollectionAsync(fixture, requiredFarmer, owner.Id, today, 100m);
        var settlements = NewSettlementService(fixture);
        var blockedDraft = await settlements.CreateOrRefreshDraftAsync(requiredFarmer.Id, today, Ct);
        Assert.Contains(blockedDraft.Blockers, x => x.CollectionId == requiredCollection.Id
            && x.Reason.Contains("Required quality test", StringComparison.OrdinalIgnoreCase));
        await Assert.ThrowsAsync<OperationalOperationException>(() => settlements.FinalizeAsync(blockedDraft.Id, blockedDraft.RowVersion, Ct));

        var nextDay = today.AddDays(1);
        await configuration.CreateConfigurationVersionAsync(
            new TenantQualityConfigurationRequest(nextDay, false, requiredPolicy.RowVersion), Ct);
        var optionalFarmer = await AddFarmerAsync(fixture, owner.Id, "Q-OPTIONAL");
        var optionalCollection = await AddCollectionAsync(fixture, optionalFarmer, owner.Id, nextDay, 100m);
        var optionalDraft = await settlements.CreateOrRefreshDraftAsync(optionalFarmer.Id, nextDay, Ct);
        var optionalLine = Assert.Single(optionalDraft.Lines);
        Assert.Equal(optionalCollection.Id, optionalLine.MilkCollectionId);

        var finalized = await settlements.FinalizeAsync(optionalDraft.Id, optionalDraft.RowVersion, Ct);
        Assert.Equal(FarmerSettlementStatus.Finalized, finalized.Status);
    }

    [Fact]
    public async Task Partial_quality_acceptance_prices_test_values_and_only_settles_accepted_quantity()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var chartStart = DateTimeOffset.UtcNow.AddDays(-1);
        var chart = new MilkRateChart
        {
            TenantId = fixture.Tenant.Id, ChartCode = "QUALITY-FAT", ChartName = "Quality fat pricing",
            MilkType = MilkType.Cow, PricingMethod = MilkPricingMethod.FatBased,
            EffectiveFromUtc = chartStart, Status = MilkRateChartStatus.Active,
            CreatedBy = owner.Id, UpdatedBy = owner.Id, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        chart.Details.Add(new MilkRateChartDetail
        {
            TenantId = fixture.Tenant.Id, MilkRateChartId = chart.Id, SortOrder = 0,
            FatValue = 4.2m, RatePerLitre = 40.50m
        });
        fixture.Db.TenantMilkPricingSettings.Add(new TenantMilkPricingSettings
        {
            TenantId = fixture.Tenant.Id, CowPricingMethod = MilkPricingMethod.FatBased, UpdatedBy = owner.Id
        });
        fixture.Db.MilkRateCharts.Add(chart);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "Q-PARTIAL");
        var collection = await AddCollectionAsync(fixture, farmer, owner.Id, day, null);
        await fixture.Db.SaveChangesAsync(Ct);

        var quality = NewQualityService(fixture);
        var sample = await quality.CreateSampleAsync(new CreateMilkQualitySampleRequest(
            Guid.NewGuid(), collection.Id, "Q-PARTIAL-001", DateTimeOffset.UtcNow, null), Ct);
        var test = await quality.RecordTestAsync(sample.Id, TestRequest(Guid.NewGuid()), Ct);
        var request = new RecordMilkQualityDecisionRequest(Guid.NewGuid(), [new(test.Id, 6m)],
            RejectedQuantityLitres: 4m, HeldQuantityLitres: 0m,
            Reason: "Rejected portion separated after testing", RetestRequestId: null,
            ExpectedCollectionRowVersion: Convert.ToBase64String(collection.RowVersion));

        var decision = await quality.RecordDecisionAsync(collection.Id, request, Ct);
        Assert.Equal(6m, decision.AcceptedQuantityLitres);
        Assert.Equal(MilkPricingStatus.Priced,
            (await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.Id == collection.Id, Ct)).PricingStatus);
        var pricedCollection = await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.Id == collection.Id, Ct);
        Assert.Equal(243m, pricedCollection.TotalAmount);
        Assert.Equal(1, await fixture.Db.MilkQualityPriceSegments.CountAsync(x => x.TenantId == fixture.Tenant.Id
            && x.MilkQualityDecisionId == decision.Id, Ct));

        var ledgerCount = await fixture.Db.FarmerLedgerEntries.CountAsync(x => x.TenantId == fixture.Tenant.Id
            && (x.SourceType == FarmerLedgerSourceType.MilkQualityDecision || x.SourceType == FarmerLedgerSourceType.MilkQualityPricing), Ct);
        var replay = await quality.RecordDecisionAsync(collection.Id, request, Ct);
        Assert.Equal(decision.Id, replay.Id);
        Assert.Equal(ledgerCount, await fixture.Db.FarmerLedgerEntries.CountAsync(x => x.TenantId == fixture.Tenant.Id
            && (x.SourceType == FarmerLedgerSourceType.MilkQualityDecision || x.SourceType == FarmerLedgerSourceType.MilkQualityPricing), Ct));

        var settlements = NewSettlementService(fixture);
        var draft = await settlements.CreateOrRefreshDraftAsync(farmer.Id, day, Ct);
        var line = Assert.Single(draft.Lines);
        Assert.Equal(collection.Id, line.MilkCollectionId);
        Assert.Equal(6m, line.QuantityLitres);
        Assert.Equal(4m, line.RejectedQuantityLitres);
        Assert.Equal(243m, line.Amount);
        Assert.Equal(4.2m, line.FatPercentage);
        Assert.Equal(8.6m, line.SNFPercentage);

        var finalized = await settlements.FinalizeAsync(draft.Id, draft.RowVersion, Ct);
        Assert.Equal(FarmerSettlementStatus.Finalized, finalized.Status);
        var currentCollection = await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.Id == collection.Id, Ct);
        await Assert.ThrowsAsync<OperationalOperationException>(() => quality.RecordDecisionAsync(collection.Id,
            request with { IdempotencyKey = Guid.NewGuid(), ExpectedCollectionRowVersion = Convert.ToBase64String(currentCollection.RowVersion) }, Ct));
        Assert.Contains(fixture.Db.OperationalAuditLogs, x => x.EntityType == "MilkQualityDecision"
            && x.EntityId == decision.Id && x.ActionName == "DecisionRecorded");
    }

    [Fact]
    public async Task Held_milk_blocks_finalization_and_fully_rejected_milk_is_not_added_as_payable()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "Q-HELD-REJECTED");
        var heldCollection = await AddCollectionAsync(fixture, farmer, owner.Id, day, null);
        var rejectedCollection = await AddCollectionAsync(fixture, farmer, owner.Id, day, null);
        var quality = NewQualityService(fixture);

        var heldSample = await quality.CreateSampleAsync(new CreateMilkQualitySampleRequest(
            Guid.NewGuid(), heldCollection.Id, "Q-HELD-001", DateTimeOffset.UtcNow, null), Ct);
        var heldTest = await quality.RecordTestAsync(heldSample.Id, TestRequest(Guid.NewGuid()), Ct);
        var heldDecision = await quality.RecordDecisionAsync(heldCollection.Id,
            new RecordMilkQualityDecisionRequest(Guid.NewGuid(), [new(heldTest.Id, 5m)], 2m, 3m,
                "Hold three litres for review", null, Convert.ToBase64String(heldCollection.RowVersion)), Ct);
        Assert.Equal(3m, heldDecision.HeldQuantityLitres);

        var rejectedSample = await quality.CreateSampleAsync(new CreateMilkQualitySampleRequest(
            Guid.NewGuid(), rejectedCollection.Id, "Q-REJECTED-001", DateTimeOffset.UtcNow, null), Ct);
        var rejectedTest = await quality.RecordTestAsync(rejectedSample.Id, TestRequest(Guid.NewGuid()), Ct);
        var rejectedDecision = await quality.RecordDecisionAsync(rejectedCollection.Id,
            new RecordMilkQualityDecisionRequest(Guid.NewGuid(), [], 10m, 0m,
                "Reject the full tested quantity", null, Convert.ToBase64String(rejectedCollection.RowVersion)), Ct);
        Assert.Equal(MilkQualityDecisionStatus.Rejected, rejectedDecision.Status);

        var settlements = NewSettlementService(fixture);
        var draft = await settlements.CreateOrRefreshDraftAsync(farmer.Id, day, Ct);
        Assert.Empty(draft.Lines);
        Assert.Contains(draft.Blockers, x => x.CollectionId == heldCollection.Id
            && x.Reason.Contains("quality hold", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(draft.Blockers, x => x.CollectionId == rejectedCollection.Id);
        await Assert.ThrowsAsync<OperationalOperationException>(() => settlements.FinalizeAsync(draft.Id, draft.RowVersion, Ct));

        var storedCollections = await fixture.Db.MilkCollections.AsNoTracking()
            .Where(x => x.Id == heldCollection.Id || x.Id == rejectedCollection.Id).ToListAsync(Ct);
        Assert.All(storedCollections, x => Assert.NotEqual(MilkCollectionStatus.Settled, x.CollectionStatus));
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string actor, string code)
    {
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = code, FullName = "Quality Settlement Farmer",
            MobileNumber = $"9{RandomNumberGenerator.GetInt32(100000000, 999999999)}", Village = "Rampur",
            District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow), CreatedBy = actor
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(Ct);
        return farmer;
    }

    private static async Task<MilkCollection> AddCollectionAsync(IdentityFixture fixture, Farmer farmer,
        string actor, DateOnly date, decimal? amount)
    {
        var now = DateTimeOffset.UtcNow;
        var priced = amount.HasValue;
        var collection = new MilkCollection
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, CollectionDate = date, CollectionTimeUtc = now,
            ShiftType = ShiftType.Morning, MilkType = MilkType.Cow, QuantityLitres = 10m,
            FatPercentage = 4m, SNFPercentage = 8.5m, RatePerLitre = priced ? amount!.Value / 10m : null,
            TotalAmount = amount, PricingStatus = priced ? MilkPricingStatus.Priced : MilkPricingStatus.PendingPricing,
            CollectionStatus = MilkCollectionStatus.Recorded, SyncStatus = MilkCollectionSyncStatus.ServerRecorded,
            ClientEntryId = Guid.NewGuid(), ServerReceivedAtUtc = now, CreatedAtUtc = now, CreatedBy = actor,
            RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.MilkCollections.Add(collection);
        if (amount.HasValue)
            fixture.Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry
            {
                TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, EntryDate = date,
                EntryType = FarmerLedgerEntryType.MilkEarning, SourceType = FarmerLedgerSourceType.MilkCollection,
                SourceId = collection.Id, CreditAmount = amount.Value, Description = "Milk earning", PostedBy = actor
            });
        await fixture.Db.SaveChangesAsync(Ct);
        return collection;
    }

    private static MilkQualityService NewQualityService(IdentityFixture fixture) => new(fixture.Db,
        fixture.TenantContext, new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext),
        new MilkRateCalculator(fixture.Db));

    private static FarmerSettlementService NewSettlementService(IdentityFixture fixture)
    {
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var recovery = new FarmerAdvanceRecoveryService(fixture.Db, fixture.TenantContext, permissions);
        var deductions = new SettlementDeductionCoordinator(recovery,
            new FarmerCreditRecoveryService(fixture.Db, fixture.TenantContext, permissions));
        return new FarmerSettlementService(fixture.Db, fixture.TenantContext,
            new MilkRateCalculator(fixture.Db), deductions, permissions);
    }

    private static RecordMilkQualityTestRequest TestRequest(Guid key) => new(key, 4.2m, 8.6m, 5m,
        null, null, null, null, null, MilkAdulterationResult.Negative, "Rapid strip", "Analyzer",
        "device-quality", DateTimeOffset.UtcNow, null);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
