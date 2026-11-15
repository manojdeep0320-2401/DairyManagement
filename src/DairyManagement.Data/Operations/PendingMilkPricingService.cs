using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class PendingMilkPricingService(ApplicationDbContext db, ITenantContext tenantContext,
    IMilkRateCalculator calculator, IMilkQualityService? qualityService = null)
    : TenantOperationsServiceBase(db, tenantContext), IPendingMilkPricingService
{
    public async Task<PendingMilkPricingBatchResult> ProcessAsync(int take, CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and Managers can process pending pricing.");
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var ledgerGoLiveAtUtc = await Db.Tenants.AsNoTracking()
            .Where(x => x.Id == tenantId).Select(x => (DateTimeOffset?)x.LedgerGoLiveAtUtc)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new OperationalOperationException("Farmer ledger cutover settings are missing. Apply the Module 6 database migration before repricing milk.");
        take = Math.Clamp(take, 1, 5000);
        var qualityPendingIds = await (from collection in Db.MilkCollections.AsNoTracking()
            where collection.TenantId == tenantId && collection.PricingStatus == MilkPricingStatus.PendingPricing
                && collection.CollectionStatus != MilkCollectionStatus.Settled
                && Db.MilkQualityDecisions.Where(d => d.TenantId == tenantId && d.MilkCollectionId == collection.Id)
                    .OrderByDescending(d => d.SequenceNumber).Select(d => d.AcceptedQuantityLitres).FirstOrDefault() > 0
                && !Db.FarmerSettlements.Any(s => s.TenantId == collection.TenantId && s.FarmerId == collection.FarmerId
                    && s.Status == FarmerSettlementStatus.Finalized && s.CycleStartDate <= collection.CollectionDate
                    && s.CycleEndDate >= collection.CollectionDate)
            orderby collection.CollectionDate, collection.CollectionTimeUtc, collection.Id
            select collection.Id).Take(take).ToListAsync(cancellationToken);
        var qualityPriced = 0;
        var qualityPending = 0;
        var qualitySkipped = 0;
        var errors = new List<string>();
        foreach (var id in qualityPendingIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (qualityService is not null && await qualityService.PriceAcceptedDecisionAsync(id, cancellationToken)) qualityPriced++;
                else qualityPending++;
            }
            catch (DbUpdateConcurrencyException) { qualitySkipped++; Db.ChangeTracker.Clear(); }
            catch (DbUpdateException exception)
            {
                errors.Add($"{id}: {exception.GetBaseException().Message}");
                Db.ChangeTracker.Clear();
                if (errors.Count >= 25) break;
            }
        }
        var selected = await Db.MilkCollections.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PricingStatus == MilkPricingStatus.PendingPricing
                && x.CollectionStatus != MilkCollectionStatus.Settled
                && !Db.MilkQualityDecisions.Any(d => d.TenantId == tenantId && d.MilkCollectionId == x.Id)
                && !Db.TenantQualityConfigurations.Where(c => c.TenantId == tenantId && c.EffectiveFrom <= x.CollectionDate)
                    .OrderByDescending(c => c.EffectiveFrom).ThenByDescending(c => c.VersionNumber)
                    .Select(c => c.QualityTestingRequired).FirstOrDefault()
                && !Db.FarmerSettlements.Any(s => s.TenantId == x.TenantId && s.FarmerId == x.FarmerId
                    && s.Status == FarmerSettlementStatus.Finalized && s.CycleStartDate <= x.CollectionDate
                    && s.CycleEndDate >= x.CollectionDate))
            .OrderBy(x => x.CollectionDate).ThenBy(x => x.CollectionTimeUtc).ThenBy(x => x.Id)
            .Take(take).ToListAsync(cancellationToken);

        var priced = 0;
        var stillPending = 0;
        var skipped = 0;
        foreach (var collection in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var pricingTimestamp = collection.ClientCreatedAtUtc ?? collection.CollectionTimeUtc;
                var quote = await calculator.CalculateAsync(tenantId, pricingTimestamp, collection.MilkType,
                    collection.QuantityLitres, collection.FatPercentage, collection.SNFPercentage, cancellationToken);
                await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
                var previous = await Db.MilkPricingHistories.AsNoTracking()
                    .Where(x => x.TenantId == tenantId && x.MilkCollectionId == collection.Id)
                    .OrderByDescending(x => x.CalculatedAtUtc).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);

                if (quote.Status == MilkPricingStatus.Priced)
                {
                    var affected = await Db.MilkCollections.Where(x => x.TenantId == tenantId && x.Id == collection.Id
                            && x.PricingStatus == MilkPricingStatus.PendingPricing && x.CollectionStatus != MilkCollectionStatus.Settled
                            && !Db.FarmerSettlements.Any(s => s.TenantId == x.TenantId && s.FarmerId == x.FarmerId
                                && s.Status == FarmerSettlementStatus.Finalized && s.CycleStartDate <= x.CollectionDate
                                && s.CycleEndDate >= x.CollectionDate))
                        .ExecuteUpdateAsync(update => update
                            .SetProperty(x => x.RatePerLitre, quote.RatePerLitre)
                            .SetProperty(x => x.TotalAmount, quote.TotalAmount)
                            .SetProperty(x => x.MilkRateChartId, quote.MilkRateChartId)
                            .SetProperty(x => x.MilkRateChartDetailId, quote.MilkRateChartDetailId)
                            .SetProperty(x => x.PricingStatus, MilkPricingStatus.Priced)
                            .SetProperty(x => x.UpdatedAtUtc, DateTimeOffset.UtcNow)
                            .SetProperty(x => x.UpdatedBy, actor), cancellationToken);
                    if (affected == 0)
                    {
                        skipped++;
                        await transaction.RollbackAsync(cancellationToken);
                        continue;
                    }
                    Db.MilkPricingHistories.Add(ToHistory(collection, quote, actor, previous,
                        MilkPricingAction.PendingCollectionPriced));
                    if (collection.CreatedAtUtc >= ledgerGoLiveAtUtc && quote.TotalAmount is decimal earnedAmount && earnedAmount > 0)
                    {
                        Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry
                        {
                            TenantId = tenantId,
                            FarmerId = collection.FarmerId,
                            EntryDate = collection.CollectionDate,
                            EntryType = FarmerLedgerEntryType.MilkEarning,
                            SourceType = FarmerLedgerSourceType.MilkCollection,
                            SourceId = collection.Id,
                            CreditAmount = earnedAmount,
                            Description = $"Milk collection · {collection.MilkType} · {collection.QuantityLitres:0.###} L",
                            PostedAtUtc = DateTimeOffset.UtcNow,
                            PostedBy = actor
                        });
                    }
                    AddAudit(tenantId, "MilkCollection", collection.Id, "PendingCollectionPriced", actor,
                        $"Chart {quote.MilkRateChartId}; rate {quote.RatePerLitre:0.00}; amount {quote.TotalAmount:0.00}.");
                    await Db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    priced++;
                }
                else
                {
                    Db.MilkPricingHistories.Add(ToHistory(collection, quote, actor, previous,
                        MilkPricingAction.PendingCollectionAttempted));
                    await Db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    stillPending++;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                skipped++;
                Db.ChangeTracker.Clear();
            }
            catch (DbUpdateException exception)
            {
                errors.Add($"{collection.Id}: {exception.GetBaseException().Message}");
                Db.ChangeTracker.Clear();
                if (errors.Count >= 25) break;
            }
        }

        return new PendingMilkPricingBatchResult(selected.Count + qualityPendingIds.Count, priced + qualityPriced,
            stillPending + qualityPending, skipped + qualitySkipped, errors);
    }

    private static MilkPricingHistory ToHistory(MilkCollection collection, MilkPricingResult quote, string actor,
        Guid? previousId, MilkPricingAction action) => new()
    {
        TenantId = collection.TenantId,
        MilkCollectionId = collection.Id,
        MilkRateChartId = quote.MilkRateChartId,
        MilkRateChartDetailId = quote.MilkRateChartDetailId,
        PreviousPricingHistoryId = previousId,
        MilkType = collection.MilkType,
        PricingStatus = quote.Status,
        PricingAction = action,
        PricingTimestampUtc = quote.PricingTimestampUtc,
        AppliedQuantityLitres = collection.QuantityLitres,
        AppliedFatPercentage = collection.FatPercentage,
        AppliedSNFPercentage = collection.SNFPercentage,
        AppliedRatePerLitre = quote.RatePerLitre,
        CalculatedAmount = quote.TotalAmount,
        PricingReason = quote.PendingReason,
        CalculatedAtUtc = DateTimeOffset.UtcNow,
        CalculatedBy = actor
    };
}
