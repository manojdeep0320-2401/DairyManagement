using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class MilkCollectionSyncService(
    ApplicationDbContext db,
    ITenantContext tenantContext,
    IMilkCollectionService collections)
    : TenantOperationsServiceBase(db, tenantContext), IMilkCollectionSyncService
{
    public async Task<MilkCollectionSyncResponse> SyncAsync(SyncMilkCollectionsRequest request,
        CancellationToken cancellationToken)
    {
        RequireTenantId();
        RequireUserId();
        if (request.Entries is null || request.Entries.Count is < 1 or > 100)
            throw new OperationalOperationException("A sync batch must contain between 1 and 100 collection entries.");

        var results = new List<MilkCollectionSyncItemResult>(request.Entries.Count);
        foreach (var entry in request.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry is null)
            {
                results.Add(new MilkCollectionSyncItemResult(Guid.Empty, MilkCollectionSyncOutcome.Rejected,
                    null, null, null, "The sync entry is missing."));
                continue;
            }
            try
            {
                var created = await collections.CreateOfflineAsync(entry.ToCollectionRequest(), cancellationToken);
                var outcome = created.AlreadyProcessed
                    ? MilkCollectionSyncOutcome.AlreadyProcessed
                    : created.Collection.SyncStatus == MilkCollectionSyncStatus.Conflict
                        ? MilkCollectionSyncOutcome.Conflict
                    : created.Collection.CollectionStatus == MilkCollectionStatus.RequiresReview
                        ? MilkCollectionSyncOutcome.RequiresReview
                        : MilkCollectionSyncOutcome.Accepted;
                results.Add(new MilkCollectionSyncItemResult(entry.ClientEntryId, outcome,
                    created.Collection.Id, created.Collection.ServerReceivedAtUtc,
                    created.Collection.RowVersion, outcome is MilkCollectionSyncOutcome.RequiresReview or MilkCollectionSyncOutcome.Conflict
                        ? created.Collection.ReviewReasons : null));
            }
            catch (OperationalOperationException exception)
            {
                results.Add(new MilkCollectionSyncItemResult(entry.ClientEntryId,
                    exception.IsConflict ? MilkCollectionSyncOutcome.Conflict : MilkCollectionSyncOutcome.Rejected,
                    null, null, null, exception.Message));
            }
            catch (UnauthorizedAccessException)
            {
                results.Add(new MilkCollectionSyncItemResult(entry.ClientEntryId,
                    MilkCollectionSyncOutcome.Rejected, null, null, null,
                    "The signed-in account is no longer authorized for this collection."));
            }
        }
        return new MilkCollectionSyncResponse(results);
    }

    public async Task<MilkCollectionSyncStatusResponse> GetStatusAsync(IReadOnlyCollection<Guid> clientEntryIds,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (clientEntryIds.Count > 100)
            throw new OperationalOperationException("Request sync status for at most 100 entries at a time.");
        if (clientEntryIds.Count == 0) return new MilkCollectionSyncStatusResponse([]);

        var query = Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId
            && clientEntryIds.Contains(x.ClientEntryId));
        if (TenantContext.IsCollector)
        {
            var userId = RequireUserId();
            var collectorId = await Db.Collectors.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.ApplicationUserId == userId && x.IsActive)
                .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(cancellationToken);
            if (!collectorId.HasValue)
                throw new UnauthorizedAccessException("This login is not linked to an active collector profile.");
            query = query.Where(x => x.CollectorId == collectorId.Value);
        }

        var rows = await query.Select(x => new MilkCollectionSyncStatusItem(x.ClientEntryId, x.Id,
            x.ServerReceivedAtUtc, x.CollectionStatus, Convert.ToBase64String(x.RowVersion)))
            .ToListAsync(cancellationToken);
        return new MilkCollectionSyncStatusResponse(rows);
    }
}
