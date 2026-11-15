using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Analytics;

/// <summary>
/// Read-only tenant dashboard projections. Transaction rows are aggregated by SQL; this service
/// only materializes grouped results and the page requested by the caller.
/// </summary>
public sealed class DashboardService : TenantOperationsServiceBase, IDashboardService
{
    private readonly ITenantMilkCollectionPermissionService permissions;
    private readonly IFarmerLedgerService ledger;
    private readonly IFarmerSettlementService settlements;

    public DashboardService(ApplicationDbContext db, ITenantContext tenantContext,
        ITenantMilkCollectionPermissionService permissions, IFarmerLedgerService ledger,
        IFarmerSettlementService settlements) : base(db, tenantContext)
    {
        this.permissions = permissions;
        this.ledger = ledger;
        this.settlements = settlements;
    }

    public async Task<DashboardSummary> GetSummaryAsync(DashboardFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        var today = await GetCollectionMetricsAsync(scope, scope.BusinessDate, scope.BusinessDate, cancellationToken);
        var period = await GetCollectionMetricsAsync(scope, scope.From, scope.To, cancellationToken);
        int? activeCollectors = scope.IsCollector
            ? null
            : await Db.Collectors.AsNoTracking().CountAsync(x => x.TenantId == scope.TenantId && x.IsActive, cancellationToken);

        var canViewFinancials = TenantContext.IsOwner || TenantContext.IsManager
            && await permissions.HasAsync(TenantMilkCollectionPermission.ViewFarmerLedger, cancellationToken);
        DashboardFinancialPosition? financialPosition = null;
        if (canViewFinancials)
        {
            var ledgerPosition = await ledger.GetTenantBalanceSummaryAsync(cancellationToken);
            var settlementPosition = await settlements.GetFinancialDashboardSummaryAsync(scope.From, scope.To, cancellationToken);
            financialPosition = new DashboardFinancialPosition(ledgerPosition.LedgerBalance,
                ledgerPosition.PayableToFarmers, ledgerPosition.FarmersWithPayableBalance,
                settlementPosition.FinalizedSettlementOutstanding, settlementPosition.FinalizedSettlementCount,
                settlementPosition.DraftSettlementCount, DateTimeOffset.UtcNow);
        }

        return new DashboardSummary(scope.BusinessDate, today, period, activeCollectors, financialPosition,
            canViewFinancials, DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<DashboardTrendPoint>> GetCollectionTrendAsync(
        DashboardFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        var rows = await AcceptedCollections(scope, scope.From, scope.To)
            .GroupBy(x => x.CollectionDate)
            .Select(group => new
            {
                Date = group.Key,
                CollectionCount = group.Count(),
                TotalMilkLitres = group.Sum(x => x.QuantityLitres),
                CowMilkLitres = group.Sum(x => x.MilkType == MilkType.Cow ? x.QuantityLitres : 0m),
                BuffaloMilkLitres = group.Sum(x => x.MilkType == MilkType.Buffalo ? x.QuantityLitres : 0m)
            })
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new DashboardTrendPoint(x.Date, x.CollectionCount, x.TotalMilkLitres,
            x.CowMilkLitres, x.BuffaloMilkLitres)).ToArray();
    }

    public async Task<DashboardMilkTypeSummaryResponse> GetMilkTypeSummaryAsync(
        DashboardFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        var rows = await FilteredCollections(scope, scope.From, scope.To)
            .GroupBy(x => x.MilkType)
            .Select(group => new
            {
                MilkType = group.Key,
                CollectionCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0),
                UniqueFarmerCount = group.Where(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0)
                    .Select(x => x.FarmerId).Distinct().Count(),
                TotalMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres : 0m),
                WeightedFatTotal = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres * x.FatPercentage : 0m),
                WeightedSNFTotal = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres * x.SNFPercentage : 0m),
                PricedPurchaseValue = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0
                    && x.PricingStatus == MilkPricingStatus.Priced && x.TotalAmount.HasValue ? x.TotalAmount.Value : 0m),
                PendingPricingCount = group.Count(x => x.PricingStatus == MilkPricingStatus.PendingPricing)
            })
            .ToListAsync(cancellationToken);

        var byType = rows.ToDictionary(x => x.MilkType);
        var items = Enum.GetValues<MilkType>().Select(type =>
        {
            byType.TryGetValue(type, out var row);
            var quantity = row?.TotalMilkLitres ?? 0m;
            return new DashboardMilkTypeSummary(type, row?.CollectionCount ?? 0, row?.UniqueFarmerCount ?? 0,
                quantity, WeightedAverage(row?.WeightedFatTotal ?? 0m, quantity),
                WeightedAverage(row?.WeightedSNFTotal ?? 0m, quantity), row?.PricedPurchaseValue ?? 0m,
                row?.PendingPricingCount ?? 0);
        }).ToArray();

        return new DashboardMilkTypeSummaryResponse(scope.From, scope.To, items);
    }

    public async Task<DashboardQualitySummary> GetQualitySummaryAsync(
        DashboardFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        if (TenantContext.IsManager && !TenantContext.IsOwner
            && !await permissions.HasAsync(TenantMilkCollectionPermission.QualityView, cancellationToken))
            throw new UnauthorizedAccessException("The Owner must grant Quality.View to view milk quality analytics.");
        var overall = await AggregateAcceptedAsync(scope, scope.From, scope.To, cancellationToken);
        var byType = await GetMilkTypeSummaryAsync(filter, cancellationToken);
        var reviewCount = await FilteredCollections(scope, scope.From, scope.To)
            .CountAsync(x => x.CollectionStatus == MilkCollectionStatus.RequiresReview
                || x.PricingStatus == MilkPricingStatus.RequiresReview, cancellationToken);
        var collectionIds = FilteredCollections(scope, scope.From, scope.To).Select(x => x.Id);
        var sampleCount = await Db.MilkQualitySamples.AsNoTracking().CountAsync(x => x.TenantId == scope.TenantId
            && collectionIds.Contains(x.MilkCollectionId), cancellationToken);
        var testQuery = from test in Db.MilkQualityTestAttempts.AsNoTracking()
            join sample in Db.MilkQualitySamples.AsNoTracking() on new { test.MilkQualitySampleId, test.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            join collection in Db.MilkCollections.AsNoTracking() on new { sample.MilkCollectionId, sample.TenantId } equals new { MilkCollectionId = collection.Id, collection.TenantId }
            where test.TenantId == scope.TenantId && collectionIds.Contains(collection.Id)
            select test;
        var testCount = await testQuery.CountAsync(cancellationToken);
        var adulterationQuery = from assay in Db.MilkAdulterationTests.AsNoTracking()
            join test in Db.MilkQualityTestAttempts.AsNoTracking() on new { assay.MilkQualityTestAttemptId, assay.TenantId } equals new { MilkQualityTestAttemptId = test.Id, test.TenantId }
            join sample in Db.MilkQualitySamples.AsNoTracking() on new { test.MilkQualitySampleId, test.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            where assay.TenantId == scope.TenantId && collectionIds.Contains(sample.MilkCollectionId)
            select assay;
        var positiveAdulterationCount = await adulterationQuery.CountAsync(x => x.Result == MilkAdulterationResult.Positive, cancellationToken);
        var adulterationGroups = await adulterationQuery.GroupBy(x => new { x.TestType, x.Result })
            .Select(x => new { x.Key.TestType, x.Key.Result, Count = x.Count() }).ToListAsync(cancellationToken);
        var adulterationOutcomes = Enum.GetValues<MilkAdulterationTestType>().SelectMany(type => Enum.GetValues<MilkAdulterationResult>()
            .Select(result => new DashboardAdulterationOutcome(type, result,
                adulterationGroups.FirstOrDefault(g => g.TestType == type && g.Result == result)?.Count ?? 0))).ToArray();
        var latestDecisions = Db.MilkQualityDecisions.AsNoTracking().Where(d => d.TenantId == scope.TenantId
            && collectionIds.Contains(d.MilkCollectionId)
            && !Db.MilkQualityDecisions.Any(later => later.TenantId == d.TenantId
                && later.MilkCollectionId == d.MilkCollectionId && later.SequenceNumber > d.SequenceNumber));
        var acceptedLitres = await latestDecisions.SumAsync(x => (decimal?)x.AcceptedQuantityLitres, cancellationToken) ?? 0m;
        var rejectedLitres = await latestDecisions.SumAsync(x => (decimal?)x.RejectedQuantityLitres, cancellationToken) ?? 0m;
        var heldLitres = await latestDecisions.SumAsync(x => (decimal?)x.HeldQuantityLitres, cancellationToken) ?? 0m;
        var acceptedTestRows = from decision in latestDecisions
            join allocation in Db.MilkQualityDecisionAllocations.AsNoTracking() on new { decision.Id, decision.TenantId } equals new { Id = allocation.MilkQualityDecisionId, allocation.TenantId }
            join test in Db.MilkQualityTestAttempts.AsNoTracking() on new { allocation.MilkQualityTestAttemptId, allocation.TenantId } equals new { MilkQualityTestAttemptId = test.Id, test.TenantId }
            select new { allocation.AcceptedQuantityLitres, test.FatPercentage, test.SNFPercentage };
        var acceptedTestQuantity = await acceptedTestRows.SumAsync(x => (decimal?)x.AcceptedQuantityLitres, cancellationToken) ?? 0m;
        var acceptedFatTotal = await acceptedTestRows.SumAsync(x => (decimal?)(x.AcceptedQuantityLitres * x.FatPercentage), cancellationToken) ?? 0m;
        var acceptedSnfTotal = await acceptedTestRows.SumAsync(x => (decimal?)(x.AcceptedQuantityLitres * x.SNFPercentage), cancellationToken) ?? 0m;
        var resolvedQuantity = acceptedLitres + rejectedLitres;
        var acceptanceRate = resolvedQuantity > 0 ? acceptedLitres / resolvedQuantity * 100m : (decimal?)null;
        var testedCollections = FilteredCollections(scope, scope.From, scope.To).Where(collection =>
            Db.MilkQualitySamples.Any(sample => sample.TenantId == scope.TenantId && sample.MilkCollectionId == collection.Id
                && Db.MilkQualityTestAttempts.Any(test => test.TenantId == scope.TenantId && test.MilkQualitySampleId == sample.Id)));
        var testedCollectionCount = await testedCollections.CountAsync(cancellationToken);
        var testedMilkQuantity = await testedCollections.SumAsync(x => (decimal?)x.QuantityLitres, cancellationToken) ?? 0m;
        var retestAttemptCount = await testQuery.CountAsync(x => x.AttemptNumber > 1, cancellationToken);
        var retestRequestCount = await (from retest in Db.MilkQualityRetestRequests.AsNoTracking()
            join sample in Db.MilkQualitySamples.AsNoTracking() on new { retest.MilkQualitySampleId, retest.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            where retest.TenantId == scope.TenantId && collectionIds.Contains(sample.MilkCollectionId)
            select retest.Id).CountAsync(cancellationToken);
        var pendingQualityReviewCount = await FilteredCollections(scope, scope.From, scope.To).CountAsync(collection =>
            (Db.TenantQualityConfigurations.Where(config => config.TenantId == scope.TenantId && config.EffectiveFrom <= collection.CollectionDate)
                .OrderByDescending(config => config.EffectiveFrom).ThenByDescending(config => config.VersionNumber)
                .Select(config => config.QualityTestingRequired).FirstOrDefault()
             && !Db.MilkQualityDecisions.Any(decision => decision.TenantId == scope.TenantId && decision.MilkCollectionId == collection.Id))
            || Db.MilkQualityDecisions.Where(decision => decision.TenantId == scope.TenantId && decision.MilkCollectionId == collection.Id)
                .OrderByDescending(decision => decision.SequenceNumber).Select(decision => decision.HeldQuantityLitres).FirstOrDefault() > 0,
            cancellationToken);
        var farmerQuality = await (from decision in latestDecisions
            join collection in FilteredCollections(scope, scope.From, scope.To) on decision.MilkCollectionId equals collection.Id
            join farmer in Db.Farmers.AsNoTracking() on new { collection.FarmerId, collection.TenantId } equals new { FarmerId = farmer.Id, farmer.TenantId }
            group new { decision, collection, farmer } by new { farmer.Id, farmer.FarmerCode, farmer.FullName } into grouped
            orderby grouped.Sum(x => x.decision.AcceptedQuantityLitres) descending, grouped.Key.FarmerCode
            select new DashboardQualityByFarmer(grouped.Key.Id, grouped.Key.FarmerCode, grouped.Key.FullName,
                grouped.Count(), grouped.Sum(x => x.decision.AcceptedQuantityLitres),
                grouped.Sum(x => x.decision.RejectedQuantityLitres), grouped.Sum(x => x.decision.HeldQuantityLitres), 0))
            .Take(50).ToListAsync(cancellationToken);
        var farmerRetests = await (from test in testQuery.Where(x => x.AttemptNumber > 1)
            join sample in Db.MilkQualitySamples.AsNoTracking() on new { test.MilkQualitySampleId, test.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            join collection in FilteredCollections(scope, scope.From, scope.To) on sample.MilkCollectionId equals collection.Id
            group test by collection.FarmerId into grouped
            select new { FarmerId = grouped.Key, Count = grouped.Count() }).ToDictionaryAsync(x => x.FarmerId, x => x.Count, cancellationToken);
        var byFarmer = farmerQuality.Select(x => x with { RetestAttemptCount = farmerRetests.GetValueOrDefault(x.FarmerId) }).ToArray();
        var collectorQuality = await (from decision in latestDecisions
            join collection in FilteredCollections(scope, scope.From, scope.To) on decision.MilkCollectionId equals collection.Id
            join collector in Db.Collectors.AsNoTracking() on new { Id = collection.CollectorId, collection.TenantId } equals new { Id = (Guid?)collector.Id, collector.TenantId }
            group new { decision, collection, collector } by new { collector.Id, collector.CollectorCode, collector.FullName } into grouped
            orderby grouped.Sum(x => x.decision.AcceptedQuantityLitres) descending, grouped.Key.CollectorCode
            select new DashboardQualityByCollector(grouped.Key.Id, grouped.Key.CollectorCode, grouped.Key.FullName,
                grouped.Count(), grouped.Sum(x => x.decision.AcceptedQuantityLitres),
                grouped.Sum(x => x.decision.RejectedQuantityLitres), grouped.Sum(x => x.decision.HeldQuantityLitres), 0))
            .Take(50).ToListAsync(cancellationToken);
        var collectorRetests = await (from test in testQuery.Where(x => x.AttemptNumber > 1)
            join sample in Db.MilkQualitySamples.AsNoTracking() on new { test.MilkQualitySampleId, test.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            join collection in FilteredCollections(scope, scope.From, scope.To) on sample.MilkCollectionId equals collection.Id
            where collection.CollectorId.HasValue
            group test by collection.CollectorId!.Value into grouped
            select new { CollectorId = grouped.Key, Count = grouped.Count() }).ToDictionaryAsync(x => x.CollectorId, x => x.Count, cancellationToken);
        var byCollector = collectorQuality.Select(x => x with { RetestAttemptCount = collectorRetests.GetValueOrDefault(x.CollectorId) }).ToArray();
        return new DashboardQualitySummary(scope.From, scope.To, overall.CollectionCount, overall.TotalMilkLitres,
            WeightedAverage(overall.WeightedFatTotal, overall.TotalMilkLitres),
            WeightedAverage(overall.WeightedSNFTotal, overall.TotalMilkLitres), reviewCount,
            byType.Items.Select(x => new DashboardQualityByMilkType(x.MilkType, x.CollectionCount,
                x.TotalMilkLitres, x.WeightedAverageFat, x.WeightedAverageSNF)).ToArray(),
            sampleCount, testCount, positiveAdulterationCount, acceptedLitres, rejectedLitres, heldLitres,
            WeightedAverage(acceptedFatTotal, acceptedTestQuantity), WeightedAverage(acceptedSnfTotal, acceptedTestQuantity),
            testedCollectionCount, testedMilkQuantity, acceptanceRate, retestAttemptCount, retestRequestCount,
            pendingQualityReviewCount, byFarmer, byCollector, adulterationOutcomes);
    }

    public async Task<IReadOnlyList<DashboardQualityTrendPoint>> GetQualityTrendAsync(
        DashboardFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        if (TenantContext.IsManager && !TenantContext.IsOwner
            && !await permissions.HasAsync(TenantMilkCollectionPermission.QualityView, cancellationToken))
            throw new UnauthorizedAccessException("The Owner must grant Quality.View to view milk quality trends.");

        var collectionRows = await AcceptedCollections(scope, scope.From, scope.To)
            .GroupBy(x => new { x.CollectionDate, x.CollectorId })
            .Select(group => new
            {
                group.Key.CollectionDate,
                group.Key.CollectorId,
                CollectionCount = group.Count(),
                QuantityLitres = group.Sum(x => x.QuantityLitres)
            }).ToListAsync(cancellationToken);

        var latestDecisions = Db.MilkQualityDecisions.AsNoTracking().Where(decision => decision.TenantId == scope.TenantId
            && !Db.MilkQualityDecisions.Any(later => later.TenantId == decision.TenantId
                && later.MilkCollectionId == decision.MilkCollectionId
                && later.SequenceNumber > decision.SequenceNumber));
        var decisionRows = await (from decision in latestDecisions
            join collection in FilteredCollections(scope, scope.From, scope.To)
                on decision.MilkCollectionId equals collection.Id
            group new { decision, collection } by new { collection.CollectionDate, collection.CollectorId } into g
            select new
            {
                g.Key.CollectionDate,
                g.Key.CollectorId,
                Accepted = g.Sum(x => x.decision.AcceptedQuantityLitres),
                Rejected = g.Sum(x => x.decision.RejectedQuantityLitres),
                Held = g.Sum(x => x.decision.HeldQuantityLitres)
            }).ToListAsync(cancellationToken);

        var testRows = await (from test in Db.MilkQualityTestAttempts.AsNoTracking()
            join sample in Db.MilkQualitySamples.AsNoTracking()
                on new { test.MilkQualitySampleId, test.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            join collection in FilteredCollections(scope, scope.From, scope.To)
                on sample.MilkCollectionId equals collection.Id
            where test.TenantId == scope.TenantId
            group new { test, sample, collection } by new { collection.CollectionDate, collection.CollectorId } into g
            select new
            {
                g.Key.CollectionDate,
                g.Key.CollectorId,
                SampleCount = g.Select(x => x.sample.Id).Distinct().Count(),
                TestAttemptCount = g.Count(),
                RetestAttemptCount = g.Count(x => x.test.AttemptNumber > 1)
            }).ToListAsync(cancellationToken);

        var acceptedTestRows = await (from decision in latestDecisions
            join collection in FilteredCollections(scope, scope.From, scope.To)
                on decision.MilkCollectionId equals collection.Id
            join allocation in Db.MilkQualityDecisionAllocations.AsNoTracking()
                on new { decision.Id, decision.TenantId } equals new { Id = allocation.MilkQualityDecisionId, allocation.TenantId }
            join test in Db.MilkQualityTestAttempts.AsNoTracking()
                on new { allocation.MilkQualityTestAttemptId, allocation.TenantId } equals new { MilkQualityTestAttemptId = test.Id, test.TenantId }
            group new { allocation, test, collection } by new { collection.CollectionDate, collection.CollectorId } into g
            select new
            {
                g.Key.CollectionDate,
                g.Key.CollectorId,
                AcceptedTestQuantity = g.Sum(x => x.allocation.AcceptedQuantityLitres),
                WeightedFatTotal = g.Sum(x => x.allocation.AcceptedQuantityLitres * (x.test.FatPercentage ?? 0m)),
                WeightedSNFTotal = g.Sum(x => x.allocation.AcceptedQuantityLitres * (x.test.SNFPercentage ?? 0m))
            }).ToListAsync(cancellationToken);

        var rows = new Dictionary<(DateOnly Date, Guid? CollectorId), QualityTrendAccumulator>();
        QualityTrendAccumulator GetRow(DateOnly date, Guid? collectorId)
        {
            var key = (date, collectorId);
            if (!rows.TryGetValue(key, out var row)) rows[key] = row = new QualityTrendAccumulator();
            return row;
        }

        foreach (var item in collectionRows)
        {
            var row = GetRow(item.CollectionDate, item.CollectorId);
            row.CollectionCount = item.CollectionCount;
            row.QuantityLitres = item.QuantityLitres;
        }
        foreach (var item in decisionRows)
        {
            var row = GetRow(item.CollectionDate, item.CollectorId);
            row.AcceptedQuantityLitres = item.Accepted;
            row.RejectedQuantityLitres = item.Rejected;
            row.HeldQuantityLitres = item.Held;
        }
        foreach (var item in testRows)
        {
            var row = GetRow(item.CollectionDate, item.CollectorId);
            row.SampleCount = item.SampleCount;
            row.TestAttemptCount = item.TestAttemptCount;
            row.RetestAttemptCount = item.RetestAttemptCount;
        }
        foreach (var item in acceptedTestRows)
        {
            var row = GetRow(item.CollectionDate, item.CollectorId);
            row.AcceptedTestQuantity = item.AcceptedTestQuantity;
            row.WeightedFatTotal = item.WeightedFatTotal;
            row.WeightedSNFTotal = item.WeightedSNFTotal;
        }

        var collectorIds = rows.Keys.Where(x => x.CollectorId.HasValue).Select(x => x.CollectorId!.Value).Distinct().ToArray();
        var collectors = await Db.Collectors.AsNoTracking().Where(x => x.TenantId == scope.TenantId && collectorIds.Contains(x.Id))
            .Select(x => new { x.Id, x.CollectorCode, x.FullName }).ToDictionaryAsync(x => x.Id, cancellationToken);

        return rows.OrderBy(x => x.Key.Date).ThenBy(x => x.Key.CollectorId)
            .Select(x =>
            {
                var collector = x.Key.CollectorId.HasValue ? collectors.GetValueOrDefault(x.Key.CollectorId.Value) : null;
                return new DashboardQualityTrendPoint(x.Key.Date, x.Key.CollectorId, collector?.CollectorCode,
                    collector?.FullName ?? "Unassigned", x.Value.CollectionCount, x.Value.QuantityLitres,
                    x.Value.SampleCount, x.Value.TestAttemptCount, x.Value.RetestAttemptCount,
                    x.Value.AcceptedQuantityLitres, x.Value.RejectedQuantityLitres, x.Value.HeldQuantityLitres,
                    WeightedAverage(x.Value.WeightedFatTotal, x.Value.AcceptedTestQuantity),
                    WeightedAverage(x.Value.WeightedSNFTotal, x.Value.AcceptedTestQuantity));
            }).ToArray();
    }

    public async Task<DashboardPaymentSummary> GetPaymentSummaryAsync(
        DashboardFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        if (scope.IsCollector)
            throw new UnauthorizedAccessException("Collectors cannot access tenant-wide payment or ledger summaries.");
        if (!TenantContext.IsOwner && !await permissions.HasAsync(TenantMilkCollectionPermission.ViewFarmerLedger, cancellationToken))
            throw new UnauthorizedAccessException("The Owner must grant you View farmer ledger permission.");

        var ledgerPosition = await ledger.GetTenantBalanceSummaryAsync(cancellationToken);
        var settlementPosition = await settlements.GetFinancialDashboardSummaryAsync(scope.From, scope.To, cancellationToken);
        var current = new DashboardFinancialPosition(ledgerPosition.LedgerBalance, ledgerPosition.PayableToFarmers,
            ledgerPosition.FarmersWithPayableBalance, settlementPosition.FinalizedSettlementOutstanding,
            settlementPosition.FinalizedSettlementCount, settlementPosition.DraftSettlementCount, DateTimeOffset.UtcNow);
        return new DashboardPaymentSummary(scope.From, scope.To, settlementPosition.RecordedPaymentCount,
            settlementPosition.NetRecordedPayments, settlementPosition.PaymentsByMethod, current);
    }

    public async Task<DashboardPage<DashboardCollectorPerformance>> GetCollectorPerformanceAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = FilteredCollections(scope, scope.From, scope.To).Where(x => x.CollectorId.HasValue)
            .GroupBy(x => x.CollectorId!.Value)
            .Select(group => new
            {
                CollectorId = group.Key,
                CollectionCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0),
                UniqueFarmerCount = group.Where(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0)
                    .Select(x => x.FarmerId).Distinct().Count(),
                TotalMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres : 0m),
                CowMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 && x.MilkType == MilkType.Cow ? x.QuantityLitres : 0m),
                BuffaloMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 && x.MilkType == MilkType.Buffalo ? x.QuantityLitres : 0m),
                WeightedFatTotal = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres * x.FatPercentage : 0m),
                WeightedSNFTotal = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres * x.SNFPercentage : 0m),
                RequiresReviewCount = group.Count(x => x.CollectionStatus == MilkCollectionStatus.RequiresReview
                    || x.PricingStatus == MilkPricingStatus.RequiresReview),
                SyncConflictCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.Conflict),
                PendingSyncCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.PendingSync)
            });

        var total = await query.CountAsync(cancellationToken);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await query.OrderByDescending(x => x.TotalMilkLitres).ThenBy(x => x.CollectorId)
            .Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        var ids = rows.Select(x => x.CollectorId).ToArray();
        var names = await Db.Collectors.AsNoTracking().Where(x => x.TenantId == scope.TenantId && ids.Contains(x.Id))
            .Select(x => new { x.Id, x.CollectorCode, x.FullName }).ToDictionaryAsync(x => x.Id, cancellationToken);
        var items = rows.Where(x => names.ContainsKey(x.CollectorId)).Select(x =>
        {
            var collector = names[x.CollectorId];
            return new DashboardCollectorPerformance(x.CollectorId, collector.CollectorCode, collector.FullName,
                x.CollectionCount, x.UniqueFarmerCount, x.TotalMilkLitres, x.CowMilkLitres, x.BuffaloMilkLitres,
                WeightedAverage(x.WeightedFatTotal, x.TotalMilkLitres), WeightedAverage(x.WeightedSNFTotal, x.TotalMilkLitres),
                x.RequiresReviewCount, x.SyncConflictCount, x.PendingSyncCount);
        }).ToArray();
        return new DashboardPage<DashboardCollectorPerformance>(items, page, pageSize, total);
    }

    public async Task<DashboardPage<DashboardRoutePerformance>> GetRoutePerformanceAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = FilteredCollections(scope, scope.From, scope.To)
            .GroupBy(x => x.RouteId)
            .Select(group => new
            {
                RouteId = group.Key,
                CollectionCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0),
                UniqueFarmerCount = group.Where(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0)
                    .Select(x => x.FarmerId).Distinct().Count(),
                TotalMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres : 0m),
                CowMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 && x.MilkType == MilkType.Cow ? x.QuantityLitres : 0m),
                BuffaloMilkLitres = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 && x.MilkType == MilkType.Buffalo ? x.QuantityLitres : 0m),
                WeightedFatTotal = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres * x.FatPercentage : 0m),
                WeightedSNFTotal = group.Sum(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                    && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                        || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0 ? x.QuantityLitres * x.SNFPercentage : 0m),
                RequiresReviewCount = group.Count(x => x.CollectionStatus == MilkCollectionStatus.RequiresReview
                    || x.PricingStatus == MilkPricingStatus.RequiresReview),
                SyncConflictCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.Conflict),
                PendingSyncCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.PendingSync)
            });

        var total = await query.CountAsync(cancellationToken);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await query.OrderByDescending(x => x.TotalMilkLitres).ThenBy(x => x.RouteId)
            .Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        var ids = rows.Where(x => x.RouteId.HasValue).Select(x => x.RouteId!.Value).ToArray();
        var names = await Db.CollectionRoutes.AsNoTracking().Where(x => x.TenantId == scope.TenantId && ids.Contains(x.Id))
            .Select(x => new { x.Id, x.RouteCode, x.RouteName }).ToDictionaryAsync(x => x.Id, cancellationToken);
        var items = rows.Select(x => new DashboardRoutePerformance(x.RouteId,
            x.RouteId.HasValue && names.TryGetValue(x.RouteId.Value, out var route)
                ? $"{route.RouteCode} · {route.RouteName}" : x.RouteId.HasValue ? "Unknown route" : "Unassigned route",
            x.CollectionCount, x.UniqueFarmerCount, x.TotalMilkLitres, x.CowMilkLitres, x.BuffaloMilkLitres,
            WeightedAverage(x.WeightedFatTotal, x.TotalMilkLitres), WeightedAverage(x.WeightedSNFTotal, x.TotalMilkLitres),
            x.RequiresReviewCount, x.SyncConflictCount, x.PendingSyncCount)).ToArray();
        return new DashboardPage<DashboardRoutePerformance>(items, page, pageSize, total);
    }

    private async Task<DashboardCollectionMetrics> GetCollectionMetricsAsync(ResolvedScope scope,
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var aggregate = await AggregateAcceptedAsync(scope, from, to, cancellationToken);
        var status = await FilteredCollections(scope, from, to).GroupBy(_ => 1)
            .Select(group => new
            {
                PendingPricingCount = group.Count(x => x.PricingStatus == MilkPricingStatus.PendingPricing),
                PricingReviewCount = group.Count(x => x.PricingStatus == MilkPricingStatus.RequiresReview),
                RequiresReviewCount = group.Count(x => x.CollectionStatus == MilkCollectionStatus.RequiresReview),
                SyncConflictCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.Conflict),
                PendingSyncCount = group.Count(x => x.SyncStatus == MilkCollectionSyncStatus.PendingSync)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var pendingPricing = status?.PendingPricingCount ?? 0;
        var pricingReview = status?.PricingReviewCount ?? 0;
        var hasIncompletePricing = pendingPricing > 0 || pricingReview > 0
            || aggregate.HasMissingPricedAmount;
        return new DashboardCollectionMetrics(from, to, aggregate.CollectionCount, aggregate.UniqueFarmerCount,
            aggregate.TotalMilkLitres, aggregate.CowMilkLitres, aggregate.BuffaloMilkLitres,
            WeightedAverage(aggregate.WeightedFatTotal, aggregate.TotalMilkLitres),
            WeightedAverage(aggregate.WeightedSNFTotal, aggregate.TotalMilkLitres), aggregate.PricedPurchaseValue,
            pendingPricing, pricingReview, status?.RequiresReviewCount ?? 0, status?.SyncConflictCount ?? 0,
            status?.PendingSyncCount ?? 0, hasIncompletePricing);
    }

    private async Task<AcceptedAggregate> AggregateAcceptedAsync(ResolvedScope scope, DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        var aggregate = await AcceptedCollections(scope, from, to).GroupBy(_ => 1)
            .Select(group => new
            {
                CollectionCount = group.Count(),
                UniqueFarmerCount = group.Select(x => x.FarmerId).Distinct().Count(),
                TotalMilkLitres = group.Sum(x => x.QuantityLitres),
                CowMilkLitres = group.Sum(x => x.MilkType == MilkType.Cow ? x.QuantityLitres : 0m),
                BuffaloMilkLitres = group.Sum(x => x.MilkType == MilkType.Buffalo ? x.QuantityLitres : 0m),
                WeightedFatTotal = group.Sum(x => x.QuantityLitres * x.FatPercentage),
                WeightedSNFTotal = group.Sum(x => x.QuantityLitres * x.SNFPercentage),
                PricedPurchaseValue = group.Sum(x => x.PricingStatus == MilkPricingStatus.Priced && x.TotalAmount.HasValue
                    ? x.TotalAmount.Value : 0m),
                HasMissingPricedAmount = group.Any(x => x.PricingStatus == MilkPricingStatus.Priced && !x.TotalAmount.HasValue)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return aggregate is null
            ? AcceptedAggregate.Empty
            : new AcceptedAggregate(aggregate.CollectionCount, aggregate.UniqueFarmerCount,
                aggregate.TotalMilkLitres, aggregate.CowMilkLitres, aggregate.BuffaloMilkLitres,
                aggregate.WeightedFatTotal, aggregate.WeightedSNFTotal, aggregate.PricedPurchaseValue,
                aggregate.HasMissingPricedAmount);
    }

    private IQueryable<MilkCollection> AcceptedCollections(ResolvedScope scope, DateOnly from, DateOnly to) =>
        FilteredCollections(scope, from, to).Where(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
            && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0);

    private IQueryable<MilkCollection> FilteredCollections(ResolvedScope scope, DateOnly from, DateOnly to)
    {
        var query = Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == scope.TenantId
            && x.CollectionDate >= from && x.CollectionDate <= to);
        if (scope.Filter.MilkType.HasValue) query = query.Where(x => x.MilkType == scope.Filter.MilkType.Value);
        if (scope.Filter.ShiftType.HasValue) query = query.Where(x => x.ShiftType == scope.Filter.ShiftType.Value);
        if (scope.Filter.RouteId.HasValue) query = query.Where(x => x.RouteId == scope.Filter.RouteId.Value);
        if (scope.Filter.FarmerId.HasValue) query = query.Where(x => x.FarmerId == scope.Filter.FarmerId.Value);
        if (scope.EffectiveCollectorId.HasValue) query = query.Where(x => x.CollectorId == scope.EffectiveCollectorId.Value);
        else if (scope.Filter.CollectorId.HasValue) query = query.Where(x => x.CollectorId == scope.Filter.CollectorId.Value);
        if (scope.Filter.CollectionStatus.HasValue) query = query.Where(x => x.CollectionStatus == scope.Filter.CollectionStatus.Value);
        if (scope.Filter.PricingStatus.HasValue) query = query.Where(x => x.PricingStatus == scope.Filter.PricingStatus.Value);
        if (scope.Filter.SyncStatus.HasValue) query = query.Where(x => x.SyncStatus == scope.Filter.SyncStatus.Value);
        if (!string.IsNullOrWhiteSpace(scope.Filter.Village))
        {
            var village = scope.Filter.Village.Trim();
            query = query.Where(x => Db.Farmers.Any(f => f.TenantId == scope.TenantId
                && f.Id == x.FarmerId && f.Village == village));
        }
        if (!string.IsNullOrWhiteSpace(scope.Filter.Search))
        {
            var search = scope.Filter.Search.Trim();
            query = query.Where(x => Db.Farmers.Any(f => f.TenantId == scope.TenantId
                && f.Id == x.FarmerId && (f.FarmerCode.Contains(search) || f.FullName.Contains(search))));
        }
        return query;
    }

    private async Task<ResolvedScope> ResolveScopeAsync(DashboardFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var tenantId = RequireTenantId();
        var isOwner = TenantContext.IsOwner;
        var isManager = TenantContext.IsManager;
        var isCollector = TenantContext.IsCollector;
        if (!isOwner && !isManager && !isCollector)
            throw new UnauthorizedAccessException("A dairy Owner, Manager or linked Collector account is required.");
        if (isManager && !await permissions.HasAsync(TenantMilkCollectionPermission.ReportsView, cancellationToken))
            throw new UnauthorizedAccessException("The Owner must grant you Reports.View permission.");
        if (filter.MilkType.HasValue && !Enum.IsDefined(filter.MilkType.Value))
            throw new OperationalOperationException("Choose a supported milk type.");
        if (filter.ShiftType.HasValue && !Enum.IsDefined(filter.ShiftType.Value))
            throw new OperationalOperationException("Choose a supported shift.");
        if ((filter.CollectionStatus.HasValue && !Enum.IsDefined(filter.CollectionStatus.Value))
            || (filter.PricingStatus.HasValue && !Enum.IsDefined(filter.PricingStatus.Value))
            || (filter.SyncStatus.HasValue && !Enum.IsDefined(filter.SyncStatus.Value)))
            throw new OperationalOperationException("Choose a supported collection, pricing, or synchronization status.");
        if ((filter.Search?.Length ?? 0) > 100 || (filter.Village?.Length ?? 0) > 100)
            throw new OperationalOperationException("Search and village filters must be 100 characters or fewer.");
        if (isCollector && filter.CollectorId.HasValue)
            throw new UnauthorizedAccessException("Collector dashboards are automatically restricted to the signed-in collector.");

        Guid? effectiveCollectorId = null;
        if (isCollector)
        {
            var userId = RequireUserId();
            effectiveCollectorId = await Db.Collectors.AsNoTracking().Where(x => x.TenantId == tenantId
                    && x.ApplicationUserId == userId && x.IsActive)
                .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(cancellationToken)
                ?? throw new UnauthorizedAccessException("This login is not linked to an active collector profile.");
        }

        var settings = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new OperationalOperationException("Set this dairy's time zone in collection rules before viewing the dashboard.");
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(settings); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The dairy's saved time zone is not recognized by this server."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The dairy's saved time zone is invalid."); }
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var (from, to) = ResolveRange(filter, today);
        return new ResolvedScope(tenantId, filter, effectiveCollectorId, isCollector, today, from, to);
    }

    private static (DateOnly From, DateOnly To) ResolveRange(DashboardFilter filter, DateOnly today)
    {
        var from = filter.From ?? (filter.To.HasValue ? filter.To.Value : today.AddDays(-6));
        var to = filter.To ?? today;
        if (from == DateOnly.MinValue || to == DateOnly.MinValue)
            throw new OperationalOperationException("Choose valid report dates.");
        if (from > to) throw new OperationalOperationException("Report start date must be on or before end date.");
        return (from, to);
    }

    private static decimal? WeightedAverage(decimal weightedTotal, decimal quantity) =>
        quantity > 0 ? weightedTotal / quantity : null;

    private sealed record ResolvedScope(Guid TenantId, DashboardFilter Filter, Guid? EffectiveCollectorId,
        bool IsCollector, DateOnly BusinessDate, DateOnly From, DateOnly To);

    private sealed class QualityTrendAccumulator
    {
        public int CollectionCount { get; set; }
        public decimal QuantityLitres { get; set; }
        public int SampleCount { get; set; }
        public int TestAttemptCount { get; set; }
        public int RetestAttemptCount { get; set; }
        public decimal AcceptedQuantityLitres { get; set; }
        public decimal RejectedQuantityLitres { get; set; }
        public decimal HeldQuantityLitres { get; set; }
        public decimal AcceptedTestQuantity { get; set; }
        public decimal WeightedFatTotal { get; set; }
        public decimal WeightedSNFTotal { get; set; }
    }

    private sealed record AcceptedAggregate(int CollectionCount, int UniqueFarmerCount, decimal TotalMilkLitres,
        decimal CowMilkLitres, decimal BuffaloMilkLitres, decimal WeightedFatTotal,
        decimal WeightedSNFTotal, decimal PricedPurchaseValue, bool HasMissingPricedAmount)
    {
        public static AcceptedAggregate Empty { get; } = new(0, 0, 0m, 0m, 0m, 0m, 0m, 0m, false);
    }
}
