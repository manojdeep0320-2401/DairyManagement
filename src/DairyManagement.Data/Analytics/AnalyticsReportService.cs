using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Analytics;

/// <summary>Tenant-scoped report queries. Row aggregation and pagination stay in SQL.</summary>
public sealed class AnalyticsReportService : TenantOperationsServiceBase, IAnalyticsReportService
{
    private readonly ITenantMilkCollectionPermissionService permissions;

    public AnalyticsReportService(ApplicationDbContext db, ITenantContext tenantContext,
        ITenantMilkCollectionPermissionService permissions) : base(db, tenantContext) => this.permissions = permissions;

    public Task<DashboardPage<MilkCollectionReportRow>> GetCollectionsAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
        => GetCollectionRowsAsync(filter, page, pageSize, false, false, cancellationToken);

    public Task<DashboardPage<MilkCollectionReportRow>> GetCollectionsForExportAsync(
        DashboardFilter filter, int page, int pageSize, string reportKind, CancellationToken cancellationToken)
    {
        var variant = reportKind?.Trim().ToLowerInvariant() ?? "collections";
        var selectedFilter = variant == "pending-pricing"
            ? filter with { PricingStatus = MilkPricingStatus.PendingPricing } : filter;
        return GetCollectionRowsAsync(selectedFilter, page, pageSize, variant == "sync-exceptions", true, cancellationToken);
    }

    public Task<DashboardPage<MilkCollectionReportRow>> GetPendingPricingAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
        => GetCollectionRowsAsync(filter with { PricingStatus = MilkPricingStatus.PendingPricing },
            page, pageSize, false, false, cancellationToken);

    public Task<DashboardPage<MilkCollectionReportRow>> GetSyncExceptionsAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
        => GetCollectionRowsAsync(filter, page, pageSize, true, false, cancellationToken);

    private async Task<DashboardPage<MilkCollectionReportRow>> GetCollectionRowsAsync(
        DashboardFilter filter, int page, int pageSize, bool syncExceptionsOnly, bool requireExportPermission,
        CancellationToken cancellationToken)
    {
        var tenantId = requireExportPermission
            ? await RequireExportAccessAsync(cancellationToken)
            : await RequireReportsViewAsync(cancellationToken);
        var (startDate, endDate) = await ResolveRangeAsync(filter, cancellationToken);
        page = NormalizePage(ref page, ref pageSize);
        var collectionQuery = FilteredCollections(tenantId, filter, startDate, endDate);
        if (syncExceptionsOnly)
            collectionQuery = collectionQuery.Where(x => x.SyncStatus != MilkCollectionSyncStatus.ServerRecorded
                || x.CollectionStatus == MilkCollectionStatus.RequiresReview
                || x.PricingStatus == MilkPricingStatus.RequiresReview);
        var query = from collection in collectionQuery
                    join farmer in Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on collection.FarmerId equals farmer.Id
                    select new
                    {
                        collection.Id, collection.CollectionDate, collection.ShiftType, collection.MilkType,
                        FarmerCode = farmer.FarmerCode, FarmerName = farmer.FullName, farmer.Village,
                        collection.CollectorId, collection.RouteId, collection.QuantityLitres,
                        collection.FatPercentage, collection.SNFPercentage, collection.RatePerLitre,
                        collection.TotalAmount, collection.PricingStatus, collection.CollectionStatus,
                        collection.SyncStatus
                    };
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.CollectionDate).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var collectorIds = rows.Where(x => x.CollectorId.HasValue).Select(x => x.CollectorId!.Value).Distinct().ToArray();
        var routeIds = rows.Where(x => x.RouteId.HasValue).Select(x => x.RouteId!.Value).Distinct().ToArray();
        var collectors = await Db.Collectors.AsNoTracking().Where(x => x.TenantId == tenantId && collectorIds.Contains(x.Id))
            .Select(x => new { x.Id, x.CollectorCode, x.FullName }).ToDictionaryAsync(x => x.Id, cancellationToken);
        var routes = await Db.CollectionRoutes.AsNoTracking().Where(x => x.TenantId == tenantId && routeIds.Contains(x.Id))
            .Select(x => new { x.Id, x.RouteCode, x.RouteName }).ToDictionaryAsync(x => x.Id, cancellationToken);
        var items = rows.Select(row => new MilkCollectionReportRow(row.Id, row.CollectionDate, row.ShiftType,
            row.MilkType, row.FarmerCode, row.FarmerName, row.Village,
            row.CollectorId.HasValue && collectors.TryGetValue(row.CollectorId.Value, out var collector) ? collector.CollectorCode : null,
            row.CollectorId.HasValue && collectors.TryGetValue(row.CollectorId.Value, out collector) ? collector.FullName : null,
            row.RouteId.HasValue && routes.TryGetValue(row.RouteId.Value, out var route) ? route.RouteCode : null,
            row.RouteId.HasValue && routes.TryGetValue(row.RouteId.Value, out route) ? route.RouteName : null,
            row.QuantityLitres, row.FatPercentage, row.SNFPercentage, row.RatePerLitre, row.TotalAmount,
            row.PricingStatus, row.CollectionStatus, row.SyncStatus)).ToArray();
        return new DashboardPage<MilkCollectionReportRow>(items, page, pageSize, total);
    }

    public async Task<DashboardPage<FarmerAnalyticsReportRow>> GetFarmersAsync(
        DashboardFilter filter, int page, int pageSize, string? sortBy, bool descending,
        CancellationToken cancellationToken)
    {
        var tenantId = await RequireReportsViewAsync(cancellationToken);
        var (startDate, endDate) = await ResolveRangeAsync(filter, cancellationToken);
        page = NormalizePage(ref page, ref pageSize);
        var collections = FilteredCollections(tenantId, filter, startDate, endDate);
        var accepted = collections.Where(x => x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
            && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                || x.CollectionStatus == MilkCollectionStatus.Settled) && x.QuantityLitres > 0);
        var farmerQuery = Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (filter.FarmerId.HasValue) farmerQuery = farmerQuery.Where(x => x.Id == filter.FarmerId.Value);
        if (!string.IsNullOrWhiteSpace(filter.Village))
        {
            var village = filter.Village.Trim();
            farmerQuery = farmerQuery.Where(x => x.Village == village);
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            farmerQuery = farmerQuery.Where(x => x.FarmerCode.Contains(search) || x.FullName.Contains(search));
        }
        var query = farmerQuery.Select(farmer => new
        {
            farmer.Id, farmer.FarmerCode, farmer.FullName, farmer.Village, farmer.IsActive,
            CollectionCount = accepted.Count(x => x.FarmerId == farmer.Id),
            UniqueCollectionDays = accepted.Where(x => x.FarmerId == farmer.Id)
                .Select(x => x.CollectionDate).Distinct().Count(),
            TotalMilkLitres = accepted.Where(x => x.FarmerId == farmer.Id)
                .Sum(x => (decimal?)x.QuantityLitres) ?? 0m,
            CowMilkLitres = accepted.Where(x => x.FarmerId == farmer.Id && x.MilkType == MilkType.Cow)
                .Sum(x => (decimal?)x.QuantityLitres) ?? 0m,
            BuffaloMilkLitres = accepted.Where(x => x.FarmerId == farmer.Id && x.MilkType == MilkType.Buffalo)
                .Sum(x => (decimal?)x.QuantityLitres) ?? 0m,
            WeightedFatTotal = accepted.Where(x => x.FarmerId == farmer.Id)
                .Sum(x => (decimal?)(x.QuantityLitres * x.FatPercentage)) ?? 0m,
            WeightedSNFTotal = accepted.Where(x => x.FarmerId == farmer.Id)
                .Sum(x => (decimal?)(x.QuantityLitres * x.SNFPercentage)) ?? 0m,
            PricedPurchaseValue = accepted.Where(x => x.FarmerId == farmer.Id && x.PricingStatus == MilkPricingStatus.Priced
                    && x.TotalAmount.HasValue).Sum(x => x.TotalAmount) ?? 0m,
            PendingPricingCount = collections.Count(x => x.FarmerId == farmer.Id
                && x.PricingStatus == MilkPricingStatus.PendingPricing)
        });
        var total = await query.CountAsync(cancellationToken);
        var ordered = sortBy?.ToLowerInvariant() switch
        {
            "name" => descending ? query.OrderByDescending(x => x.FullName) : query.OrderBy(x => x.FullName),
            "value" => descending ? query.OrderByDescending(x => x.PricedPurchaseValue) : query.OrderBy(x => x.PricedPurchaseValue),
            "count" => descending ? query.OrderByDescending(x => x.CollectionCount) : query.OrderBy(x => x.CollectionCount),
            _ => descending ? query.OrderByDescending(x => x.TotalMilkLitres) : query.OrderBy(x => x.TotalMilkLitres)
        };
        var rows = await ordered.ThenBy(x => x.FarmerCode).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        var items = rows.Select(x => new FarmerAnalyticsReportRow(x.Id, x.FarmerCode, x.FullName, x.Village,
            x.IsActive, x.CollectionCount, x.UniqueCollectionDays, x.TotalMilkLitres, x.CowMilkLitres,
            x.BuffaloMilkLitres, Weighted(x.WeightedFatTotal, x.TotalMilkLitres),
            Weighted(x.WeightedSNFTotal, x.TotalMilkLitres), x.PricedPurchaseValue, x.PendingPricingCount)).ToArray();
        return new DashboardPage<FarmerAnalyticsReportRow>(items, page, pageSize, total);
    }

    public async Task<DashboardPage<VillageAnalyticsReportRow>> GetVillagesAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = await RequireReportsViewAsync(cancellationToken);
        var (startDate, endDate) = await ResolveRangeAsync(filter, cancellationToken);
        page = NormalizePage(ref page, ref pageSize);
        var accepted = FilteredCollections(tenantId, filter, startDate, endDate).Where(x =>
            x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded && x.QuantityLitres > 0
            && (x.CollectionStatus == MilkCollectionStatus.Recorded || x.CollectionStatus == MilkCollectionStatus.Corrected
                || x.CollectionStatus == MilkCollectionStatus.Settled));
        var query = from collection in accepted
                    join farmer in Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on collection.FarmerId equals farmer.Id
                    group new { collection, farmer } by farmer.Village into groupRows
                    select new
                    {
                        Village = groupRows.Key,
                        CollectionCount = groupRows.Count(),
                        UniqueFarmerCount = groupRows.Select(x => x.farmer.Id).Distinct().Count(),
                        TotalMilkLitres = groupRows.Sum(x => x.collection.QuantityLitres),
                        CowMilkLitres = groupRows.Sum(x => x.collection.MilkType == MilkType.Cow ? x.collection.QuantityLitres : 0m),
                        BuffaloMilkLitres = groupRows.Sum(x => x.collection.MilkType == MilkType.Buffalo ? x.collection.QuantityLitres : 0m),
                        FatTotal = groupRows.Sum(x => x.collection.QuantityLitres * x.collection.FatPercentage),
                        SnfTotal = groupRows.Sum(x => x.collection.QuantityLitres * x.collection.SNFPercentage),
                        PurchaseValue = groupRows.Sum(x => x.collection.PricingStatus == MilkPricingStatus.Priced
                            && x.collection.TotalAmount.HasValue ? x.collection.TotalAmount.Value : 0m)
                    };
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.TotalMilkLitres).ThenBy(x => x.Village)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new DashboardPage<VillageAnalyticsReportRow>(rows.Select(x => new VillageAnalyticsReportRow(x.Village,
            x.CollectionCount, x.UniqueFarmerCount, x.TotalMilkLitres, x.CowMilkLitres, x.BuffaloMilkLitres,
            Weighted(x.FatTotal, x.TotalMilkLitres), Weighted(x.SnfTotal, x.TotalMilkLitres), x.PurchaseValue)).ToArray(),
            page, pageSize, total);
    }

    public async Task<DashboardPage<FarmerOutstandingReportRow>> GetOutstandingAsync(
        DashboardFilter filter, int page, int pageSize, string? sortBy, bool descending,
        CancellationToken cancellationToken)
    {
        var tenantId = await RequireFinancialReportsAsync(cancellationToken);
        page = NormalizePage(ref page, ref pageSize);
        var ledgerEntries = Db.FarmerLedgerEntries.AsNoTracking().Where(x => x.TenantId == tenantId);
        var query = Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId).Select(farmer => new
        {
            farmer.Id, farmer.FarmerCode, farmer.FullName, farmer.IsActive,
            Balance = ledgerEntries.Where(entry => entry.FarmerId == farmer.Id)
                .Sum(entry => (decimal?)(entry.CreditAmount - entry.DebitAmount)) ?? 0m
        });
        if (filter.FarmerId.HasValue) query = query.Where(x => x.Id == filter.FarmerId.Value);
        var total = await query.CountAsync(cancellationToken);
        var ordered = sortBy?.ToLowerInvariant() switch
        {
            "name" => descending ? query.OrderByDescending(x => x.FullName) : query.OrderBy(x => x.FullName),
            "balance" => descending ? query.OrderByDescending(x => x.Balance) : query.OrderBy(x => x.Balance),
            _ => descending ? query.OrderByDescending(x => x.Balance > 0 ? x.Balance : 0m)
                : query.OrderBy(x => x.Balance > 0 ? x.Balance : 0m)
        };
        var rows = await ordered.ThenBy(x => x.FarmerCode).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new DashboardPage<FarmerOutstandingReportRow>(rows.Select(x => new FarmerOutstandingReportRow(
            x.Id, x.FarmerCode, x.FullName, x.IsActive, x.Balance, Math.Max(0m, x.Balance))).ToArray(), page, pageSize, total);
    }

    public async Task<DashboardPage<SettlementCycleReportRow>> GetSettlementCyclesAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = await RequireFinancialReportsAsync(cancellationToken);
        var (startDate, endDate) = await ResolveRangeAsync(filter, cancellationToken);
        page = NormalizePage(ref page, ref pageSize);
        var query = from settlement in Db.FarmerSettlements.AsNoTracking().Where(x => x.TenantId == tenantId
                        && x.CycleEndDate >= startDate && x.CycleStartDate <= endDate)
                    join farmer in Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on settlement.FarmerId equals farmer.Id
                    select new
                    {
                        Settlement = settlement,
                        farmer.FarmerCode,
                        farmer.FullName,
                        Addenda = Db.FarmerSettlementAddenda.AsNoTracking().Where(x => x.TenantId == tenantId
                                && x.SettlementId == settlement.Id && x.Status == FarmerSettlementAddendumStatus.Approved)
                            .Sum(x => (decimal?)x.Amount) ?? 0m,
                        NetPaid = Db.FarmerPayments.AsNoTracking().Where(x => x.TenantId == tenantId
                                && x.SettlementId == settlement.Id)
                            .Sum(x => (decimal?)(x.Amount - x.ReversedAmount)) ?? 0m
                    };
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.Settlement.CycleStartDate)
            .ThenBy(x => x.FarmerCode).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var items = rows.Select(x =>
        {
            var payable = x.Settlement.TotalMilkAmount + x.Addenda;
            return new SettlementCycleReportRow(x.Settlement.Id, x.Settlement.FarmerId, x.FarmerCode,
                x.FullName, x.Settlement.CycleStartDate, x.Settlement.CycleEndDate, x.Settlement.Status,
                x.Settlement.TotalMilkAmount, x.Addenda, payable, x.NetPaid, Math.Max(0m, payable - x.NetPaid));
        }).ToArray();
        return new DashboardPage<SettlementCycleReportRow>(items, page, pageSize, total);
    }

    private async Task<Guid> RequireReportsViewAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (!TenantContext.IsOwner && (!TenantContext.IsManager
            || !await permissions.HasAsync(TenantMilkCollectionPermission.ReportsView, cancellationToken)))
            throw new UnauthorizedAccessException("Owner access or the Manager Reports.View grant is required.");
        return tenantId;
    }

    private async Task<Guid> RequireFinancialReportsAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireReportsViewAsync(cancellationToken);
        if (!TenantContext.IsOwner && !await permissions.HasAsync(TenantMilkCollectionPermission.ViewFarmerLedger, cancellationToken))
            throw new UnauthorizedAccessException("The Owner must grant you View farmer ledger permission.");
        return tenantId;
    }

    private async Task<Guid> RequireExportAccessAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (!TenantContext.IsOwner && (!TenantContext.IsManager
            || !await permissions.HasAsync(TenantMilkCollectionPermission.ReportsExport, cancellationToken)))
            throw new UnauthorizedAccessException("Owner access or the Manager Reports.Export grant is required.");
        return tenantId;
    }

    private IQueryable<MilkCollection> FilteredCollections(Guid tenantId, DashboardFilter filter, DateOnly from, DateOnly to)
    {
        var query = Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.CollectionDate >= from && x.CollectionDate <= to);
        if (filter.MilkType.HasValue) query = query.Where(x => x.MilkType == filter.MilkType.Value);
        if (filter.ShiftType.HasValue) query = query.Where(x => x.ShiftType == filter.ShiftType.Value);
        if (filter.RouteId.HasValue) query = query.Where(x => x.RouteId == filter.RouteId.Value);
        if (filter.CollectorId.HasValue) query = query.Where(x => x.CollectorId == filter.CollectorId.Value);
        if (filter.FarmerId.HasValue) query = query.Where(x => x.FarmerId == filter.FarmerId.Value);
        if (filter.CollectionStatus.HasValue) query = query.Where(x => x.CollectionStatus == filter.CollectionStatus.Value);
        if (filter.PricingStatus.HasValue) query = query.Where(x => x.PricingStatus == filter.PricingStatus.Value);
        if (filter.SyncStatus.HasValue) query = query.Where(x => x.SyncStatus == filter.SyncStatus.Value);
        if (!string.IsNullOrWhiteSpace(filter.Village))
        {
            var village = filter.Village.Trim();
            query = query.Where(x => Db.Farmers.Any(f => f.TenantId == tenantId && f.Id == x.FarmerId && f.Village == village));
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(x => Db.Farmers.Any(f => f.TenantId == tenantId && f.Id == x.FarmerId
                && (f.FarmerCode.Contains(search) || f.FullName.Contains(search))));
        }
        return query;
    }

    private async Task<(DateOnly From, DateOnly To)> ResolveRangeAsync(DashboardFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if ((filter.MilkType.HasValue && !Enum.IsDefined(filter.MilkType.Value))
            || (filter.ShiftType.HasValue && !Enum.IsDefined(filter.ShiftType.Value))
            || (filter.CollectionStatus.HasValue && !Enum.IsDefined(filter.CollectionStatus.Value))
            || (filter.PricingStatus.HasValue && !Enum.IsDefined(filter.PricingStatus.Value))
            || (filter.SyncStatus.HasValue && !Enum.IsDefined(filter.SyncStatus.Value)))
            throw new OperationalOperationException("One or more report filters are invalid.");
        if ((filter.Search?.Length ?? 0) > 100 || (filter.Village?.Length ?? 0) > 100)
            throw new OperationalOperationException("Search and village filters must be 100 characters or fewer.");
        var tenantId = RequireTenantId();
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new OperationalOperationException("Configure the dairy time zone before viewing reports.");
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The dairy time zone is not recognized by this server."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The dairy time zone is invalid."); }
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var from = filter.From ?? (filter.To ?? today).AddDays(-6);
        var to = filter.To ?? today;
        if (from > to) throw new OperationalOperationException("Report start date must be on or before its end date.");
        return (from, to);
    }

    private static int NormalizePage(ref int page, ref int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        return page;
    }

    private static decimal? Weighted(decimal total, decimal quantity) => quantity > 0m ? total / quantity : null;
}
