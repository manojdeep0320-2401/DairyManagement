using System.Data;
using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

/// <summary>Tenant/centre scoped workflows for receipts, quality quarantine, milk ledger and operations.</summary>
public sealed partial class ChillingOperationsService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions) : TenantOperationsServiceBase(db, tenantContext), IChillingOperationsService
{
    public async Task<ChillingSettingsDetails> GetSettingsAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        var row = await Db.TenantChillingSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        return row is null ? new ChillingSettingsDetails(null, null, null, null, null, null, DateTimeOffset.MinValue, "") : ToSettings(row);
    }

    public async Task<ChillingSettingsDetails> UpdateSettingsAsync(TenantChillingSettingsRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequireOwnerOrPermissionAsync(TenantMilkCollectionPermission.ChillingSettingsManage, ct);
        if (!ValidLimits(request.WarningMinimumCelsius, request.WarningMaximumCelsius)
            || !ValidLimits(request.CriticalMinimumCelsius, request.CriticalMaximumCelsius)
            || (request.CriticalMinimumCelsius.HasValue && request.WarningMinimumCelsius.HasValue
                && request.CriticalMinimumCelsius > request.WarningMinimumCelsius)
            || (request.CriticalMaximumCelsius.HasValue && request.WarningMaximumCelsius.HasValue
                && request.CriticalMaximumCelsius < request.WarningMaximumCelsius))
            throw new OperationalOperationException("Temperature limits must be ordered and critical limits must be at least as strict as warning limits.");
        var row = await Db.TenantChillingSettings.SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        if (row is null)
        {
            row = new TenantChillingSettings { TenantId = tenant, UpdatedBy = actor };
            Db.TenantChillingSettings.Add(row);
        }
        row.WarningMinimumCelsius = request.WarningMinimumCelsius; row.WarningMaximumCelsius = request.WarningMaximumCelsius;
        row.CriticalMinimumCelsius = request.CriticalMinimumCelsius; row.CriticalMaximumCelsius = request.CriticalMaximumCelsius;
        row.StaleReadingAfterMinutes = request.StaleReadingAfterMinutes; row.MissingReadingAfterMinutes = request.MissingReadingAfterMinutes;
        row.UpdatedAtUtc = DateTimeOffset.UtcNow; row.UpdatedBy = actor; Touch(row);
        AddAudit(tenant, "TenantChillingSettings", tenant, "TemperaturePolicyUpdated", actor,
            $"Warning={row.WarningMinimumCelsius}..{row.WarningMaximumCelsius}; critical={row.CriticalMinimumCelsius}..{row.CriticalMaximumCelsius}; stale={row.StaleReadingAfterMinutes}; missing={row.MissingReadingAfterMinutes}.");
        await Db.SaveChangesAsync(ct);
        return ToSettings(row);
    }

    public async Task<MilkReceiptDetails> PostReceiptAsync(CreateMilkReceiptRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId(); var actor = RequireUserId();
        await EnsureCentreAccessAsync(tenant, request.CentreId, TenantMilkCollectionPermission.ChillingReceiptsManage, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A non-empty idempotency key is required.");
        if (request.Sources is null || request.Sources.Count == 0) throw new OperationalOperationException("Add at least one source collection.");
        var prior = await Db.MilkReceipts.AsNoTracking().Where(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey)
            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (prior.HasValue) return (await GetReceiptAsync(prior.Value, ct))!;

        var centre = await ActiveCentreAsync(tenant, request.CentreId, ct);
        var tank = await ActiveTankAsync(tenant, request.TankId, ct);
        if (tank.ChillingCentreId != centre.Id) throw new OperationalOperationException("Select a storage tank in the receipt centre.");
        if (tank.IsQuarantineOnly) throw new OperationalOperationException("Normal milk receipts cannot use a quarantine-only tank.");
        if (tank.IsUnderMaintenance) throw new OperationalOperationException("Milk cannot be received into a tank under maintenance.");
        var receiptNumber = NormalizeBusinessCode(request.ReceiptNumber, "Receipt number", 32);
        if (await Db.MilkReceipts.AnyAsync(x => x.TenantId == tenant && x.ReceiptNumber == receiptNumber, ct))
            throw new OperationalOperationException("That receipt number already exists in this dairy.", isConflict: true);
        if (request.Sources.Select(x => x.MilkCollectionId).Where(x => x.HasValue).Distinct().Count()
            != request.Sources.Count(x => x.MilkCollectionId.HasValue))
            throw new OperationalOperationException("A collection can appear only once on a receipt.");

        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var receipt = new MilkReceipt
        {
            TenantId = tenant, CentreId = centre.Id, TankId = tank.Id, ReceiptNumber = receiptNumber,
            Status = MilkReceiptStatus.Posted, ReceivedAtUtc = request.ReceivedAtUtc == default ? DateTimeOffset.UtcNow : request.ReceivedAtUtc.ToUniversalTime(),
            ReceivedBy = actor, IdempotencyKey = request.IdempotencyKey, Remarks = CleanOptional(request.Remarks)
        };
        Db.MilkReceipts.Add(receipt); Touch(receipt);
        var acceptedTotal = 0m; var heldTotal = 0m; var rejectedTotal = 0m; var receiptTotal = 0m;
        for (var index = 0; index < request.Sources.Count; index++)
        {
            var sourceRequest = request.Sources[index];
            if (!sourceRequest.MilkCollectionId.HasValue || sourceRequest.SourceType != "Collection"
                || sourceRequest.SourceReferenceId != sourceRequest.MilkCollectionId.Value)
                throw new OperationalOperationException("Receipt sources must reference an existing milk collection. Transfers are received through the transfer workflow.");
            if (!Enum.IsDefined(sourceRequest.MilkType)) throw new OperationalOperationException("Choose a valid milk type.");
            if (sourceRequest.ReceivedQuantityLitres <= 0 || sourceRequest.AcceptedQuantityLitres < 0
                || sourceRequest.HeldQuantityLitres < 0 || sourceRequest.RejectedQuantityLitres < 0
                || sourceRequest.AcceptedQuantityLitres + sourceRequest.HeldQuantityLitres + sourceRequest.RejectedQuantityLitres
                    != sourceRequest.ReceivedQuantityLitres)
                throw new OperationalOperationException("Each receipt line must exactly allocate its received quantity to accepted, held and rejected litres.");
            EnsureMilkCompatibility(tank, sourceRequest.MilkType);
            var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.Id == sourceRequest.MilkCollectionId.Value, ct)
                ?? throw new OperationalOperationException("A referenced collection was not found in this dairy.");
            if (collection.SyncStatus != MilkCollectionSyncStatus.ServerRecorded || collection.CollectionStatus == MilkCollectionStatus.RequiresReview
                || collection.QuantityLitres <= 0 || collection.MilkType != sourceRequest.MilkType)
                throw new OperationalOperationException("Only a server-recorded collection that is not under review can be received; milk type must match the collection.");
            var priorReceived = await Db.MilkReceiptSources.Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id)
                .SumAsync(x => (decimal?)x.ReceivedQuantityLitres, ct) ?? 0m;
            if (priorReceived + sourceRequest.ReceivedQuantityLitres > collection.QuantityLitres)
                throw new OperationalOperationException("The receipt would make cumulative physical receipts exceed the original collection quantity.");
            if (priorReceived + sourceRequest.ReceivedQuantityLitres != collection.QuantityLitres
                && string.IsNullOrWhiteSpace(sourceRequest.DiscrepancyReason))
                throw new OperationalOperationException("Enter a reason when the collection is only partially received or differs from the collected quantity.");

            var withdrawalLinks = await Db.MilkWithdrawalBatchLinks.Where(x => x.TenantId == tenant
                && x.MilkCollectionId == collection.Id).ToListAsync(ct);
            if (withdrawalLinks.Count > 0)
            {
                var declaration = await Db.RestrictedMilkDeclarations.SingleOrDefaultAsync(x => x.TenantId == tenant
                    && x.MilkCollectionId == collection.Id, ct)
                    ?? throw new OperationalOperationException("Restricted milk has no review record and cannot enter chilling stock.");
                if (collection.IsWithdrawalHold || declaration.ReviewStatus is RestrictedMilkReviewStatus.Pending or RestrictedMilkReviewStatus.Rejected)
                    throw new OperationalOperationException("This collection remains on withdrawal hold until a veterinarian reviews it.");
                if (declaration.ReviewStatus == RestrictedMilkReviewStatus.ClearedByVeterinarian
                    && await (from link in Db.MilkWithdrawalBatchLinks
                        join restriction in Db.MilkWithdrawalRestrictions on new { Id = link.RestrictionId, link.TenantId } equals new { restriction.Id, restriction.TenantId }
                        where link.TenantId == tenant && link.MilkCollectionId == collection.Id
                            && restriction.Status != MilkWithdrawalStatus.Cleared
                        select link.Id).AnyAsync(ct))
                    throw new OperationalOperationException("A linked withdrawal restriction was reopened. This collection is not cleared for receipt.");
                if (declaration.ReviewStatus == RestrictedMilkReviewStatus.SegregationApproved)
                {
                    var alreadySegregated = await Db.MilkReceiptSources.Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id)
                        .SumAsync(x => (decimal?)(x.HeldQuantityLitres + x.RejectedQuantityLitres), ct) ?? 0m;
                    var required = Math.Max(0m, (declaration.SegregatedQuantityLitres ?? collection.QuantityLitres) - alreadySegregated);
                    if (sourceRequest.HeldQuantityLitres + sourceRequest.RejectedQuantityLitres < required)
                        throw new OperationalOperationException($"At least {required:0.###} L from the veterinarian-approved restricted volume must be held or rejected on this receipt.");
                }
            }

            var (maxAccepted, maxHeld, maxRejected, decisionId) = await GetQualityAllocationAsync(tenant, collection, priorReceived, ct);
            if (sourceRequest.AcceptedQuantityLitres > maxAccepted || sourceRequest.HeldQuantityLitres > maxHeld
                || sourceRequest.RejectedQuantityLitres > maxRejected)
                throw new OperationalOperationException("The receipt quality allocation exceeds Module 10's current accepted, held or rejected decision.");

            var receiptSource = new MilkReceiptSource
            {
                TenantId = tenant, ReceiptId = receipt.Id, MilkCollectionId = collection.Id, SourceType = "Collection",
                SourceReferenceId = collection.Id, MilkType = collection.MilkType,
                ReceivedQuantityLitres = sourceRequest.ReceivedQuantityLitres,
                AcceptedQuantityLitres = sourceRequest.AcceptedQuantityLitres, HeldQuantityLitres = sourceRequest.HeldQuantityLitres,
                RejectedQuantityLitres = sourceRequest.RejectedQuantityLitres, QualityDecisionId = decisionId,
                DiscrepancyReason = CleanOptional(sourceRequest.DiscrepancyReason)
            };
            Db.MilkReceiptSources.Add(receiptSource);
            var stockQuantity = sourceRequest.AcceptedQuantityLitres + sourceRequest.HeldQuantityLitres;
            var batch = new MilkBatch
            {
                TenantId = tenant, CentreId = centre.Id, MilkType = collection.MilkType,
                QualityStatus = sourceRequest.HeldQuantityLitres > 0 ? MilkBatchQualityStatus.Quarantined
                    : sourceRequest.RejectedQuantityLitres == sourceRequest.ReceivedQuantityLitres ? MilkBatchQualityStatus.Rejected
                    : decisionId.HasValue ? MilkBatchQualityStatus.Accepted : MilkBatchQualityStatus.UntestedAccepted,
                BatchNumber = CreateBatchNumber(receipt.Id, index), OriginalQuantityLitres = Math.Max(stockQuantity, sourceRequest.ReceivedQuantityLitres), CreatedBy = actor
            };
            Db.MilkBatches.Add(batch); receiptSource.BatchId = batch.Id;
            Db.MilkBatchSources.Add(new MilkBatchSource
            {
                TenantId = tenant, BatchId = batch.Id, MilkCollectionId = collection.Id, SourceType = "Collection",
                SourceReferenceId = collection.Id, OriginalQuantityLitres = sourceRequest.ReceivedQuantityLitres
            });
            foreach (var link in withdrawalLinks) link.MilkBatchId = batch.Id;
            if (sourceRequest.AcceptedQuantityLitres > 0)
                AddMovement(tenant, MilkStockMovementType.Receipt, MilkStockLocationType.Tank, centre.Id, tank.Id,
                    null, batch.Id, false, sourceRequest.AcceptedQuantityLitres, 0, "MilkReceipt", receipt.Id,
                    DeterministicGuid(receiptSource.Id, "accepted"), actor, receipt.ReceiptNumber);
            if (sourceRequest.HeldQuantityLitres > 0)
                AddMovement(tenant, MilkStockMovementType.Receipt, MilkStockLocationType.Tank, centre.Id, tank.Id,
                    null, batch.Id, true, sourceRequest.HeldQuantityLitres, 0, "MilkReceipt", receipt.Id,
                    DeterministicGuid(receiptSource.Id, "held"), actor, receipt.ReceiptNumber);
            acceptedTotal += sourceRequest.AcceptedQuantityLitres; heldTotal += sourceRequest.HeldQuantityLitres;
            rejectedTotal += sourceRequest.RejectedQuantityLitres; receiptTotal += sourceRequest.ReceivedQuantityLitres;
        }
        var currentTankBalance = await GetTankBalanceAsync(tenant, tank.Id, ct);
        if (currentTankBalance.Total + acceptedTotal + heldTotal > tank.CapacityLitres)
            throw new OperationalOperationException("This receipt would exceed the tank's capacity.");
        receipt.ReceivedQuantityLitres = receiptTotal;
        receipt.QualityStatus = heldTotal > 0
            ? acceptedTotal > 0 ? MilkReceiptQualityStatus.PartiallyAccepted : MilkReceiptQualityStatus.OnHold
            : rejectedTotal == receiptTotal ? MilkReceiptQualityStatus.Rejected
            : rejectedTotal > 0 ? MilkReceiptQualityStatus.PartiallyAccepted : MilkReceiptQualityStatus.Accepted;
        BumpTank(tank, actor); AddAudit(tenant, "MilkReceipt", receipt.Id, "MilkReceiptPosted", actor,
            $"{receipt.ReceiptNumber}; received={receiptTotal}; accepted={acceptedTotal}; held={heldTotal}; rejected={rejectedTotal}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Tank stock changed at the same time. Refresh stock and submit the receipt again.", isConflict: true); }
        return (await GetReceiptAsync(receipt.Id, ct))!;
    }

    public async Task<IReadOnlyList<MilkReceiptDetails>> SearchReceiptsAsync(Guid? centreId, DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        ValidateDateRange(from, to); page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkReceipts.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct); query = query.Where(x => x.CentreId == centreId); }
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(x.CentreId));
        var zone = await GetTenantTimeZoneAsync(tenant, ct);
        var start = from.HasValue ? ToUtc(from.Value, zone) : (DateTimeOffset?)null;
        var end = to.HasValue ? ToUtc(to.Value.AddDays(1), zone) : (DateTimeOffset?)null;
        if (start.HasValue) query = query.Where(x => x.ReceivedAtUtc >= start.Value);
        if (end.HasValue) query = query.Where(x => x.ReceivedAtUtc < end.Value);
        var ids = await query.OrderByDescending(x => x.ReceivedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(x => x.Id).ToListAsync(ct);
        var results = new List<MilkReceiptDetails>(ids.Count);
        foreach (var id in ids) { var row = await GetReceiptAsync(id, ct); if (row is not null) results.Add(row); }
        return results;
    }

    public async Task<MilkReceiptDetails?> GetReceiptAsync(Guid receiptId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        var row = await Db.MilkReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == receiptId, ct);
        if (row is null) return null;
        await EnsureCentreAccessAsync(tenant, row.CentreId, TenantMilkCollectionPermission.ChillingView, ct);
        var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == row.CentreId, ct);
        var tank = await Db.MilkStorageTanks.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == row.TankId, ct);
        var sources = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant && x.ReceiptId == row.Id)
            .OrderBy(x => x.Id).Select(x => new MilkReceiptSourceDetails(x.Id, x.MilkCollectionId, x.SourceType,
                x.SourceReferenceId, x.MilkType, x.ReceivedQuantityLitres, x.AcceptedQuantityLitres, x.HeldQuantityLitres,
                x.RejectedQuantityLitres, x.BatchId, x.QualityDecisionId, x.DiscrepancyReason)).ToListAsync(ct);
        return new MilkReceiptDetails(row.Id, row.ReceiptNumber, row.CentreId, centre.CentreCode, row.TankId, tank.TankCode,
            row.Status, row.QualityStatus, row.ReceivedQuantityLitres, row.ReceivedAtUtc, row.ReceivedBy, row.Remarks,
            Version(row.RowVersion), sources);
    }

    /// <summary>Moves milk from quarantine into usable stock only after the latest Module 10 decision accepts it.</summary>
    public async Task<int> ApplyQualityReleasesAsync(Guid? receiptId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingReceiptsManage, ct);
        var query = Db.MilkReceipts.Where(x => x.TenantId == tenant && x.Status == MilkReceiptStatus.Posted);
        if (receiptId.HasValue) query = query.Where(x => x.Id == receiptId.Value);
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(x.CentreId));
        var receipts = await query.OrderBy(x => x.ReceivedAtUtc).ToListAsync(ct);
        var changed = 0;
        foreach (var receipt in receipts)
        {
            await EnsureCentreAccessAsync(tenant, receipt.CentreId, TenantMilkCollectionPermission.ChillingReceiptsManage, ct);
            var lines = await Db.MilkReceiptSources.Where(x => x.TenantId == tenant && x.ReceiptId == receipt.Id && x.MilkCollectionId.HasValue).ToListAsync(ct);
            foreach (var line in lines)
            {
                if (line.HeldQuantityLitres <= 0) continue;
                var decision = await Db.MilkQualityDecisions.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkCollectionId == line.MilkCollectionId)
                    .OrderByDescending(x => x.SequenceNumber).FirstOrDefaultAsync(ct);
                if (decision is null || decision.AcceptedQuantityLitres <= 0) continue;
                var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == line.BatchId, ct);
                var tankId = receipt.TankId;
                var quarantine = await GetBatchBalanceAsync(tenant, tankId, batch.Id, true, ct);
                var sourceBatchIds = Db.MilkBatchSources.AsNoTracking().Where(x => x.TenantId == tenant
                    && x.MilkCollectionId == line.MilkCollectionId).Select(x => x.BatchId);
                var alreadyAcceptedAtReceipt = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant
                    && x.MilkCollectionId == line.MilkCollectionId).SumAsync(x => (decimal?)x.AcceptedQuantityLitres, ct) ?? 0m;
                var previouslyReleased = await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant
                    && x.LocationType == MilkStockLocationType.Tank && sourceBatchIds.Contains(x.BatchId)
                    && x.SourceType == "QualityRelease" && !x.IsQuarantined && x.QuantityInLitres > 0)
                    .SumAsync(x => (decimal?)x.QuantityInLitres, ct) ?? 0m;
                var release = Math.Min(quarantine, Math.Max(0, decision.AcceptedQuantityLitres - alreadyAcceptedAtReceipt - previouslyReleased));
                if (release <= 0) continue;
                await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var tank = await ActiveTankAsync(tenant, tankId, ct);
                if (tank.IsUnderMaintenance) throw new OperationalOperationException("A tank under maintenance cannot release held stock.");
                AddMovement(tenant, MilkStockMovementType.Adjustment, MilkStockLocationType.Tank, receipt.CentreId, tankId,
                    null, batch.Id, true, 0, release, "QualityRelease", receipt.Id, Guid.NewGuid(), actor, "Module 10 accepted quarantine release");
                AddMovement(tenant, MilkStockMovementType.Adjustment, MilkStockLocationType.Tank, receipt.CentreId, tankId,
                    null, batch.Id, false, release, 0, "QualityRelease", receipt.Id, Guid.NewGuid(), actor, "Module 10 accepted quarantine release");
                var remainingQuarantine = quarantine - release;
                if (remainingQuarantine <= 0) batch.QualityStatus = MilkBatchQualityStatus.Accepted;
                BumpTank(tank, actor);
                AddAudit(tenant, "MilkReceipt", receipt.Id, "QualityQuarantineReleased", actor,
                    $"Batch {batch.BatchNumber}; released {release} L after Module 10 decision {decision.SequenceNumber}.");
                try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
                catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Tank stock changed during quality release. Refresh and retry.", isConflict: true); }
                changed++;
            }
        }
        return changed;
    }

    public async Task<IReadOnlyList<MilkTankStockDetails>> GetStockAsync(Guid? centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        var query = Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct); query = query.Where(x => x.ChillingCentreId == centreId); }
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(x.ChillingCentreId));
        var tanks = await query.OrderBy(x => x.ChillingCentreId).ThenBy(x => x.TankCode).ToListAsync(ct);
        var result = new List<MilkTankStockDetails>(tanks.Count);
        foreach (var tank in tanks)
        {
            var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == tank.ChillingCentreId, ct);
            var balance = await GetTankBalanceAsync(tenant, tank.Id, ct);
            var utilization = tank.CapacityLitres == 0 ? 0 : decimal.Round(balance.Total / tank.CapacityLitres * 100m, 2);
            result.Add(new MilkTankStockDetails(centre.Id, centre.CentreCode, tank.Id, tank.TankCode, tank.TankName,
                tank.CapacityLitres, balance.Usable, balance.Quarantined, balance.Total,
                Math.Max(0, tank.CapacityLitres - balance.Total), utilization, tank.IsActive, tank.IsUnderMaintenance, tank.CompatibilityPolicy));
        }
        return result;
    }

    public async Task<IReadOnlyList<MilkBatchDetails>> SearchBatchesAsync(Guid? centreId, string? search, int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkBatches.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue)
        {
            await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct);
            query = query.Where(x => x.CentreId == centreId.Value || Db.MilkStockMovements.Any(m => m.TenantId == tenant
                && m.BatchId == x.Id && m.CentreId == centreId.Value));
        }
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(x.CentreId));
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim(); query = query.Where(x => x.BatchNumber.Contains(term)); }
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<MilkBatchDetails>(rows.Count);
        foreach (var batch in rows)
        {
            var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == batch.CentreId, ct);
            var sources = await Db.MilkBatchSources.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId == batch.Id)
                .Select(x => new MilkBatchSourceDetails(x.SourceType, x.SourceReferenceId, x.MilkCollectionId, x.OriginalQuantityLitres)).ToListAsync(ct);
            var balanceQuery = Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId == batch.Id && x.LocationType == MilkStockLocationType.Tank);
            if (centreId.HasValue) balanceQuery = balanceQuery.Where(x => x.CentreId == centreId.Value);
            var balance = await balanceQuery
                .GroupBy(x => x.IsQuarantined).Select(g => new { Quarantined = g.Key, Qty = g.Sum(m => m.QuantityInLitres - m.QuantityOutLitres) }).ToListAsync(ct);
            result.Add(new MilkBatchDetails(batch.Id, batch.BatchNumber, centre.Id, centre.CentreCode, batch.MilkType, batch.IsMixed, batch.QualityStatus,
                batch.OriginalQuantityLitres, balance.Where(x => !x.Quarantined).Sum(x => x.Qty), balance.Where(x => x.Quarantined).Sum(x => x.Qty), batch.CreatedAtUtc, sources));
        }
        return result;
    }

    public async Task<IReadOnlyList<StockReconciliationResult>> ReconcileAsync(Guid? centreId, Guid? tankId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        var tanksQuery = Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct); tanksQuery = tanksQuery.Where(x => x.ChillingCentreId == centreId.Value); }
        if (tankId.HasValue) tanksQuery = tanksQuery.Where(x => x.Id == tankId.Value);
        else if (!TenantContext.IsOwner) tanksQuery = tanksQuery.Where(x => AccessibleCentreIds(tenant).Contains(x.ChillingCentreId));
        var tanks = await tanksQuery.ToListAsync(ct); var result = new List<StockReconciliationResult>();
        foreach (var tank in tanks)
        {
            var balance = await GetTankBalanceAsync(tenant, tank.Id, ct);
            var transit = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.InTransit
                    && x.CentreId == tank.ChillingCentreId)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            result.Add(new StockReconciliationResult(tank.ChillingCentreId, tank.Id, balance.Total, balance.Usable,
                balance.Quarantined, transit, tank.CapacityLitres, tank.CapacityLitres - balance.Total, DateTimeOffset.UtcNow));
        }
        return result;
    }

    public async Task<TankTemperatureReadingDetails> RecordTemperatureAsync(Guid tankId, RecordTankTemperatureRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var tank = await TankWithPermissionAsync(tenant, tankId, TenantMilkCollectionPermission.ChillingTemperatureRecord, ct);
        if (request.TemperatureCelsius is < -100 or > 100) throw new OperationalOperationException("Enter a temperature between -100°C and 100°C.");
        if (request.MeasuredAtUtc > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Measurement time cannot be in the future.");
        if (request.IdempotencyKey.HasValue && request.IdempotencyKey.Value != Guid.Empty)
        {
            var existing = await Db.TankTemperatureReadings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.IdempotencyKey == request.IdempotencyKey, ct);
            if (existing is not null) return ToTemperatureDetails(existing, await GetTemperatureAlertLevelAsync(tenant, existing, ct));
        }
        var reading = new TankTemperatureReading
        {
            TenantId = tenant, TankId = tankId, TemperatureCelsius = request.TemperatureCelsius,
            MeasuredAtUtc = request.MeasuredAtUtc.ToUniversalTime(), EnteredAtUtc = DateTimeOffset.UtcNow,
            EnteredBy = actor, Source = TankTemperatureReadingSource.Manual, DeviceId = CleanOptional(request.DeviceId),
            IdempotencyKey = request.IdempotencyKey is { } id && id != Guid.Empty ? id : null,
            Remarks = CleanOptional(request.Remarks)
        };
        Db.TankTemperatureReadings.Add(reading);
        AddAudit(tenant, "TankTemperatureReading", reading.Id, "TemperatureRecorded", actor,
            $"Tank={tank.TankCode}; measured={reading.MeasuredAtUtc:O}; temperature={reading.TemperatureCelsius}°C; source=Manual.");
        await Db.SaveChangesAsync(ct);
        return ToTemperatureDetails(reading, await GetTemperatureAlertLevelAsync(tenant, reading, ct));
    }

    public async Task<IReadOnlyList<TankTemperatureReadingDetails>> GetTemperatureHistoryAsync(Guid tankId, DateTimeOffset? from,
        DateTimeOffset? to, int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var tank = await TankWithPermissionAsync(tenant, tankId, TenantMilkCollectionPermission.ChillingView, ct);
        if (from.HasValue && to.HasValue && from > to) throw new OperationalOperationException("The start time must be before the end time.");
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.TankTemperatureReadings.AsNoTracking().Where(x => x.TenantId == tenant && x.TankId == tankId);
        if (from.HasValue) query = query.Where(x => x.MeasuredAtUtc >= from.Value);
        if (to.HasValue) query = query.Where(x => x.MeasuredAtUtc <= to.Value);
        var rows = await query.OrderByDescending(x => x.MeasuredAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<TankTemperatureReadingDetails>(rows.Count);
        foreach (var row in rows) result.Add(ToTemperatureDetails(row, await GetTemperatureAlertLevelAsync(tenant, row, ct)));
        return result;
    }

    public async Task<TankTemperatureReadingDetails> CorrectTemperatureAsync(Guid readingId, CorrectTankTemperatureRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var original = await Db.TankTemperatureReadings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == readingId, ct)
            ?? throw new OperationalOperationException("Temperature reading was not found.");
        await RequireOwnerOrPermissionAsync(TenantMilkCollectionPermission.ChillingTemperatureCorrect, ct);
        await EnsureCentreAccessForTankAsync(tenant, original.TankId, TenantMilkCollectionPermission.ChillingTemperatureCorrect, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A non-empty idempotency key is required.");
        var existing = await Db.TankTemperatureReadings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) return ToTemperatureDetails(existing, await GetTemperatureAlertLevelAsync(tenant, existing, ct));
        if (request.CorrectedTemperatureCelsius is < -100 or > 100) throw new OperationalOperationException("Temperature must be between -100°C and 100°C.");
        var reason = RequiredText(request.Reason, 500, "Correction reason");
        var corrected = new TankTemperatureReading
        {
            TenantId = tenant, TankId = original.TankId, TemperatureCelsius = request.CorrectedTemperatureCelsius,
            MeasuredAtUtc = original.MeasuredAtUtc, EnteredAtUtc = DateTimeOffset.UtcNow, EnteredBy = actor,
            Source = original.Source, DeviceId = original.DeviceId, IdempotencyKey = request.IdempotencyKey,
            CorrectsReadingId = original.Id, CorrectionReason = reason, Remarks = $"Correction of {original.Id}: {reason}"
        };
        Db.TankTemperatureReadings.Add(corrected);
        AddAudit(tenant, "TankTemperatureReading", corrected.Id, "TemperatureReadingCorrected", actor,
            $"Original={original.Id}; old={original.TemperatureCelsius}; new={corrected.TemperatureCelsius}; reason={reason}.");
        await Db.SaveChangesAsync(ct);
        return ToTemperatureDetails(corrected, await GetTemperatureAlertLevelAsync(tenant, corrected, ct));
    }

    private async Task<ChillingCentre> ActiveCentreAsync(Guid tenant, Guid centreId, CancellationToken ct) =>
        await Db.ChillingCentres.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == centreId && x.IsActive, ct)
        ?? throw new OperationalOperationException("The chilling centre is inactive or unavailable.");

    private async Task<MilkStorageTank> ActiveTankAsync(Guid tenant, Guid tankId, CancellationToken ct) =>
        await Db.MilkStorageTanks.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == tankId && x.IsActive, ct)
        ?? throw new OperationalOperationException("The storage tank is inactive or unavailable.");

    private async Task<MilkStorageTank> TankWithPermissionAsync(Guid tenant, Guid tankId, TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var tank = await Db.MilkStorageTanks.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == tankId, ct)
            ?? throw new OperationalOperationException("The storage tank was not found in this dairy.");
        await EnsureCentreAccessAsync(tenant, tank.ChillingCentreId, permission, ct);
        return tank;
    }

    private async Task EnsureCentreAccessForTankAsync(Guid tenant, Guid tankId, TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var centreId = await Db.MilkStorageTanks.Where(x => x.TenantId == tenant && x.Id == tankId)
            .Select(x => (Guid?)x.ChillingCentreId).SingleOrDefaultAsync(ct)
            ?? throw new OperationalOperationException("The storage tank was not found in this dairy.");
        await EnsureCentreAccessAsync(tenant, centreId, permission, ct);
    }

    private async Task EnsureCentreAccessAsync(Guid tenant, Guid centreId, TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        await RequirePermissionAsync(permission, ct);
        var exists = await Db.ChillingCentres.AsNoTracking().AnyAsync(x => x.TenantId == tenant && x.Id == centreId, ct);
        if (!exists) throw new OperationalOperationException("The chilling centre was not found in this dairy.");
        if (TenantContext.IsOwner) return;
        var userId = RequireUserId();
        if (!await Db.ChillingCentreUserAssignments.AnyAsync(x => x.TenantId == tenant && x.ChillingCentreId == centreId
                && x.UserId == userId && x.IsActive, ct))
            throw new UnauthorizedAccessException("This account is not assigned to the requested chilling centre.");
    }

    private async Task RequirePermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        RequireTenantId();
        if (TenantContext.IsOwner) return;
        if (!(TenantContext.IsManager || TenantContext.IsChillingCentreOperator)
            || !await permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException($"The {permission} permission is required.");
    }

    private async Task RequireOwnerOrPermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        RequireTenantId();
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException($"Only the dairy Owner or an authorized Manager with {permission} can perform this action.");
    }

    private IQueryable<Guid> AccessibleCentreIds(Guid tenant)
    {
        var userId = TenantContext.UserId ?? "";
        return Db.ChillingCentreUserAssignments.AsNoTracking().Where(x => x.TenantId == tenant && x.UserId == userId && x.IsActive)
            .Select(x => x.ChillingCentreId);
    }

    private async Task<(decimal Accepted, decimal Held, decimal Rejected, Guid? DecisionId)> GetQualityAllocationAsync(
        Guid tenant, MilkCollection collection, decimal priorReceived, CancellationToken ct)
    {
        var requiresTesting = await Db.TenantQualityConfigurations.AsNoTracking().Where(x => x.TenantId == tenant
                && x.EffectiveFrom <= collection.CollectionDate).OrderByDescending(x => x.EffectiveFrom)
            .Select(x => (bool?)x.QualityTestingRequired).FirstOrDefaultAsync(ct) ?? false;
        var decision = await Db.MilkQualityDecisions.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id)
            .OrderByDescending(x => x.SequenceNumber).FirstOrDefaultAsync(ct);
        var prior = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id)
            .GroupBy(_ => 1).Select(g => new
            {
                Accepted = g.Sum(x => x.AcceptedQuantityLitres), Held = g.Sum(x => x.HeldQuantityLitres), Rejected = g.Sum(x => x.RejectedQuantityLitres)
            }).SingleOrDefaultAsync(ct);
        var priorAccepted = prior?.Accepted ?? 0m; var priorHeld = prior?.Held ?? 0m; var priorRejected = prior?.Rejected ?? 0m;
        if (decision is null)
        {
            var remainder = Math.Max(0m, collection.QuantityLitres - priorReceived);
            return requiresTesting ? (0m, remainder, 0m, null) : (remainder, 0m, 0m, null);
        }
        return (Math.Max(0, decision.AcceptedQuantityLitres - priorAccepted),
            Math.Max(0, decision.HeldQuantityLitres - priorHeld),
            Math.Max(0, decision.RejectedQuantityLitres - priorRejected), decision.Id);
    }

    private async Task<TankBalance> GetTankBalanceAsync(Guid tenant, Guid tankId, CancellationToken ct)
    {
        var rows = await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank
                && x.TankId == tankId)
            .GroupBy(x => x.IsQuarantined).Select(g => new { Quarantine = g.Key, Qty = g.Sum(x => x.QuantityInLitres - x.QuantityOutLitres) })
            .ToListAsync(ct);
        var usable = rows.Where(x => !x.Quarantine).Sum(x => x.Qty); var held = rows.Where(x => x.Quarantine).Sum(x => x.Qty);
        if (usable < 0 || held < 0) throw new OperationalOperationException("The tank ledger has a negative balance and requires administrator reconciliation.", isConflict: true);
        return new TankBalance(usable, held);
    }

    private async Task<decimal> GetBatchBalanceAsync(Guid tenant, Guid tankId, Guid batchId, bool quarantined, CancellationToken ct) =>
        await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank
                && x.TankId == tankId && x.BatchId == batchId && x.IsQuarantined == quarantined)
            .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);

    private async Task<decimal> GetInTransitBalanceAsync(Guid tenant, Guid transferId, CancellationToken ct) =>
        await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.InTransit
                && x.TransferId == transferId)
            .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);

    private async Task<List<BatchAllocation>> GetAvailableBatchesAsync(Guid tenant, Guid tankId, decimal requested, CancellationToken ct)
    {
        var rows = await GetAvailableBatchBalancesAsync(tenant, tankId, requested, null, false, ct);
        return rows.Select(x => new BatchAllocation(x.BatchId, x.Quantity)).ToList();
    }

    private async Task<List<BatchBalanceAllocation>> GetAvailableBatchBalancesAsync(Guid tenant, Guid tankId, decimal requested,
        Guid? selectedBatch, bool includeQuarantine, CancellationToken ct)
    {
        var movements = Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant
            && x.LocationType == MilkStockLocationType.Tank && x.TankId == tankId);
        if (selectedBatch.HasValue) movements = movements.Where(x => x.BatchId == selectedBatch.Value);
        if (!includeQuarantine) movements = movements.Where(x => !x.IsQuarantined);
        var balances = await movements.GroupBy(x => new { x.BatchId, x.IsQuarantined })
            .Select(g => new { g.Key.BatchId, g.Key.IsQuarantined, Quantity = g.Sum(x => x.QuantityInLitres - x.QuantityOutLitres) })
            .Where(x => x.Quantity > 0).ToListAsync(ct);
        var batchIds = balances.Select(x => x.BatchId).Distinct().ToArray();
        var batchInfo = await Db.MilkBatches.AsNoTracking().Where(x => x.TenantId == tenant && batchIds.Contains(x.Id))
            .Select(x => new { x.Id, x.CreatedAtUtc, x.QualityStatus }).ToDictionaryAsync(x => x.Id, ct);
        var now = DateTimeOffset.UtcNow;
        var reserved = await Db.DistributionStockReservations.AsNoTracking().Where(x => x.TenantId == tenant
                && x.TankId == tankId && x.Status == StockReservationStatus.Active && x.ExpiresAtUtc > now)
            .GroupBy(x => x.BatchId).Select(g => new { BatchId = g.Key, Quantity = g.Sum(x => x.QuantityLitres) })
            .ToDictionaryAsync(x => x.BatchId, x => x.Quantity, ct);
        var available = balances.Where(x => batchInfo.ContainsKey(x.BatchId)
                && batchInfo[x.BatchId].QualityStatus is MilkBatchQualityStatus.Accepted or MilkBatchQualityStatus.UntestedAccepted)
            .Select(x => new { x.BatchId, x.IsQuarantined, Quantity = x.Quantity - (!x.IsQuarantined ? reserved.GetValueOrDefault(x.BatchId) : 0m) })
            .Where(x => x.Quantity > 0).OrderBy(x => batchInfo[x.BatchId].CreatedAtUtc).ThenBy(x => x.BatchId)
            .ThenBy(x => x.IsQuarantined).ToList();
        var result = new List<BatchBalanceAllocation>(); var remaining = requested;
        foreach (var balance in available)
        {
            var take = Math.Min(balance.Quantity, remaining);
            if (take > 0) { result.Add(new BatchBalanceAllocation(balance.BatchId, balance.IsQuarantined, take)); remaining -= take; }
            if (remaining <= 0) break;
        }
        return result;
    }

    private void AddMovement(Guid tenant, MilkStockMovementType type, MilkStockLocationType location, Guid centreId,
        Guid? tankId, Guid? transferId, Guid batchId, bool quarantined, decimal quantityIn, decimal quantityOut,
        string sourceType, Guid sourceId, Guid sourceLineId, string actor, string? auditReference)
    {
        if (quantityIn < 0 || quantityOut < 0 || (quantityIn == 0) == (quantityOut == 0))
            throw new InvalidOperationException("A stock ledger movement must have exactly one positive direction.");
        Db.MilkStockMovements.Add(new MilkStockMovement
        {
            TenantId = tenant, MovementType = type, LocationType = location, CentreId = centreId, TankId = tankId,
            TransferId = transferId, BatchId = batchId, IsQuarantined = quarantined,
            QuantityInLitres = quantityIn, QuantityOutLitres = quantityOut, SourceType = sourceType,
            SourceReferenceId = sourceId, SourceLineId = sourceLineId, IdempotencyKey = Guid.NewGuid(),
            PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor, AuditReference = auditReference
        });
    }

    private static void EnsureMilkCompatibility(MilkStorageTank tank, MilkType milkType)
    {
        if (tank.CompatibilityPolicy == MilkTankCompatibilityPolicy.CowOnly && milkType != MilkType.Cow
            || tank.CompatibilityPolicy == MilkTankCompatibilityPolicy.BuffaloOnly && milkType != MilkType.Buffalo)
            throw new OperationalOperationException($"Tank {tank.TankCode} does not allow {milkType} milk.");
    }

    private static void EnsureBatchCompatibility(MilkStorageTank tank, MilkBatch batch)
    {
        if (batch.IsMixed && tank.CompatibilityPolicy != MilkTankCompatibilityPolicy.MixedAllowed)
            throw new OperationalOperationException($"Mixed batch {batch.BatchNumber} requires a MixedAllowed tank.");
        EnsureMilkCompatibility(tank, batch.MilkType);
    }

    private void BumpTank(MilkStorageTank tank, string actor)
    {
        tank.StockRevision++; tank.UpdatedAtUtc = DateTimeOffset.UtcNow; tank.UpdatedBy = actor;
        if (!Db.Database.IsSqlServer()) tank.RowVersion = RandomNumberGenerator.GetBytes(8);
    }

    private void Touch(TenantChillingSettings row) { if (!Db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(MilkReceipt row) { if (!Db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(MilkTransfer row) { if (!Db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(MilkDispatch row) { if (!Db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(TankMaintenanceRecord row) { if (!Db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(MilkStockAdjustment row) { if (!Db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8); }

    private async Task<(string ZoneId, TimeZoneInfo Zone)> GetTenantTimeZoneAsync(Guid tenant, CancellationToken ct)
    {
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(ct) ?? "Asia/Kolkata";
        try { return (zoneId, TimeZoneInfo.FindSystemTimeZoneById(zoneId)); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("Configure a valid dairy time zone before using date-based chilling reports."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The configured dairy time zone is invalid."); }
    }

    private static DateTimeOffset ToUtc(DateOnly date, (string ZoneId, TimeZoneInfo Zone) zone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone.Zone), TimeSpan.Zero);
    }

    private async Task<string> GetTemperatureAlertLevelAsync(Guid tenant, TankTemperatureReading reading, CancellationToken ct)
    {
        var settings = await Db.TenantChillingSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        return AlertLevel(reading.TemperatureCelsius, settings);
    }

    private static string AlertLevel(decimal value, TenantChillingSettings? settings)
    {
        if (settings is null) return "Normal";
        if (settings.CriticalMinimumCelsius.HasValue && value < settings.CriticalMinimumCelsius
            || settings.CriticalMaximumCelsius.HasValue && value > settings.CriticalMaximumCelsius) return "Critical";
        if (settings.WarningMinimumCelsius.HasValue && value < settings.WarningMinimumCelsius
            || settings.WarningMaximumCelsius.HasValue && value > settings.WarningMaximumCelsius) return "Warning";
        return "Normal";
    }

    private static TankTemperatureReadingDetails ToTemperatureDetails(TankTemperatureReading x, string alert) =>
        new(x.Id, x.TankId, x.TemperatureCelsius, x.MeasuredAtUtc, x.EnteredAtUtc, x.EnteredBy,
            x.Source, x.DeviceId, x.Remarks, alert, x.CorrectsReadingId, x.CorrectionReason);

    private static ChillingSettingsDetails ToSettings(TenantChillingSettings x) => new(x.WarningMinimumCelsius,
        x.WarningMaximumCelsius, x.CriticalMinimumCelsius, x.CriticalMaximumCelsius, x.StaleReadingAfterMinutes,
        x.MissingReadingAfterMinutes, x.UpdatedAtUtc, x.UpdatedBy);

    private async Task<MilkDispatchDetails> BuildDispatchDetailsAsync(MilkDispatch dispatch, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == dispatch.CentreId, ct);
        var tank = await Db.MilkStorageTanks.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == dispatch.TankId, ct);
        var lines = await (from line in Db.MilkDispatchLines.AsNoTracking()
            join batch in Db.MilkBatches.AsNoTracking() on new { line.BatchId, line.TenantId } equals new { BatchId = batch.Id, batch.TenantId }
            where line.TenantId == tenant && line.DispatchId == dispatch.Id
            select new MilkDispatchLineDetails(batch.Id, batch.BatchNumber, batch.MilkType, line.QuantityLitres)).ToListAsync(ct);
        return new MilkDispatchDetails(dispatch.Id, dispatch.DispatchNumber, dispatch.CentreId, centre.CentreCode,
            dispatch.TankId, tank.TankCode, dispatch.DestinationType, dispatch.DestinationReference, dispatch.VehicleNumber,
            dispatch.DriverName, dispatch.QuantityLitres, dispatch.Status, dispatch.DispatchedAtUtc, dispatch.DispatchedBy,
            dispatch.Remarks, Version(dispatch.RowVersion), lines);
    }

    private async Task<MilkStockAdjustmentDetails> BuildAdjustmentDetailsAsync(MilkStockAdjustment row, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == row.CentreId, ct);
        var tankCode = row.TankId.HasValue ? await Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == row.TankId)
            .Select(x => x.TankCode).SingleOrDefaultAsync(ct) : null;
        return new MilkStockAdjustmentDetails(row.Id, row.Type, row.LossType, row.CentreId, centre.CentreCode,
            row.TankId, tankCode, row.ExpectedQuantityLitres, row.CountedQuantityLitres, row.QuantityLitres,
            row.Reason, row.Status, row.RequestedBy, row.RequestedAtUtc, row.ApprovedBy, row.ApprovedAtUtc,
            row.ReviewReason, Version(row.RowVersion));
    }

    private async Task<TankMaintenanceDetails> BuildMaintenanceDetailsAsync(TankMaintenanceRecord row,
        TankCleaningType type, string? remarks, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var tankCode = await Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == row.TankId)
            .Select(x => x.TankCode).SingleAsync(ct);
        return new TankMaintenanceDetails(row.Id, row.TankId, tankCode, row.Status, row.RequiredReason, row.StartedAtUtc,
            row.StartedBy, row.CompletedAtUtc, row.CompletedBy, type, row.NextScheduledCleaningDate, remarks, Version(row.RowVersion));
    }

    private static string Version(byte[] bytes) => Convert.ToBase64String(bytes ?? []);
    private static void CheckVersion(string expected, byte[] actual)
    {
        byte[] decoded;
        try { decoded = Convert.FromBase64String(expected); }
        catch (FormatException) { throw new OperationalOperationException("The saved record version is invalid. Reload the page and retry.", isConflict: true); }
        if (decoded.Length != actual.Length || !CryptographicOperations.FixedTimeEquals(decoded, actual))
            throw new OperationalOperationException("This record changed after it was opened. Reload it and retry.", isConflict: true);
    }

    private static bool ValidLimits(decimal? minimum, decimal? maximum) => !minimum.HasValue || !maximum.HasValue || minimum <= maximum;
    private static string RequiredText(string? value, int maximum, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new OperationalOperationException($"{label} is required.");
        var clean = value.Trim(); if (clean.Length > maximum) throw new OperationalOperationException($"{label} is too long.");
        return clean;
    }
    private static string NormalizeBusinessCode(string? value, string label, int maxLength)
    {
        var result = RequiredText(value, maxLength, label).ToUpperInvariant();
        if (result.Any(char.IsControl)) throw new OperationalOperationException($"{label} contains unsupported characters.");
        return result;
    }
    private static string CreateBatchNumber(Guid operationId, int ordinal) => $"B-{DateTimeOffset.UtcNow:yyyyMMdd}-{operationId:N}"[..25].ToUpperInvariant() + $"-{ordinal + 1}";
    private static Guid DeterministicGuid(Guid source, string purpose)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(source.ToString("N") + ":" + purpose));
        return new Guid(bytes.AsSpan(0, 16));
    }
    private static void ValidateDateRange(DateOnly? from, DateOnly? to)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value) throw new OperationalOperationException("The start date must be on or before the end date.");
    }

    private sealed record TankBalance(decimal Usable, decimal Quarantined)
    {
        public decimal Total => Usable + Quarantined;
    }
    private sealed record BatchAllocation(Guid BatchId, decimal Quantity);
    private sealed record BatchBalanceAllocation(Guid BatchId, bool IsQuarantined, decimal Quantity);
}
