using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Analytics;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class DashboardFeatureTests
{
    [Fact]
    public async Task Summary_uses_weighted_quality_and_keeps_review_and_pricing_exceptions_visible()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddCollectionSettingsAsync(fixture, owner.Id);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "DASH-001");
        var today = BusinessToday();
        await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Cow, 10m, 4m, 8m, 100m);
        await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Buffalo, 30m, 5m, 10m, null);
        await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Cow, 20m, 3m, 7m, 200m,
            MilkCollectionStatus.RequiresReview);
        await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Buffalo, 15m, 6m, 11m, 150m,
            MilkCollectionStatus.RequiresReview, MilkCollectionSyncStatus.Conflict);

        var dashboard = CreateService(fixture);
        var result = await dashboard.GetSummaryAsync(new DashboardFilter(today, today), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Today.CollectionCount);
        Assert.Equal(1, result.Today.UniqueFarmerCount);
        Assert.Equal(40m, result.Today.TotalMilkLitres);
        Assert.Equal(10m, result.Today.CowMilkLitres);
        Assert.Equal(30m, result.Today.BuffaloMilkLitres);
        Assert.Equal(4.75m, result.Today.WeightedAverageFat);
        Assert.Equal(9.5m, result.Today.WeightedAverageSNF);
        Assert.Equal(100m, result.Today.PricedPurchaseValue);
        Assert.Equal(1, result.Today.PendingPricingCount);
        Assert.Equal(2, result.Today.RequiresReviewCount);
        Assert.Equal(1, result.Today.SyncConflictCount);
        Assert.True(result.Today.HasIncompletePricing);
        Assert.Equal(today, result.BusinessDate);

        var qualityTrend = await dashboard.GetQualityTrendAsync(new DashboardFilter(today, today), TestContext.Current.CancellationToken);
        var trendPoint = Assert.Single(qualityTrend);
        Assert.Equal(today, trendPoint.Date);
        Assert.Equal(2, trendPoint.CollectionCount);
        Assert.Equal(40m, trendPoint.QuantityLitres);
        Assert.Equal("Unassigned", trendPoint.CollectorName);
    }

    [Fact]
    public async Task Collector_dashboard_is_scoped_to_linked_collector_and_rejects_client_collector_id()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddCollectionSettingsAsync(fixture, owner.Id);
        var collectorUserA = await fixture.CreateUserAsync("collector-a@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var collectorUserB = await fixture.CreateUserAsync("collector-b@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var collectorA = NewCollector(fixture.Tenant.Id, collectorUserA.Id, owner.Id, "COL-001", "Collector A");
        var collectorB = NewCollector(fixture.Tenant.Id, collectorUserB.Id, owner.Id, "COL-002", "Collector B");
        fixture.Db.Collectors.AddRange(collectorA, collectorB);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "DASH-002");
        var today = BusinessToday();
        await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Cow, 5m, 4m, 8m, 50m,
            collectorId: collectorA.Id);
        await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Cow, 100m, 5m, 10m, 1000m,
            collectorId: collectorB.Id);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsCollector = true;
        fixture.TenantContext.UserId = collectorUserA.Id;
        var dashboard = CreateService(fixture);
        var result = await dashboard.GetSummaryAsync(new DashboardFilter(today, today), TestContext.Current.CancellationToken);
        var performance = await dashboard.GetCollectorPerformanceAsync(new DashboardFilter(today, today), 1, 25,
            TestContext.Current.CancellationToken);
        var qualityTrend = await dashboard.GetQualityTrendAsync(new DashboardFilter(today, today), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Today.CollectionCount);
        Assert.Equal(5m, result.Today.TotalMilkLitres);
        Assert.Null(result.ActiveCollectorProfiles);
        Assert.False(result.CanViewFinancials);
        Assert.Null(result.FinancialPosition);
        Assert.Single(performance.Items);
        Assert.Equal(collectorA.Id, performance.Items[0].CollectorId);
        var trendPoint = Assert.Single(qualityTrend);
        Assert.Equal(collectorA.Id, trendPoint.CollectorId);
        Assert.Equal(collectorA.CollectorCode, trendPoint.CollectorCode);
        Assert.Equal(1, trendPoint.CollectionCount);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => dashboard.GetSummaryAsync(
            new DashboardFilter(today, today, CollectorId: collectorB.Id), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => dashboard.GetPaymentSummaryAsync(
            new DashboardFilter(today, today), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Quality_summary_aggregates_retests_for_assigned_collectors()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        fixture.TenantContext.IsOwner = true;
        await AddCollectionSettingsAsync(fixture, owner.Id);
        var collectorUser = await fixture.CreateUserAsync("quality-trend-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        var collector = NewCollector(fixture.Tenant.Id, collectorUser.Id, owner.Id, "COL-QA", "Quality Collector");
        fixture.Db.Collectors.Add(collector);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "DASH-QA-001");
        var today = BusinessToday();
        var collection = await AddCollectionAsync(fixture, farmer, owner.Id, today, MilkType.Cow,
            10m, 4m, 8m, null, collectorId: collector.Id);
        var sample = new MilkQualitySample
        {
            TenantId = fixture.Tenant.Id, MilkCollectionId = collection.Id,
            IdempotencyKey = Guid.NewGuid(), SampleNumber = "DASH-QA-SAMPLE-01",
            CollectedBy = owner.Id, CreatedBy = owner.Id
        };
        sample.Attempts.Add(new MilkQualityTestAttempt
        {
            TenantId = fixture.Tenant.Id, MilkQualitySampleId = sample.Id, IdempotencyKey = Guid.NewGuid(),
            AttemptNumber = 2, AssessmentStatus = MilkQualityAssessmentStatus.NotConfigured,
            FatPercentage = 4m, SNFPercentage = 8m, TestMethod = "Regression test",
            TestedAtUtc = DateTimeOffset.UtcNow, TestedBy = owner.Id
        });
        fixture.Db.MilkQualitySamples.Add(sample);
        fixture.Db.MilkQualityDecisions.Add(new MilkQualityDecision
        {
            TenantId = fixture.Tenant.Id, MilkCollectionId = collection.Id, IdempotencyKey = Guid.NewGuid(),
            SequenceNumber = 1, Status = MilkQualityDecisionStatus.Accepted, AcceptedQuantityLitres = collection.QuantityLitres,
            RequiredReason = "Test summary aggregation", DecidedBy = owner.Id
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(fixture).GetQualitySummaryAsync(
            new DashboardFilter(today, today), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.RetestAttemptCount);
        var collectorSummary = Assert.Single(result.ByCollector!);
        Assert.Equal(collector.Id, collectorSummary.CollectorId);
        Assert.Equal(1, collectorSummary.RetestAttemptCount);
    }

    [Fact]
    public async Task Manager_requires_report_permission_and_financial_grant_and_summaries_reconcile()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddCollectionSettingsAsync(fixture, owner.Id);
        var manager = await fixture.CreateUserAsync("manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var farmer = await AddFarmerAsync(fixture, owner.Id, "DASH-003");
        var collection = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 5),
            MilkType.Cow, 10m, 4m, 8m, 100m, MilkCollectionStatus.Settled);
        var settlement = new FarmerSettlement
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id,
            CycleStartDate = new DateOnly(2026, 10, 1), CycleEndDate = new DateOnly(2026, 10, 10),
            Status = FarmerSettlementStatus.Finalized, TotalMilkAmount = 100m,
            CreatedBy = owner.Id, UpdatedBy = owner.Id, FinalizedBy = owner.Id,
            FinalizedAtUtc = DateTimeOffset.UtcNow, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        var paymentId = Guid.NewGuid();
        var addendumId = Guid.NewGuid();
        var paymentLedger = NewLedgerEntry(fixture.Tenant.Id, farmer.Id, owner.Id, FarmerLedgerEntryType.Payment,
            FarmerLedgerSourceType.Payment, paymentId, 0m, 70m, "Payment");
        var reversalLedger = NewLedgerEntry(fixture.Tenant.Id, farmer.Id, owner.Id, FarmerLedgerEntryType.Reversal,
            FarmerLedgerSourceType.Reversal, Guid.NewGuid(), 10m, 0m, "Approved reversal");
        var addendumLedger = NewLedgerEntry(fixture.Tenant.Id, farmer.Id, owner.Id, FarmerLedgerEntryType.CreditAdjustment,
            FarmerLedgerSourceType.Adjustment, addendumId, 20m, 0m, "Approved addendum");
        var payment = new FarmerPayment
        {
            Id = paymentId, TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, SettlementId = settlement.Id,
            FarmerLedgerEntryId = paymentLedger.Id, IdempotencyKey = Guid.NewGuid(),
            PaymentDate = new DateOnly(2026, 10, 8), Amount = 70m, ReversedAmount = 10m,
            PaymentMethod = FarmerPaymentMethod.Cash, Status = FarmerPaymentStatus.PartiallyReversed,
            RecordedBy = owner.Id, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        var addendum = new FarmerSettlementAddendum
        {
            Id = addendumId, TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, SettlementId = settlement.Id,
            MilkCollectionId = collection.Id, FarmerLedgerEntryId = addendumLedger.Id, IdempotencyKey = Guid.NewGuid(),
            CollectionDate = collection.CollectionDate, MilkType = collection.MilkType, QuantityLitres = 2m,
            FatPercentage = 4m, SNFPercentage = 8m, RatePerLitre = 10m, Amount = 20m,
            Reason = "Approved late entry", Status = FarmerSettlementAddendumStatus.Approved,
            ExpectedCollectionRowVersion = collection.RowVersion, RequestedBy = owner.Id,
            RequestedAtUtc = DateTimeOffset.UtcNow, ReviewedBy = owner.Id, ReviewedAtUtc = DateTimeOffset.UtcNow,
            RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.FarmerSettlements.Add(settlement);
        fixture.Db.FarmerPayments.Add(payment);
        fixture.Db.FarmerSettlementAddenda.Add(addendum);
        fixture.Db.FarmerLedgerEntries.AddRange(
            NewLedgerEntry(fixture.Tenant.Id, farmer.Id, owner.Id, FarmerLedgerEntryType.MilkEarning,
                FarmerLedgerSourceType.MilkCollection, collection.Id, 100m, 0m, "Milk earning"),
            paymentLedger, reversalLedger, addendumLedger);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        fixture.TenantContext.UserId = manager.Id;
        var dashboard = CreateService(fixture);
        var today = BusinessToday();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => dashboard.GetSummaryAsync(
            new DashboardFilter(today, today), TestContext.Current.CancellationToken));

        fixture.TenantContext.IsManager = false;
        fixture.TenantContext.IsOwner = true;
        fixture.Db.TenantUserPermissionGrants.Add(NewGrant(fixture.Tenant.Id, manager.Id, owner.Id,
            TenantMilkCollectionPermission.ReportsView));
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var operationalOnly = await dashboard.GetSummaryAsync(new DashboardFilter(today, today), TestContext.Current.CancellationToken);
        Assert.False(operationalOnly.CanViewFinancials);
        Assert.Null(operationalOnly.FinancialPosition);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => dashboard.GetPaymentSummaryAsync(
            new DashboardFilter(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 10)), TestContext.Current.CancellationToken));

        fixture.TenantContext.IsManager = false;
        fixture.TenantContext.IsOwner = true;
        fixture.Db.TenantUserPermissionGrants.Add(NewGrant(fixture.Tenant.Id, manager.Id, owner.Id,
            TenantMilkCollectionPermission.ViewFarmerLedger));
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;

        var finance = await dashboard.GetPaymentSummaryAsync(
            new DashboardFilter(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 10)), TestContext.Current.CancellationToken);
        Assert.Equal(60m, finance.CurrentPosition.LedgerBalance);
        Assert.Equal(60m, finance.CurrentPosition.PayableToFarmers);
        Assert.Equal(60m, finance.CurrentPosition.FinalizedSettlementOutstanding);
        Assert.Equal(1, finance.CurrentPosition.FinalizedSettlementCount);
        Assert.Equal(1, finance.PaymentCount);
        Assert.Equal(60m, finance.NetRecordedPayments);
        Assert.Equal(60m, Assert.Single(finance.ByMethod).NetRecordedAmount);
        Assert.Equal(FarmerPaymentMethod.Cash, finance.ByMethod[0].PaymentMethod);
    }

    private static IDashboardService CreateService(IdentityFixture fixture)
    {
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var ledger = new FarmerLedgerService(fixture.Db, fixture.TenantContext);
        var recovery = new FarmerAdvanceRecoveryService(fixture.Db, fixture.TenantContext, permissions);
        var deductions = new SettlementDeductionCoordinator(recovery, new FarmerCreditRecoveryService(fixture.Db, fixture.TenantContext, permissions));
        var settlements = new FarmerSettlementService(fixture.Db, fixture.TenantContext, new MilkRateCalculator(fixture.Db), deductions, permissions);
        return new DashboardService(fixture.Db, fixture.TenantContext, permissions, ledger, settlements);
    }

    private static async Task AddCollectionSettingsAsync(IdentityFixture fixture, string actor)
    {
        fixture.Db.TenantMilkCollectionSettings.Add(new TenantMilkCollectionSettings
        {
            TenantId = fixture.Tenant.Id, TimeZoneId = "Asia/Kolkata", UpdatedBy = actor,
            MinimumFatPercentage = 0m, MaximumFatPercentage = 100m, ReviewMinimumFatPercentage = 0m,
            ReviewMaximumFatPercentage = 100m, MinimumSNFPercentage = 0m, MaximumSNFPercentage = 100m,
            ReviewMinimumSNFPercentage = 0m, ReviewMaximumSNFPercentage = 100m, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string actor, string code)
    {
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = code, FullName = "Dashboard Farmer", MobileNumber = "9111111111",
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = BusinessToday(), CreatedBy = actor
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }

    private static async Task<MilkCollection> AddCollectionAsync(IdentityFixture fixture, Farmer farmer, string actor,
        DateOnly date, MilkType type, decimal quantity, decimal fat, decimal snf, decimal? amount,
        MilkCollectionStatus status = MilkCollectionStatus.Recorded,
        MilkCollectionSyncStatus syncStatus = MilkCollectionSyncStatus.ServerRecorded, Guid? collectorId = null)
    {
        var now = DateTimeOffset.UtcNow;
        var collection = new MilkCollection
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, CollectorId = collectorId,
            CollectionDate = date, CollectionTimeUtc = now, ShiftType = ShiftType.Morning, MilkType = type,
            QuantityLitres = quantity, FatPercentage = fat, SNFPercentage = snf,
            RatePerLitre = amount.HasValue ? amount.Value / quantity : null, TotalAmount = amount,
            PricingStatus = amount.HasValue ? MilkPricingStatus.Priced : MilkPricingStatus.PendingPricing,
            CollectionStatus = status, SyncStatus = syncStatus, ClientEntryId = Guid.NewGuid(),
            ServerReceivedAtUtc = now, CreatedAtUtc = now, CreatedBy = actor,
            RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.MilkCollections.Add(collection);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return collection;
    }

    private static Collector NewCollector(Guid tenantId, string userId, string actor, string code, string name) => new()
    {
        TenantId = tenantId, ApplicationUserId = userId, CollectorCode = code, FullName = name,
        MobileNumber = code == "COL-001" ? "9876543210" : "9876543211",
        JoiningDate = BusinessToday(), EmploymentType = EmploymentType.Contract, CreatedBy = actor
    };

    private static FarmerLedgerEntry NewLedgerEntry(Guid tenantId, Guid farmerId, string actor,
        FarmerLedgerEntryType type, FarmerLedgerSourceType source, Guid? sourceId,
        decimal credit, decimal debit, string description) => new()
    {
        TenantId = tenantId, FarmerId = farmerId, EntryDate = new DateOnly(2026, 10, 8),
        EntryType = type, SourceType = source, SourceId = sourceId,
        CreditAmount = credit, DebitAmount = debit, Description = description, PostedBy = actor
    };

    private static TenantUserPermissionGrant NewGrant(Guid tenantId, string userId, string grantedBy,
        TenantMilkCollectionPermission permission) => new()
    {
        TenantId = tenantId, UserId = userId, GrantedBy = grantedBy, Permission = permission,
        GrantedAtUtc = DateTimeOffset.UtcNow
    };

    private static DateOnly BusinessToday() => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata")).DateTime);
}
