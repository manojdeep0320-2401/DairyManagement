using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class FarmerSettlementService(ApplicationDbContext db, ITenantContext tenantContext, IMilkRateCalculator rateCalculator,
    ISettlementDeductionCoordinator deductions, ITenantMilkCollectionPermissionService permissions,
    ISecurityComplianceService? securityCompliance = null)
    : TenantOperationsServiceBase(db, tenantContext, securityCompliance), IFarmerSettlementService
{
    public async Task<DateOnly> GetTenantLocalBusinessDateAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new OperationalOperationException("Set this dairy's time zone in collection rules before preparing settlements.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
    }

    public async Task<FarmerSettlementFinancialDashboardSummary> GetFinancialDashboardSummaryAsync(
        DateOnly paymentFrom, DateOnly paymentTo, CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        if (paymentFrom > paymentTo)
            throw new OperationalOperationException("Payment report start date must be on or before its end date.");
        // Keep the outstanding floor per settlement. Correlated aggregates avoid multiplying
        // settlements when a cycle has multiple payments and addenda, and translate on both
        // SQL Server and the SQLite provider used by the feature tests.
        var settlementBalances = await Db.FarmerSettlements.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == FarmerSettlementStatus.Finalized)
            .Select(settlement => new
            {
                settlement.TotalMilkAmount,
                ApprovedAddenda = Db.FarmerSettlementAddenda.AsNoTracking()
                    .Where(addendum => addendum.TenantId == tenantId && addendum.SettlementId == settlement.Id
                        && addendum.Status == FarmerSettlementAddendumStatus.Approved)
                    .Sum(addendum => (decimal?)addendum.Amount) ?? 0m,
                settlement.AdvanceRecoveryAmount,
                settlement.FarmerCreditRecoveryAmount,
                NetPaid = Db.FarmerPayments.AsNoTracking()
                    .Where(payment => payment.TenantId == tenantId && payment.SettlementId == settlement.Id)
                    .Sum(payment => (decimal?)(payment.Amount - payment.ReversedAmount)) ?? 0m
            })
            .ToListAsync(cancellationToken);
        var finalizedSettlementOutstanding = settlementBalances.Sum(balance => Math.Max(0m,
            balance.TotalMilkAmount + balance.ApprovedAddenda - balance.AdvanceRecoveryAmount - balance.FarmerCreditRecoveryAmount - balance.NetPaid));
        var draftCount = await Db.FarmerSettlements.AsNoTracking().CountAsync(x => x.TenantId == tenantId
            && x.Status == FarmerSettlementStatus.Draft, cancellationToken);
        var paymentMethodTotals = await Db.FarmerPayments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PaymentDate >= paymentFrom && x.PaymentDate <= paymentTo)
            .GroupBy(x => x.PaymentMethod)
            .Select(group => new { PaymentMethod = group.Key, PaymentCount = group.Count(),
                NetRecordedAmount = group.Sum(x => x.Amount - x.ReversedAmount) })
            .ToListAsync(cancellationToken);
        var paymentMethods = paymentMethodTotals.OrderBy(x => x.PaymentMethod)
            .Select(x => new DashboardPaymentMethodSummary(x.PaymentMethod, x.PaymentCount, x.NetRecordedAmount))
            .ToArray();

        return new FarmerSettlementFinancialDashboardSummary(finalizedSettlementOutstanding,
            settlementBalances.Count, draftCount, paymentMethods.Sum(x => x.PaymentCount),
            paymentMethods.Sum(x => x.NetRecordedAmount), paymentMethods, DateTimeOffset.UtcNow);
    }

    public async Task<bool> CanRecordPaymentsAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return true;
        if (!TenantContext.IsManager) return false;
        var actor = RequireUserId();
        return await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.UserId == actor
            && x.Permission == TenantMilkCollectionPermission.RecordFarmerPayments && x.RevokedAtUtc == null, cancellationToken);
    }

    public async Task<bool> CanClearCollectionReviewAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return true;
        if (!TenantContext.IsManager) return false;
        var actor = RequireUserId();
        return await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.UserId == actor
            && x.Permission == TenantMilkCollectionPermission.CorrectCollections && x.RevokedAtUtc == null, cancellationToken);
    }
    public async Task<IReadOnlyList<FarmerSettlementListItem>> GetForFarmerAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        if (!await Db.Farmers.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.Id == farmerId, cancellationToken))
            return [];
        var settlements = await Db.FarmerSettlements.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId)
            .OrderByDescending(x => x.CycleStartDate).ToListAsync(cancellationToken);
        var ids = settlements.Select(x => x.Id).ToArray();
        var payments = await Db.FarmerPayments.AsNoTracking().Where(x => x.TenantId == tenantId && ids.Contains(x.SettlementId))
            .GroupBy(x => x.SettlementId).Select(x => new { SettlementId = x.Key, Net = x.Sum(p => p.Amount - p.ReversedAmount) })
            .ToDictionaryAsync(x => x.SettlementId, x => x.Net, cancellationToken);
        var addenda = await Db.FarmerSettlementAddenda.AsNoTracking().Where(x => x.TenantId == tenantId
                && ids.Contains(x.SettlementId) && x.Status == FarmerSettlementAddendumStatus.Approved)
            .GroupBy(x => x.SettlementId).Select(x => new { SettlementId = x.Key, Total = x.Sum(a => a.Amount) })
            .ToDictionaryAsync(x => x.SettlementId, x => x.Total, cancellationToken);
        return settlements.Select(x =>
        {
            var paid = payments.GetValueOrDefault(x.Id);
            var payable = x.TotalMilkAmount + addenda.GetValueOrDefault(x.Id) - x.AdvanceRecoveryAmount - x.FarmerCreditRecoveryAmount;
            return new FarmerSettlementListItem(x.Id, x.CycleStartDate, x.CycleEndDate, x.Status,
                x.TotalMilkAmount, payable, paid, x.Status == FarmerSettlementStatus.Reversed ? 0m : Math.Max(0, payable - paid));
        }).ToArray();
    }

    public async Task<FarmerSettlementDetails?> GetAsync(Guid settlementId, CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        var settlement = await Db.FarmerSettlements.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == settlementId, cancellationToken);
        return settlement is null ? null : await MakeDetailsAsync(settlement, cancellationToken);
    }

    public async Task<FarmerSettlementDetails> CreateOrRefreshDraftAsync(Guid farmerId, DateOnly cycleAnchorDate,
        CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and Managers can prepare settlement drafts.");
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (cycleAnchorDate == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid date in the settlement cycle.");
        var cycle = FarmerSettlementCycleCalculator.Calculate(cycleAnchorDate);
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var farmerExists = await Db.Farmers.AnyAsync(x => x.TenantId == tenantId && x.Id == farmerId, cancellationToken);
        if (!farmerExists) throw new OperationalOperationException("Choose a farmer from this dairy.");
        var existing = await Db.FarmerSettlements.Include(x => x.Lines).SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.FarmerId == farmerId && x.CycleStartDate == cycle.StartDate && x.CycleEndDate == cycle.EndDate && x.IsCurrent, cancellationToken);
        if (existing?.Status == FarmerSettlementStatus.Finalized)
            throw new OperationalOperationException("This farmer's settlement cycle has already been finalized and is locked.");
        var creating = existing is null;

        var goLive = await GetGoLiveAsync(tenantId, cancellationToken);
        var collections = await Db.MilkCollections.Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && x.CollectionDate >= cycle.StartDate && x.CollectionDate <= cycle.EndDate
                && x.CreatedAtUtc >= goLive && x.CollectionStatus != MilkCollectionStatus.Settled)
            .OrderBy(x => x.CollectionDate).ThenBy(x => x.CollectionTimeUtc).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
        var qualityStates = await BuildQualityStatesAsync(tenantId, collections, cancellationToken);
        var blockers = ToBlockers(collections, qualityStates);
        var eligible = collections.Where(x => IsSettleable(x, qualityStates[x.Id])).ToArray();
        if (existing is null)
        {
            existing = new FarmerSettlement
            {
                TenantId = tenantId, FarmerId = farmerId, CycleStartDate = cycle.StartDate, CycleEndDate = cycle.EndDate,
                CreatedBy = actor, UpdatedBy = actor
            };
            Db.FarmerSettlements.Add(existing);
        }
        else
        {
            Db.FarmerSettlementLines.RemoveRange(existing.Lines);
            existing.Lines.Clear();
            existing.UpdatedAtUtc = DateTimeOffset.UtcNow;
            existing.UpdatedBy = actor;
        }
        foreach (var collection in eligible)
        {
            var state = qualityStates[collection.Id];
            var ledgerEntryId = await GetLatestQualityLedgerEntryIdAsync(tenantId, collection, state.Decision?.Id, cancellationToken);
            existing.Lines.Add(new FarmerSettlementLine
            {
                TenantId = tenantId, SettlementId = existing.Id, FarmerId = farmerId, MilkCollectionId = collection.Id,
                FarmerLedgerEntryId = ledgerEntryId, MilkQualityDecisionId = state.Decision?.Id,
                OriginalCollectionStatus = collection.CollectionStatus,
                CollectionDate = collection.CollectionDate, ShiftType = collection.ShiftType,
                MilkType = collection.MilkType, QuantityLitres = state.PayableQuantity,
                OriginalQuantityLitres = collection.QuantityLitres,
                RejectedQuantityLitres = state.RejectedQuantity,
                HeldQuantityLitres = state.HeldQuantity,
                QualityTestingRequired = state.TestingRequired,
                FatPercentage = state.PayableFat, SNFPercentage = state.PayableSnf,
                RatePerLitre = collection.RatePerLitre!.Value, Amount = collection.TotalAmount!.Value
            });
        }
        existing.TotalMilkAmount = existing.Lines.Sum(x => x.Amount);
        existing.AdvanceRecoveryAmount = 0m;
        existing.FarmerCreditRecoveryAmount = 0m;
        var proposed = await deductions.PreviewAsync(farmerId, cycle.StartDate, existing.TotalMilkAmount, cancellationToken);
        existing.AdvanceRecoveryPreviewFingerprint = proposed.Fingerprint;
        AddAudit(tenantId, "FarmerSettlement", existing.Id, creating ? "DraftCreated" : "DraftRefreshed",
            actor, $"Cycle {cycle.StartDate:yyyy-MM-dd} to {cycle.EndDate:yyyy-MM-dd}; {existing.Lines.Count} priced lines; {blockers.Count} blocking collections.");
        if (!Db.Database.IsSqlServer()) existing.RowVersion = RandomNumberGenerator.GetBytes(8);
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await GetAsync(existing.Id, cancellationToken))!;
    }

    public async Task<FarmerSettlementDetails> FinalizeAsync(Guid settlementId, string? expectedRowVersion,
        CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner)
            throw new UnauthorizedAccessException("Only the dairy Owner can finalize a farmer settlement.");
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var settlement = await Db.FarmerSettlements.Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == settlementId, cancellationToken)
            ?? throw new OperationalOperationException("Settlement not found in this dairy.");
        if (settlement.Status == FarmerSettlementStatus.Finalized)
            return await MakeDetailsAsync(settlement, cancellationToken);
        if (settlement.Status == FarmerSettlementStatus.Reversed || !settlement.IsCurrent)
            throw new OperationalOperationException("This settlement was reversed and cannot be finalized again. Create a replacement draft.");
        CheckRowVersion(expectedRowVersion, settlement.RowVersion, "Settlement draft changed. Refresh it before finalizing.");
        var goLive = await GetGoLiveAsync(tenantId, cancellationToken);
        var collections = await Db.MilkCollections.Where(x => x.TenantId == tenantId && x.FarmerId == settlement.FarmerId
                && x.CollectionDate >= settlement.CycleStartDate && x.CollectionDate <= settlement.CycleEndDate
                && x.CreatedAtUtc >= goLive && x.CollectionStatus != MilkCollectionStatus.Settled)
            .OrderBy(x => x.CollectionDate).ThenBy(x => x.CollectionTimeUtc).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
        var qualityStates = await BuildQualityStatesAsync(tenantId, collections, cancellationToken);
        var blockers = ToBlockers(collections, qualityStates);
        if (blockers.Count > 0)
        {
            var ids = string.Join(", ", blockers.Select(x => x.CollectionId));
            throw new OperationalOperationException($"Cannot finalize: {blockers.Count} collection(s) need pricing or review. Collection IDs: {ids}. Open the Pending pricing / review queue and resolve them first.");
        }
        var eligible = collections.Where(x => IsSettleable(x, qualityStates[x.Id])).ToArray();
        if (eligible.Length == 0)
            throw new OperationalOperationException("This cycle has no priced, cleared milk collections to finalize.");
        var draftLines = settlement.Lines.OrderBy(x => x.MilkCollectionId).ToArray();
        var currentIds = eligible.Select(x => x.Id).Order().ToArray();
        var draftIds = draftLines.Select(x => x.MilkCollectionId).Order().ToArray();
        if (!currentIds.SequenceEqual(draftIds) || eligible.Any(collection =>
            {
                var line = draftLines.Single(item => item.MilkCollectionId == collection.Id);
                var state = qualityStates[collection.Id];
                return line.Amount != collection.TotalAmount || line.QuantityLitres != state.PayableQuantity
                    || line.MilkQualityDecisionId != state.Decision?.Id || line.FatPercentage != state.PayableFat
                    || line.SNFPercentage != state.PayableSnf || line.RejectedQuantityLitres != state.RejectedQuantity
                    || line.HeldQuantityLitres != state.HeldQuantity || line.QualityTestingRequired != state.TestingRequired;
            }))
            throw new OperationalOperationException("Collections changed after this draft was prepared. Refresh the draft, review the updated lines, then finalize again.");

        var approvedAddenda = await Db.FarmerSettlementAddenda.Where(x => x.TenantId == tenantId
                && x.SettlementId == settlement.Id && x.Status == FarmerSettlementAddendumStatus.Approved)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var recoveryCapacity = Math.Max(0m, settlement.TotalMilkAmount + approvedAddenda);
        var recoveryPreview = await deductions.PreviewAsync(settlement.FarmerId, settlement.CycleStartDate, recoveryCapacity, cancellationToken);
        if (recoveryPreview.Fingerprint != settlement.AdvanceRecoveryPreviewFingerprint)
            throw new OperationalOperationException("Advance balances, recovery plans, or farmer credit changed after the draft was prepared. Refresh the draft and review its deduction breakdown before finalizing.");

        var now = DateTimeOffset.UtcNow;
        foreach (var collection in eligible)
        {
            collection.CollectionStatus = MilkCollectionStatus.Settled;
            collection.UpdatedAtUtc = now;
            collection.UpdatedBy = actor;
            if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);
        }
        var postedDeductions = await deductions.PostAsync(settlement.Id, settlement.FarmerId,
            settlement.CycleStartDate, recoveryCapacity, actor, cancellationToken);
        settlement.AdvanceRecoveryAmount = postedDeductions.AdvanceAmount;
        settlement.FarmerCreditRecoveryAmount = postedDeductions.FarmerCreditAmount;
        settlement.Status = FarmerSettlementStatus.Finalized;
        settlement.FinalizedAtUtc = now;
        settlement.FinalizedBy = actor;
        settlement.UpdatedAtUtc = now;
        settlement.UpdatedBy = actor;
        if (!Db.Database.IsSqlServer()) settlement.RowVersion = RandomNumberGenerator.GetBytes(8);
        AddAudit(tenantId, "FarmerSettlement", settlement.Id, "Finalized", actor,
            $"Cycle {settlement.CycleStartDate:yyyy-MM-dd} to {settlement.CycleEndDate:yyyy-MM-dd}; {draftLines.Length} lines; total {settlement.TotalMilkAmount:0.00}.");
        AddAudit(tenantId, "FarmerSettlement", settlement.Id, "CollectionsLocked", actor,
            $"Farmer {settlement.FarmerId}; {eligible.Length} collections are now locked.");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await GetAsync(settlement.Id, cancellationToken))!;
    }

    public async Task<IReadOnlyList<FarmerCollectionReviewItem>> GetCollectionsRequiringReviewAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        var rows = await (from x in Db.MilkCollections.AsNoTracking()
            join farmer in Db.Farmers.AsNoTracking() on new { x.FarmerId, x.TenantId } equals new { FarmerId = farmer.Id, farmer.TenantId }
            where x.TenantId == tenantId && (x.CollectionStatus == MilkCollectionStatus.RequiresReview || x.SyncStatus == MilkCollectionSyncStatus.Conflict)
            orderby x.CollectionDate, x.CollectionTimeUtc
            select new { x.Id, x.FarmerId, farmer.FarmerCode, farmer.FullName, x.CollectionDate, x.ShiftType,
                x.MilkType, x.QuantityLitres, x.PricingStatus, x.CollectionStatus, x.SyncStatus, x.ReviewReasons,
                RequiresSettlementAddendum = Db.FarmerSettlements.Any(s => s.TenantId == x.TenantId && s.FarmerId == x.FarmerId
                    && s.Status == FarmerSettlementStatus.Finalized && s.CycleStartDate <= x.CollectionDate && s.CycleEndDate >= x.CollectionDate),
                x.RowVersion })
            .ToListAsync(cancellationToken);
        return rows.Select(x => new FarmerCollectionReviewItem(x.Id, x.FarmerId, x.FarmerCode, x.FullName,
            x.CollectionDate, x.ShiftType, x.MilkType, x.QuantityLitres, x.PricingStatus, x.CollectionStatus,
            x.SyncStatus, x.ReviewReasons, x.RequiresSettlementAddendum, Convert.ToBase64String(x.RowVersion))).ToArray();
    }

    public async Task ClearCollectionReviewAsync(Guid collectionId, string reason, string expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var tenantId = await RequireCollectionCorrectionPermissionAsync(cancellationToken);
        var actor = RequireUserId();
        reason = CleanOptional(reason) ?? throw new OperationalOperationException("Enter why this collection was reviewed and cleared.");
        if (reason.Length < 5 || reason.Length > 500) throw new OperationalOperationException("Review reason must contain 5 to 500 characters.");
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == collectionId, cancellationToken)
            ?? throw new OperationalOperationException("Collection not found in this dairy.");
        if (collection.CollectionStatus == MilkCollectionStatus.Settled)
            throw new OperationalOperationException("A settled collection cannot be changed. Use the authorized financial adjustment workflow.");
        var cycle = FarmerSettlementCycleCalculator.Calculate(collection.CollectionDate);
        if (await Db.FarmerSettlements.AnyAsync(x => x.TenantId == tenantId && x.FarmerId == collection.FarmerId
                && x.CycleStartDate == cycle.StartDate && x.CycleEndDate == cycle.EndDate
                && x.Status == FarmerSettlementStatus.Finalized, cancellationToken))
            throw new OperationalOperationException("This collection belongs to a finalized cycle. It remains preserved as a conflict until an Owner completes a separate financial adjustment.");
        if (collection.CollectionStatus != MilkCollectionStatus.RequiresReview && collection.SyncStatus != MilkCollectionSyncStatus.Conflict)
            throw new OperationalOperationException("This collection is not waiting for review.");
        CheckRowVersion(expectedRowVersion, collection.RowVersion, "Collection changed while you were reviewing it. Reload the queue.");
        collection.CollectionStatus = MilkCollectionStatus.Recorded;
        collection.SyncStatus = MilkCollectionSyncStatus.ServerRecorded;
        collection.ReviewReasons = null;
        collection.UpdatedAtUtc = DateTimeOffset.UtcNow;
        collection.UpdatedBy = actor;
        if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);
        AddAudit(tenantId, "MilkCollection", collection.Id, "ReviewCleared", actor, reason);
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<FarmerSettlementAddendumDetails> RequestLateCollectionAddendumAsync(Guid collectionId,
        RequestFarmerSettlementAddendumRequest request, CancellationToken cancellationToken)
    {
        var tenantId = await RequireCollectionCorrectionPermissionAsync(cancellationToken);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Addendum request key is missing.");
        var reason = CleanOptional(request.Reason) ?? throw new OperationalOperationException("Enter a reason for the late collection addendum.");
        if (reason.Length < 5 || reason.Length > 500) throw new OperationalOperationException("Addendum reason must contain 5 to 500 characters.");
        var duplicate = await Db.FarmerSettlementAddenda.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            ValidateAddendumReplay(duplicate, collectionId, reason);
            return ToAddendumDetails(duplicate);
        }

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var retry = await Db.FarmerSettlementAddenda.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (retry is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            ValidateAddendumReplay(retry, collectionId, reason);
            return ToAddendumDetails(retry);
        }
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == collectionId, cancellationToken)
            ?? throw new OperationalOperationException("Collection not found in this dairy.");
        var ledgerGoLiveAtUtc = await GetGoLiveAsync(tenantId, cancellationToken);
        if (collection.CreatedAtUtc < ledgerGoLiveAtUtc)
            throw new OperationalOperationException("Collections created before this dairy's ledger go-live date cannot be paid through a late addendum. Enter their approved opening balance through the go-live balance workflow.");
        if (collection.CollectionStatus != MilkCollectionStatus.RequiresReview || collection.SyncStatus != MilkCollectionSyncStatus.Conflict)
            throw new OperationalOperationException("A payable addendum can be requested only for a late collection preserved as a review conflict.");
        if (collection.CollectionStatus == MilkCollectionStatus.Settled)
            throw new OperationalOperationException("This collection has already been settled through an approved workflow.");
        var cycle = FarmerSettlementCycleCalculator.Calculate(collection.CollectionDate);
        var settlement = await Db.FarmerSettlements.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.FarmerId == collection.FarmerId && x.CycleStartDate == cycle.StartDate
                && x.CycleEndDate == cycle.EndDate && x.Status == FarmerSettlementStatus.Finalized, cancellationToken)
            ?? throw new OperationalOperationException("This late collection does not belong to a finalized cycle.");
        if (await Db.FarmerSettlementAddenda.AnyAsync(x => x.TenantId == tenantId && x.MilkCollectionId == collectionId
                && x.Status != FarmerSettlementAddendumStatus.Rejected, cancellationToken))
            throw new OperationalOperationException("An addendum request already exists for this collection.");

        if (collection.PricingStatus != MilkPricingStatus.Priced || !collection.RatePerLitre.HasValue || !collection.TotalAmount.HasValue)
        {
            var pricingTimestamp = collection.ClientCreatedAtUtc ?? collection.CollectionTimeUtc;
            var quote = await rateCalculator.CalculateAsync(tenantId, pricingTimestamp, collection.MilkType,
                collection.QuantityLitres, collection.FatPercentage, collection.SNFPercentage, cancellationToken);
            if (quote.Status != MilkPricingStatus.Priced || !quote.RatePerLitre.HasValue || !quote.TotalAmount.HasValue)
                throw new OperationalOperationException($"This late collection cannot be priced for an addendum yet: {quote.PendingReason ?? "no applicable approved rate chart"}");
            var previousHistory = await Db.MilkPricingHistories.AsNoTracking().Where(x => x.TenantId == tenantId
                    && x.MilkCollectionId == collectionId)
                .OrderByDescending(x => x.CalculatedAtUtc).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);
            collection.RatePerLitre = quote.RatePerLitre;
            collection.TotalAmount = quote.TotalAmount;
            collection.MilkRateChartId = quote.MilkRateChartId;
            collection.MilkRateChartDetailId = quote.MilkRateChartDetailId;
            collection.PricingStatus = MilkPricingStatus.Priced;
            collection.UpdatedAtUtc = DateTimeOffset.UtcNow;
            collection.UpdatedBy = actor;
            if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);
            Db.MilkPricingHistories.Add(new MilkPricingHistory
            {
                TenantId = tenantId, MilkCollectionId = collection.Id, MilkRateChartId = quote.MilkRateChartId,
                MilkRateChartDetailId = quote.MilkRateChartDetailId, PreviousPricingHistoryId = previousHistory,
                MilkType = collection.MilkType, PricingStatus = quote.Status,
                PricingAction = MilkPricingAction.PendingCollectionPriced, PricingTimestampUtc = quote.PricingTimestampUtc,
                AppliedQuantityLitres = collection.QuantityLitres, AppliedFatPercentage = collection.FatPercentage,
                AppliedSNFPercentage = collection.SNFPercentage, AppliedRatePerLitre = quote.RatePerLitre,
                CalculatedAmount = quote.TotalAmount, PricingReason = quote.PendingReason,
                CalculatedAtUtc = DateTimeOffset.UtcNow, CalculatedBy = actor
            });
            AddAudit(tenantId, "MilkCollection", collection.Id, "LateCollectionPricedForAddendum", actor,
                $"Settlement {settlement.Id}; chart {quote.MilkRateChartId}; {quote.TotalAmount:0.00}; the finalized settlement snapshot was not changed.");
            await Db.SaveChangesAsync(cancellationToken);
        }
        var addendum = new FarmerSettlementAddendum
        {
            TenantId = tenantId, FarmerId = collection.FarmerId, SettlementId = settlement.Id, MilkCollectionId = collection.Id,
            IdempotencyKey = request.IdempotencyKey, CollectionDate = collection.CollectionDate, MilkType = collection.MilkType,
            QuantityLitres = collection.QuantityLitres, FatPercentage = collection.FatPercentage, SNFPercentage = collection.SNFPercentage,
            RatePerLitre = collection.RatePerLitre!.Value, Amount = collection.TotalAmount!.Value, Reason = reason,
            ExpectedCollectionRowVersion = collection.RowVersion.ToArray(), RequestedBy = actor, RequestedAtUtc = DateTimeOffset.UtcNow
        };
        if (!Db.Database.IsSqlServer()) addendum.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.FarmerSettlementAddenda.Add(addendum);
        AddAudit(tenantId, "FarmerSettlementAddendum", addendum.Id, "LateCollectionAddendumRequested", actor,
            $"Settlement {settlement.Id}; collection {collection.Id}; amount {addendum.Amount:0.00}; {reason}");
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToAddendumDetails(addendum);
        }
        catch (DbUpdateException)
        {
            try { await transaction.RollbackAsync(CancellationToken.None); } catch { }
            Db.Entry(addendum).State = EntityState.Detached;
            DetachAudit("FarmerSettlementAddendum", addendum.Id);
            var concurrent = await Db.FarmerSettlementAddenda.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
            if (concurrent is null) throw;
            ValidateAddendumReplay(concurrent, collectionId, reason);
            return ToAddendumDetails(concurrent);
        }
    }

    public async Task<FarmerSettlementAddendumDetails> ReviewSettlementAddendumAsync(Guid addendumId,
        ReviewFarmerSettlementAddendumRequest request, CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can approve or reject a payable addendum.");
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var addendum = await Db.FarmerSettlementAddenda.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == addendumId, cancellationToken)
            ?? throw new OperationalOperationException("Payable addendum not found in this dairy.");
        if (addendum.Status != FarmerSettlementAddendumStatus.PendingApproval) return ToAddendumDetails(addendum);
        CheckRowVersion(request.ExpectedRowVersion, addendum.RowVersion, "This addendum changed. Reload the Owner review queue.");
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Id == addendum.MilkCollectionId && x.FarmerId == addendum.FarmerId, cancellationToken)
            ?? throw new OperationalOperationException("The collection for this addendum no longer exists.");
        if (!collection.RowVersion.SequenceEqual(addendum.ExpectedCollectionRowVersion)
            || collection.CollectionStatus != MilkCollectionStatus.RequiresReview
            || collection.SyncStatus != MilkCollectionSyncStatus.Conflict || collection.PricingStatus != MilkPricingStatus.Priced
            || collection.TotalAmount != addendum.Amount || collection.RatePerLitre != addendum.RatePerLitre)
            throw new OperationalOperationException("The late collection changed after this addendum was requested. Reconcile the collection and submit a new request.");
        var now = DateTimeOffset.UtcNow;
        addendum.ReviewedBy = actor;
        addendum.ReviewedAtUtc = now;
        addendum.ReviewNotes = CleanOptional(request.ReviewNotes);
        if (request.Approve)
        {
            var cycle = FarmerSettlementCycleCalculator.Calculate(collection.CollectionDate);
            if (!await Db.FarmerSettlements.AnyAsync(x => x.TenantId == tenantId && x.Id == addendum.SettlementId
                    && x.FarmerId == addendum.FarmerId && x.Status == FarmerSettlementStatus.Finalized
                    && x.CycleStartDate == cycle.StartDate && x.CycleEndDate == cycle.EndDate, cancellationToken))
                throw new OperationalOperationException("The finalized settlement linked to this addendum could not be verified.");
            if (addendum.Amount > 0)
            {
                var ledger = new FarmerLedgerEntry
                {
                    TenantId = tenantId, FarmerId = addendum.FarmerId, EntryDate = addendum.CollectionDate,
                    EntryType = FarmerLedgerEntryType.CreditAdjustment, SourceType = FarmerLedgerSourceType.Adjustment,
                    SourceId = addendum.Id, CreditAmount = addendum.Amount, Description = "Approved late collection payable addendum",
                    Reason = addendum.Reason, PostedAtUtc = now, PostedBy = actor
                };
                addendum.FarmerLedgerEntryId = ledger.Id;
                Db.FarmerLedgerEntries.Add(ledger);
            }
            addendum.Status = FarmerSettlementAddendumStatus.Approved;
            collection.CollectionStatus = MilkCollectionStatus.Settled;
            collection.SyncStatus = MilkCollectionSyncStatus.ServerRecorded;
            collection.ReviewReasons = null;
            collection.UpdatedAtUtc = now;
            collection.UpdatedBy = actor;
            if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);
        }
        else addendum.Status = FarmerSettlementAddendumStatus.Rejected;
        if (!Db.Database.IsSqlServer()) addendum.RowVersion = RandomNumberGenerator.GetBytes(8);
        AddAudit(tenantId, "FarmerSettlementAddendum", addendum.Id,
            request.Approve ? "LateCollectionAddendumApproved" : "LateCollectionAddendumRejected", actor,
            $"Settlement {addendum.SettlementId}; collection {addendum.MilkCollectionId}; amount {addendum.Amount:0.00}; {addendum.ReviewNotes}");
        if (request.Approve)
            AddAudit(tenantId, "MilkCollection", collection.Id, "LateCollectionAddendumSettled", actor,
                $"Payable addendum {addendum.Id} approved; finalized settlement snapshot unchanged.");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToAddendumDetails(addendum);
    }

    public async Task<FarmerPaymentDetails> RecordPaymentAsync(Guid settlementId, RecordFarmerPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = await RequirePaymentAccessAsync(cancellationToken);
        var actor = RequireUserId();
        ValidateMoney(request.Amount, "Payment");
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Payment request key is missing. Reload the page and retry.");
        if (request.PaymentDate == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid payment date.");
        if (!Enum.IsDefined(request.PaymentMethod)) throw new OperationalOperationException("Choose a supported payment method.");
        var reference = CleanOptional(request.ReferenceNumber);
        if (request.PaymentMethod is FarmerPaymentMethod.Upi or FarmerPaymentMethod.BankTransfer && string.IsNullOrWhiteSpace(reference))
            throw new OperationalOperationException("Enter the UPI or bank reference number.");
        var duplicate = await Db.FarmerPayments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.SettlementId != settlementId || duplicate.PaymentDate != request.PaymentDate || duplicate.Amount != request.Amount
                || duplicate.PaymentMethod != request.PaymentMethod || duplicate.ReferenceNumber != reference
                || duplicate.Remarks != CleanOptional(request.Remarks))
                throw new OperationalOperationException("This payment request key was already used with different details.");
            return ToPaymentDetails(duplicate);
        }

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var concurrentRetry = await Db.FarmerPayments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (concurrentRetry is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            ValidatePaymentReplay(concurrentRetry, settlementId, request, reference);
            return ToPaymentDetails(concurrentRetry);
        }
        var settlement = await Db.FarmerSettlements.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == settlementId, cancellationToken)
            ?? throw new OperationalOperationException("Settlement not found in this dairy.");
        if (settlement.Status != FarmerSettlementStatus.Finalized)
            throw new OperationalOperationException("Payments can be recorded only against a finalized settlement.");
        var alreadyPaid = await Db.FarmerPayments.Where(x => x.TenantId == tenantId && x.SettlementId == settlementId)
            .SumAsync(x => x.Amount - x.ReversedAmount, cancellationToken);
        var approvedAddenda = await Db.FarmerSettlementAddenda.Where(x => x.TenantId == tenantId
                && x.SettlementId == settlementId && x.Status == FarmerSettlementAddendumStatus.Approved)
            .SumAsync(x => x.Amount, cancellationToken);
        var outstanding = settlement.TotalMilkAmount + approvedAddenda - settlement.AdvanceRecoveryAmount - settlement.FarmerCreditRecoveryAmount - alreadyPaid;
        if (request.Amount > outstanding)
            throw new OperationalOperationException($"Payment exceeds outstanding amount of {Math.Max(0, outstanding):0.00}.");
        var paymentId = Guid.NewGuid();
        var ledger = new FarmerLedgerEntry
        {
            TenantId = tenantId, FarmerId = settlement.FarmerId, EntryDate = request.PaymentDate,
            EntryType = FarmerLedgerEntryType.Payment, SourceType = FarmerLedgerSourceType.Payment, SourceId = paymentId,
            DebitAmount = request.Amount, Description = "Farmer settlement payment", PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor
        };
        var payment = new FarmerPayment
        {
            Id = paymentId, TenantId = tenantId, FarmerId = settlement.FarmerId, SettlementId = settlement.Id,
            FarmerLedgerEntryId = ledger.Id, IdempotencyKey = request.IdempotencyKey, PaymentDate = request.PaymentDate,
            Amount = request.Amount, PaymentMethod = request.PaymentMethod, ReferenceNumber = reference,
            Remarks = CleanOptional(request.Remarks), RecordedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        if (!Db.Database.IsSqlServer()) payment.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.FarmerLedgerEntries.Add(ledger);
        Db.FarmerPayments.Add(payment);
        AddAudit(tenantId, "FarmerPayment", payment.Id, "PaymentRecorded", actor,
            $"Settlement {settlement.Id}; {request.Amount:0.00}; {request.PaymentMethod}; payment recorded, external transfer not verified.");
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToPaymentDetails(payment);
        }
        catch (DbUpdateException)
        {
            try { await transaction.RollbackAsync(CancellationToken.None); } catch { }
            Db.Entry(ledger).State = EntityState.Detached;
            Db.Entry(payment).State = EntityState.Detached;
            DetachAudit("FarmerPayment", payment.Id);
            var concurrent = await Db.FarmerPayments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
            if (concurrent is null) throw;
            ValidatePaymentReplay(concurrent, settlementId, request, reference);
            return ToPaymentDetails(concurrent);
        }
    }

    public async Task<FarmerPaymentAdjustmentDetails> RequestReversalAsync(Guid paymentId,
        RequestFarmerPaymentReversalRequest request, CancellationToken cancellationToken)
    {
        var tenantId = await RequirePaymentAccessAsync(cancellationToken);
        var actor = RequireUserId();
        ValidateMoney(request.Amount, "Reversal");
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Reversal request key is missing.");
        var reason = CleanOptional(request.Reason) ?? throw new OperationalOperationException("Enter the reason for the payment reversal.");
        if (reason.Length < 5) throw new OperationalOperationException("Reversal reason must contain at least five characters.");
        var duplicate = await Db.FarmerPaymentAdjustments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.FarmerPaymentId != paymentId || duplicate.Amount != request.Amount || duplicate.Reason != reason)
                throw new OperationalOperationException("This reversal request key was already used with different details.");
            return ToAdjustmentDetails(duplicate);
        }
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var concurrentRetry = await Db.FarmerPaymentAdjustments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (concurrentRetry is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (concurrentRetry.FarmerPaymentId != paymentId || concurrentRetry.Amount != request.Amount || concurrentRetry.Reason != reason)
                throw new OperationalOperationException("This reversal request key was already used with different details.");
            return ToAdjustmentDetails(concurrentRetry);
        }
        var payment = await Db.FarmerPayments.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == paymentId, cancellationToken)
            ?? throw new OperationalOperationException("Payment not found in this dairy.");
        var pendingAmount = await Db.FarmerPaymentAdjustments.Where(x => x.TenantId == tenantId && x.FarmerPaymentId == paymentId
                && x.Status == FarmerPaymentAdjustmentStatus.PendingApproval)
            .SumAsync(x => x.Amount, cancellationToken);
        var available = payment.Amount - payment.ReversedAmount - pendingAmount;
        if (request.Amount > available)
            throw new OperationalOperationException($"Requested reversal exceeds the unreversed payment amount of {Math.Max(0, available):0.00}.");
        var adjustment = new FarmerPaymentAdjustment
        {
            TenantId = tenantId, FarmerId = payment.FarmerId, FarmerPaymentId = payment.Id,
            IdempotencyKey = request.IdempotencyKey, Amount = request.Amount, Reason = reason,
            RequestedBy = actor, RequestedAtUtc = DateTimeOffset.UtcNow
        };
        if (!Db.Database.IsSqlServer()) adjustment.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.FarmerPaymentAdjustments.Add(adjustment);
        AddAudit(tenantId, "FarmerPaymentAdjustment", adjustment.Id, "ReversalRequested", actor,
            $"Payment {payment.Id}; amount {request.Amount:0.00}; {reason}");
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToAdjustmentDetails(adjustment);
        }
        catch (DbUpdateException)
        {
            try { await transaction.RollbackAsync(CancellationToken.None); } catch { }
            Db.Entry(adjustment).State = EntityState.Detached;
            DetachAudit("FarmerPaymentAdjustment", adjustment.Id);
            var concurrent = await Db.FarmerPaymentAdjustments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
            if (concurrent is null) throw;
            if (concurrent.FarmerPaymentId != paymentId || concurrent.Amount != request.Amount || concurrent.Reason != reason)
                throw new OperationalOperationException("This reversal request key was already used with different details.");
            return ToAdjustmentDetails(concurrent);
        }
    }

    public async Task<FarmerPaymentAdjustmentDetails> ReviewReversalAsync(Guid adjustmentId,
        ReviewFarmerPaymentReversalRequest request, CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can approve or reject payment reversals.");
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var adjustment = await Db.FarmerPaymentAdjustments.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == adjustmentId, cancellationToken)
            ?? throw new OperationalOperationException("Reversal request not found in this dairy.");
        if (adjustment.Status != FarmerPaymentAdjustmentStatus.PendingApproval)
            return ToAdjustmentDetails(adjustment);
        CheckRowVersion(request.ExpectedRowVersion, adjustment.RowVersion, "This reversal request changed. Reload the approval queue.");
        var payment = await Db.FarmerPayments.SingleAsync(x => x.TenantId == tenantId && x.Id == adjustment.FarmerPaymentId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        adjustment.ReviewedBy = actor;
        adjustment.ReviewedAtUtc = now;
        adjustment.ReviewNotes = CleanOptional(request.ReviewNotes);
        if (request.Approve)
        {
            if (payment.ReversedAmount + adjustment.Amount > payment.Amount)
                throw new OperationalOperationException("The approved reversal would exceed the remaining payment amount.");
            payment.ReversedAmount += adjustment.Amount;
            payment.Status = payment.ReversedAmount == payment.Amount ? FarmerPaymentStatus.Reversed : FarmerPaymentStatus.PartiallyReversed;
            adjustment.Status = FarmerPaymentAdjustmentStatus.Approved;
            var ledger = new FarmerLedgerEntry
            {
                TenantId = tenantId, FarmerId = payment.FarmerId, EntryDate = DateOnly.FromDateTime(now.UtcDateTime),
                EntryType = FarmerLedgerEntryType.Reversal, SourceType = FarmerLedgerSourceType.Reversal,
                SourceId = adjustment.Id, CreditAmount = adjustment.Amount, Description = "Approved farmer payment reversal",
                Reason = adjustment.Reason, ReversalOfEntryId = payment.FarmerLedgerEntryId,
                PostedAtUtc = now, PostedBy = actor
            };
            adjustment.ReversalLedgerEntryId = ledger.Id;
            Db.FarmerLedgerEntries.Add(ledger);
            if (!Db.Database.IsSqlServer()) payment.RowVersion = RandomNumberGenerator.GetBytes(8);
        }
        else adjustment.Status = FarmerPaymentAdjustmentStatus.Rejected;
        if (!Db.Database.IsSqlServer()) adjustment.RowVersion = RandomNumberGenerator.GetBytes(8);
        AddAudit(tenantId, "FarmerPaymentAdjustment", adjustment.Id,
            request.Approve ? "ReversalApproved" : "ReversalRejected", actor,
            $"Payment {payment.Id}; amount {adjustment.Amount:0.00}; {adjustment.ReviewNotes}");
        if (request.Approve)
            await RecordSecuritySignalAsync("Payment.Reversed", tenantId, actor, SecuritySeverity.High, actor, cancellationToken);
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToAdjustmentDetails(adjustment);
    }

    public async Task<IReadOnlyList<FarmerPaymentAdjustmentDetails>> GetPendingReversalsAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        var pending = await Db.FarmerPaymentAdjustments.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.Status == FarmerPaymentAdjustmentStatus.PendingApproval)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(cancellationToken);
        return pending.Select(ToAdjustmentDetails).ToArray();
    }

    public async Task<FarmerSettlementReversalDetails> RequestSettlementReversalAsync(Guid settlementId,
        RequestFarmerSettlementReversalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAdvanceReversalAccessAsync(cancellationToken);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Settlement reversal key is missing.");
        var reason = CleanOptional(request.Reason);
        if (reason is null || reason.Length < 5) throw new OperationalOperationException("Enter a settlement reversal reason of at least five characters.");
        var duplicate = await Db.FarmerSettlementReversals.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.SettlementId != settlementId || duplicate.Reason != reason)
                throw new OperationalOperationException("This reversal key was already used with different details.");
            return ToSettlementReversalDetails(duplicate);
        }
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var settlement = await Db.FarmerSettlements.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == settlementId, cancellationToken)
            ?? throw new OperationalOperationException("Settlement not found in this dairy.");
        if (settlement.Status != FarmerSettlementStatus.Finalized || !settlement.IsCurrent)
            throw new OperationalOperationException("Only a current finalized settlement can be reversed.");
        CheckRowVersion(request.ExpectedRowVersion, settlement.RowVersion, "Settlement changed. Refresh before requesting a reversal.");
        var netPayments = await Db.FarmerPayments.Where(x => x.TenantId == tenantId && x.SettlementId == settlementId)
            .SumAsync(x => x.Amount - x.ReversedAmount, cancellationToken);
        if (netPayments > 0) throw new OperationalOperationException("Reverse every recorded payment fully before requesting a settlement reversal.");
        if (await Db.FarmerSettlementAddenda.AnyAsync(x => x.TenantId == tenantId && x.SettlementId == settlementId
                && x.Status == FarmerSettlementAddendumStatus.Approved, cancellationToken))
            throw new OperationalOperationException("This settlement has an approved payable addendum. Reverse or settle that separate payable before reversing the cycle.");
        var reversal = new FarmerSettlementReversal
        {
            TenantId = tenantId, FarmerId = settlement.FarmerId, SettlementId = settlement.Id,
            IdempotencyKey = request.IdempotencyKey, Reason = reason,
            Status = FarmerSettlementReversalStatus.PendingApproval, RequestedBy = actor,
            RequestedAtUtc = DateTimeOffset.UtcNow
        };
        if (!Db.Database.IsSqlServer()) reversal.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.FarmerSettlementReversals.Add(reversal);
        AddAudit(tenantId, "FarmerSettlementReversal", reversal.Id, "SettlementReversalRequested", actor,
            $"Settlement {settlement.Id}; {reason}");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToSettlementReversalDetails(reversal);
    }

    public async Task<FarmerSettlementReversalDetails> ReviewSettlementReversalAsync(Guid reversalId,
        ReviewFarmerSettlementReversalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAdvanceReversalAccessAsync(cancellationToken);
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var reversal = await Db.FarmerSettlementReversals.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == reversalId, cancellationToken)
            ?? throw new OperationalOperationException("Settlement reversal request not found in this dairy.");
        if (reversal.Status != FarmerSettlementReversalStatus.PendingApproval)
            throw new OperationalOperationException("This settlement reversal has already been reviewed.");
        if (reversal.RequestedBy == actor) throw new UnauthorizedAccessException("The reversal requester cannot approve their own request.");
        CheckRowVersion(request.ExpectedRowVersion, reversal.RowVersion, "Reversal request changed. Refresh the approval queue.");
        var notes = CleanOptional(request.ReviewNotes);
        reversal.ReviewedBy = actor; reversal.ReviewedAtUtc = DateTimeOffset.UtcNow; reversal.ReviewNotes = notes;
        if (!request.Approve)
        {
            if (notes is null || notes.Length < 5) throw new OperationalOperationException("Enter a reason of at least five characters when rejecting.");
            reversal.Status = FarmerSettlementReversalStatus.Rejected;
        }
        else
        {
            var settlement = await Db.FarmerSettlements.Include(x => x.Lines).SingleOrDefaultAsync(x => x.TenantId == tenantId
                    && x.Id == reversal.SettlementId, cancellationToken)
                ?? throw new OperationalOperationException("Settlement not found in this dairy.");
            if (settlement.Status != FarmerSettlementStatus.Finalized || !settlement.IsCurrent)
                throw new OperationalOperationException("Settlement is no longer eligible for reversal.");
            var netPayments = await Db.FarmerPayments.Where(x => x.TenantId == tenantId && x.SettlementId == settlement.Id)
                .SumAsync(x => x.Amount - x.ReversedAmount, cancellationToken);
            if (netPayments > 0) throw new OperationalOperationException("Reverse every associated payment before approving this settlement reversal.");
            if (await Db.FarmerSettlementAddenda.AnyAsync(x => x.TenantId == tenantId && x.SettlementId == settlement.Id
                    && x.Status == FarmerSettlementAddendumStatus.Approved, cancellationToken))
                throw new OperationalOperationException("An approved addendum is still linked to this settlement.");

            var originalRecoveries = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId
                    && x.FarmerSettlementId == settlement.Id && x.Source == FarmerAdvanceRecoverySource.SettlementDeduction)
                .ToListAsync(cancellationToken);
            foreach (var original in originalRecoveries)
            {
                var alreadyReversed = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId
                        && x.ReversalOfRecoveryId == original.Id && x.Source == FarmerAdvanceRecoverySource.Reversal)
                    .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
                var remaining = original.Amount - alreadyReversed;
                if (remaining <= 0) continue;
                Db.FarmerAdvanceRecoveries.Add(new FarmerAdvanceRecovery
                {
                    TenantId = tenantId, FarmerId = original.FarmerId, FarmerAdvanceId = original.FarmerAdvanceId,
                    FarmerSettlementId = settlement.Id, RecoveryDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    Amount = remaining, Source = FarmerAdvanceRecoverySource.Reversal,
                    SourceReferenceId = reversal.Id, ReversalOfRecoveryId = original.Id,
                    IdempotencyKey = Guid.NewGuid(), PostedAtUtc = DateTimeOffset.UtcNow, CreatedBy = actor,
                    Remarks = $"Settlement reversal · {reversal.Reason}"
                });
                var advance = await Db.FarmerAdvances.SingleAsync(x => x.TenantId == tenantId && x.Id == original.FarmerAdvanceId, cancellationToken);
                var disbursed = await Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                    .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
                var recoveredNet = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                    .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -(decimal?)x.Amount : (decimal?)x.Amount, cancellationToken) ?? 0m;
                var recoveredAfter = recoveredNet - remaining;
                advance.Status = disbursed <= recoveredAfter ? FarmerAdvanceStatus.Recovered
                    : recoveredAfter > 0 ? FarmerAdvanceStatus.PartiallyRecovered
                    : disbursed < advance.ApprovedAmount ? FarmerAdvanceStatus.PartiallyDisbursed : FarmerAdvanceStatus.Disbursed;
                if (!Db.Database.IsSqlServer()) advance.RowVersion = RandomNumberGenerator.GetBytes(8);
                AddAudit(tenantId, "FarmerAdvanceRecovery", original.Id, "SettlementRecoveryReversed", actor,
                    $"Settlement {settlement.Id}; reversed {remaining:0.00} INR; {reversal.Reason}");
            }

            await deductions.ReverseCreditRecoveryAsync(settlement.Id, actor, cancellationToken);

            var collectionIds = settlement.Lines.Select(x => x.MilkCollectionId).ToArray();
            var collections = await Db.MilkCollections.Where(x => x.TenantId == tenantId && collectionIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            foreach (var line in settlement.Lines)
            {
                if (!collections.TryGetValue(line.MilkCollectionId, out var collection))
                    throw new OperationalOperationException("A source collection is missing; reversal was stopped.");
                collection.CollectionStatus = line.OriginalCollectionStatus;
                collection.UpdatedAtUtc = DateTimeOffset.UtcNow;
                collection.UpdatedBy = actor;
                if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);
            }
            settlement.Status = FarmerSettlementStatus.Reversed;
            settlement.IsCurrent = false;
            settlement.UpdatedAtUtc = DateTimeOffset.UtcNow;
            settlement.UpdatedBy = actor;
            if (!Db.Database.IsSqlServer()) settlement.RowVersion = RandomNumberGenerator.GetBytes(8);
            reversal.Status = FarmerSettlementReversalStatus.Approved;
            AddAudit(tenantId, "FarmerSettlement", settlement.Id, "SettlementReversed", actor,
                $"Reversal {reversal.Id}; source collections restored for a replacement settlement; {reversal.Reason}");
        }
        if (!Db.Database.IsSqlServer()) reversal.RowVersion = RandomNumberGenerator.GetBytes(8);
        AddAudit(tenantId, "FarmerSettlementReversal", reversal.Id,
            request.Approve ? "SettlementReversalApproved" : "SettlementReversalRejected", actor, notes);
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToSettlementReversalDetails(reversal);
    }

    public async Task<IReadOnlyList<FarmerSettlementReversalDetails>> GetPendingSettlementReversalsAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireAdvanceReversalAccessAsync(cancellationToken);
        var rows = await Db.FarmerSettlementReversals.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.Status == FarmerSettlementReversalStatus.PendingApproval)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(cancellationToken);
        return rows.Select(ToSettlementReversalDetails).ToArray();
    }

    public async Task<IReadOnlyList<FarmerSettlementAddendumDetails>> GetPendingSettlementAddendaAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        var pending = await Db.FarmerSettlementAddenda.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.Status == FarmerSettlementAddendumStatus.PendingApproval)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(cancellationToken);
        return pending.Select(ToAddendumDetails).ToArray();
    }

    private async Task<FarmerSettlementDetails> MakeDetailsAsync(FarmerSettlement settlement, CancellationToken cancellationToken)
    {
        var tenantId = settlement.TenantId;
        var farmer = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == settlement.FarmerId)
            .Select(x => new { x.FarmerCode, x.FullName }).SingleAsync(cancellationToken);
        var dairyName = await Db.Tenants.AsNoTracking().Where(x => x.Id == tenantId)
            .Select(x => x.DairyName).SingleAsync(cancellationToken);
        var payments = await Db.FarmerPayments.AsNoTracking().Where(x => x.TenantId == tenantId && x.SettlementId == settlement.Id)
            .OrderBy(x => x.PaymentDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var addenda = await Db.FarmerSettlementAddenda.AsNoTracking().Where(x => x.TenantId == tenantId && x.SettlementId == settlement.Id)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(cancellationToken);
        var approvedAddendumAmount = addenda.Where(x => x.Status == FarmerSettlementAddendumStatus.Approved).Sum(x => x.Amount);
        IReadOnlyList<FarmerAdvanceRecoveryPreview> proposedRecoveries = [];
        IReadOnlyList<FarmerCreditRecoveryPreview> proposedCreditRecoveries = [];
        IReadOnlyList<FarmerAdvanceRecoveryDetails> postedRecoveries = [];
        IReadOnlyList<FarmerCreditRecoveryDetails> postedCreditRecoveries = [];
        var previewIsStale = false;
        var advanceRecoveryAmount = settlement.AdvanceRecoveryAmount;
        var farmerCreditRecoveryAmount = settlement.FarmerCreditRecoveryAmount;
        if (settlement.Status == FarmerSettlementStatus.Draft)
        {
            var preview = await deductions.PreviewAsync(settlement.FarmerId, settlement.CycleStartDate,
                Math.Max(0m, settlement.TotalMilkAmount + approvedAddendumAmount), cancellationToken);
            proposedRecoveries = preview.Advances;
            proposedCreditRecoveries = preview.FarmerCredit;
            advanceRecoveryAmount = preview.AdvanceAmount;
            farmerCreditRecoveryAmount = preview.FarmerCreditAmount;
            previewIsStale = preview.Fingerprint != settlement.AdvanceRecoveryPreviewFingerprint;
        }
        else
        {
            postedRecoveries = (await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId
                    && x.FarmerSettlementId == settlement.Id)
                .OrderBy(x => x.PostedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken))
                .Select(ToAdvanceRecoveryDetails).ToArray();
            var creditRecovery = await Db.FarmerCreditRecoveries.AsNoTracking().Include(x => x.Allocations)
                .Where(x => x.TenantId == tenantId && x.FarmerSettlementId == settlement.Id
                    && x.Type == FarmerCreditTransactionType.SettlementRecovery)
                .SingleOrDefaultAsync(cancellationToken);
            if (creditRecovery is not null)
            {
                var saleIds = creditRecovery.Allocations.Select(x => x.InvoiceSaleId).ToArray();
                var invoiceMap = await Db.InventorySales.AsNoTracking().Where(x => x.TenantId == tenantId && saleIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, cancellationToken);
                var allocations = creditRecovery.Allocations.OrderBy(x => invoiceMap.GetValueOrDefault(x.InvoiceSaleId)?.SaleDate)
                    .Select(x => new FarmerCreditRecoveryPreview(x.InvoiceSaleId,
                        invoiceMap.GetValueOrDefault(x.InvoiceSaleId)?.InvoiceNumber ?? "Invoice unavailable",
                        invoiceMap.GetValueOrDefault(x.InvoiceSaleId)?.SaleDate ?? DateOnly.MinValue,
                        x.Amount, x.Amount, 0m)).ToArray();
                postedCreditRecoveries = [new FarmerCreditRecoveryDetails(creditRecovery.Id, creditRecovery.FarmerSettlementId,
                    creditRecovery.Amount, allocations, creditRecovery.Type)];
            }
        }
        var payableAmount = settlement.TotalMilkAmount + approvedAddendumAmount - advanceRecoveryAmount - farmerCreditRecoveryAmount;
        var paid = payments.Sum(x => x.Amount - x.ReversedAmount);
        var goLive = await GetGoLiveAsync(tenantId, cancellationToken);
        var collections = await Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == settlement.FarmerId
                && x.CollectionDate >= settlement.CycleStartDate && x.CollectionDate <= settlement.CycleEndDate
                && x.CreatedAtUtc >= goLive && x.CollectionStatus != MilkCollectionStatus.Settled)
            .ToListAsync(cancellationToken);
        var qualityStates = await BuildQualityStatesAsync(tenantId, collections, cancellationToken);
        var lines = settlement.Lines.OrderBy(x => x.CollectionDate).ThenBy(x => x.ShiftType).ThenBy(x => x.Id)
            .Select(x => new FarmerSettlementLineDetails(x.MilkCollectionId, x.CollectionDate, x.ShiftType, x.MilkType,
                x.QuantityLitres, x.FatPercentage, x.SNFPercentage, x.RatePerLitre, x.Amount,
                x.MilkQualityDecisionId, x.OriginalQuantityLitres, x.RejectedQuantityLitres, x.HeldQuantityLitres)).ToArray();
        return new FarmerSettlementDetails(settlement.Id, settlement.FarmerId, dairyName, farmer.FarmerCode, farmer.FullName,
            settlement.CycleStartDate, settlement.CycleEndDate, settlement.Status, settlement.TotalMilkAmount,
            approvedAddendumAmount, payableAmount, paid,
            settlement.Status == FarmerSettlementStatus.Reversed ? 0m : Math.Max(0, payableAmount - paid), settlement.CreatedAtUtc,
            settlement.FinalizedAtUtc, Convert.ToBase64String(settlement.RowVersion), lines, ToBlockers(collections, qualityStates),
            payments.Select(ToPaymentDetails).ToArray(), addenda.Select(ToAddendumDetails).ToArray(),
            advanceRecoveryAmount, proposedRecoveries, postedRecoveries, previewIsStale,
            farmerCreditRecoveryAmount, proposedCreditRecoveries, postedCreditRecoveries);
    }

    private async Task<Guid> RequireLedgerViewAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager) throw new UnauthorizedAccessException("Only dairy Owners and Managers can view settlements.");
        var actor = RequireUserId();
        var allowed = await Db.TenantUserPermissionGrants.AnyAsync(x => x.TenantId == tenantId && x.UserId == actor
            && x.Permission == TenantMilkCollectionPermission.ViewFarmerLedger && x.RevokedAtUtc == null, cancellationToken);
        if (!allowed) throw new UnauthorizedAccessException("The Owner must grant you View farmer ledger permission.");
        return tenantId;
    }

    private async Task<Guid> RequirePaymentAccessAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager) throw new UnauthorizedAccessException("Only dairy Owners and permitted Managers can record payment activity.");
        var actor = RequireUserId();
        var allowed = await Db.TenantUserPermissionGrants.AnyAsync(x => x.TenantId == tenantId && x.UserId == actor
            && x.Permission == TenantMilkCollectionPermission.RecordFarmerPayments && x.RevokedAtUtc == null, cancellationToken);
        if (!allowed) throw new UnauthorizedAccessException("The Owner must grant you Record farmer payments permission.");
        return tenantId;
    }

    private async Task<Guid> RequireCollectionCorrectionPermissionAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager) throw new UnauthorizedAccessException("Only Owners and permitted Managers can clear collection review.");
        var actor = RequireUserId();
        var allowed = await Db.TenantUserPermissionGrants.AnyAsync(x => x.TenantId == tenantId && x.UserId == actor
            && x.Permission == TenantMilkCollectionPermission.CorrectCollections && x.RevokedAtUtc == null, cancellationToken);
        if (!allowed) throw new UnauthorizedAccessException("The Owner must grant you Correct collections permission.");
        return tenantId;
    }

    private async Task<Guid> RequireAdvanceReversalAccessAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and permitted Managers can reverse a settlement.");
        if (!await permissions.HasAsync(TenantMilkCollectionPermission.AdvancesReverse, cancellationToken))
            throw new UnauthorizedAccessException("The Owner must grant you advance reversal permission.");
        return tenantId;
    }

    private static string FingerprintRecoveryPreview(IReadOnlyList<FarmerAdvanceRecoveryPreview> preview)
    {
        var canonical = string.Join("\n", preview.OrderBy(x => x.FarmerAdvanceId)
            .Select(x => string.Concat(x.FarmerAdvanceId.ToString("N"), ":",
                x.ProposedAmount.ToString("0.00", CultureInfo.InvariantCulture))));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private async Task<DateTimeOffset> GetGoLiveAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await Db.Tenants.AsNoTracking().Where(x => x.Id == tenantId).Select(x => (DateTimeOffset?)x.LedgerGoLiveAtUtc)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new OperationalOperationException("Farmer ledger cutover settings are missing. Apply the Module 6 database migration.");

    private void DetachAudit(string entityType, Guid entityId)
    {
        foreach (var audit in Db.ChangeTracker.Entries<OperationalAuditLog>()
                     .Where(x => x.Entity.EntityType == entityType && x.Entity.EntityId == entityId).ToArray())
            audit.State = EntityState.Detached;
    }

    private static void ValidatePaymentReplay(FarmerPayment existing, Guid settlementId,
        RecordFarmerPaymentRequest request, string? reference)
    {
        if (existing.SettlementId != settlementId || existing.PaymentDate != request.PaymentDate || existing.Amount != request.Amount
            || existing.PaymentMethod != request.PaymentMethod || existing.ReferenceNumber != reference
            || existing.Remarks != CleanOptional(request.Remarks))
            throw new OperationalOperationException("This payment request key was already used with different details.");
    }

    private async Task<Dictionary<Guid, QualitySettlementState>> BuildQualityStatesAsync(Guid tenantId,
        IReadOnlyCollection<MilkCollection> collections, CancellationToken ct)
    {
        if (collections.Count == 0) return [];
        var ids = collections.Select(x => x.Id).ToArray();
        var latestDecisions = (await Db.MilkQualityDecisions.AsNoTracking().Include(x => x.Allocations)
                .Where(x => x.TenantId == tenantId && ids.Contains(x.MilkCollectionId))
                .OrderByDescending(x => x.SequenceNumber).ToListAsync(ct))
            .GroupBy(x => x.MilkCollectionId).ToDictionary(x => x.Key, x => x.First());
        var allocationTestIds = latestDecisions.Values.SelectMany(x => x.Allocations)
            .Select(x => x.MilkQualityTestAttemptId).Distinct().ToArray();
        var tests = allocationTestIds.Length == 0 ? new Dictionary<Guid, MilkQualityTestAttempt>()
            : await Db.MilkQualityTestAttempts.AsNoTracking().Where(x => x.TenantId == tenantId && allocationTestIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
        var latestCollectionDate = collections.Max(x => x.CollectionDate);
        var policies = await Db.TenantQualityConfigurations.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.EffectiveFrom <= latestCollectionDate)
            .OrderBy(x => x.EffectiveFrom).ThenBy(x => x.VersionNumber).ToListAsync(ct);
        var result = new Dictionary<Guid, QualitySettlementState>(collections.Count);
        foreach (var collection in collections)
        {
            var testingRequired = policies.Where(x => x.EffectiveFrom <= collection.CollectionDate)
                .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.VersionNumber)
                .Select(x => (bool?)x.QualityTestingRequired).FirstOrDefault() ?? false;
            latestDecisions.TryGetValue(collection.Id, out var decision);
            var acceptedQuantity = decision?.AcceptedQuantityLitres ?? collection.QuantityLitres;
            var rejectedQuantity = decision?.RejectedQuantityLitres ?? 0m;
            var heldQuantity = decision?.HeldQuantityLitres ?? 0m;
            var reconciles = decision is null || acceptedQuantity + rejectedQuantity + heldQuantity == collection.QuantityLitres;
            var payableFat = collection.FatPercentage;
            var payableSnf = collection.SNFPercentage;
            if (decision is not null && acceptedQuantity > 0)
            {
                var rows = decision.Allocations.Select(a => (Allocation: a, Test: tests.GetValueOrDefault(a.MilkQualityTestAttemptId))).ToArray();
                if (rows.Any(x => x.Test is null || !x.Test.FatPercentage.HasValue || !x.Test.SNFPercentage.HasValue)
                    || rows.Sum(x => x.Allocation.AcceptedQuantityLitres) != acceptedQuantity)
                    throw new OperationalOperationException("Quality allocations are incomplete or no longer reconcile; settlement is blocked until reviewed.");
                payableFat = rows.Sum(x => x.Allocation.AcceptedQuantityLitres * x.Test!.FatPercentage!.Value) / acceptedQuantity;
                payableSnf = rows.Sum(x => x.Allocation.AcceptedQuantityLitres * x.Test!.SNFPercentage!.Value) / acceptedQuantity;
            }
            result[collection.Id] = new QualitySettlementState(testingRequired, decision, acceptedQuantity,
                rejectedQuantity, heldQuantity, payableFat, payableSnf,
                decision is not null && acceptedQuantity == 0 && heldQuantity == 0 && rejectedQuantity == collection.QuantityLitres,
                reconciles);
        }
        return result;
    }

    private static bool IsSettleable(MilkCollection x, QualitySettlementState quality) => !quality.FullyRejected
        && quality.Reconciles
        && (!quality.TestingRequired || quality.Decision is not null)
        && (quality.Decision is null || quality.HeldQuantity == 0)
        && x.PricingStatus == MilkPricingStatus.Priced
        && x.CollectionStatus != MilkCollectionStatus.RequiresReview && x.SyncStatus != MilkCollectionSyncStatus.Conflict
        && x.RatePerLitre.HasValue && x.TotalAmount.HasValue;

    private static List<FarmerSettlementBlocker> ToBlockers(IEnumerable<MilkCollection> collections,
        IReadOnlyDictionary<Guid, QualitySettlementState> qualityStates) => collections
        .Where(x => !qualityStates[x.Id].FullyRejected &&
            (x.PricingStatus != MilkPricingStatus.Priced || x.CollectionStatus == MilkCollectionStatus.RequiresReview
             || x.SyncStatus == MilkCollectionSyncStatus.Conflict || !x.RatePerLitre.HasValue || !x.TotalAmount.HasValue
             || qualityStates[x.Id].TestingRequired && qualityStates[x.Id].Decision is null
             || qualityStates[x.Id].HeldQuantity > 0 || !qualityStates[x.Id].Reconciles))
        .Select(x =>
        {
            var quality = qualityStates[x.Id];
            return new FarmerSettlementBlocker(x.Id, x.CollectionDate, x.PricingStatus, x.CollectionStatus, x.SyncStatus,
                string.Join(" ", new[]
                {
                    x.PricingStatus != MilkPricingStatus.Priced ? "Pricing is pending." : null,
                    x.CollectionStatus == MilkCollectionStatus.RequiresReview ? "Collection requires review." : null,
                    x.SyncStatus == MilkCollectionSyncStatus.Conflict ? "Offline synchronization conflict." : null,
                    !x.RatePerLitre.HasValue || !x.TotalAmount.HasValue ? "Rate or amount is missing." : null,
                    quality.TestingRequired && quality.Decision is null ? "Required quality test and approved decision are missing." : null,
                    quality.HeldQuantity > 0 ? $"{quality.HeldQuantity:0.000} L is on quality hold." : null,
                    !quality.Reconciles ? "Saved quality quantities no longer reconcile to the corrected collection amount." : null,
                    x.ReviewReasons
                }.Where(s => !string.IsNullOrWhiteSpace(s))));
        }).ToList();

    private async Task<Guid?> GetLatestQualityLedgerEntryIdAsync(Guid tenantId, MilkCollection collection,
        Guid? decisionId, CancellationToken ct) =>
        await Db.FarmerLedgerEntries.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == collection.FarmerId
                && ((x.SourceType == FarmerLedgerSourceType.MilkCollection && x.SourceId == collection.Id)
                    || (decisionId.HasValue && x.SourceType == FarmerLedgerSourceType.MilkQualityDecision && x.SourceId == decisionId.Value)
                    || (decisionId.HasValue && x.SourceType == FarmerLedgerSourceType.MilkQualityPricing
                        && (x.SourceId == decisionId.Value || Db.MilkQualityPriceSegments.Any(s => s.TenantId == tenantId
                            && s.Id == x.SourceId && s.MilkQualityDecisionId == decisionId.Value)))))
            .OrderByDescending(x => x.PostedAtUtc).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);

    private sealed record QualitySettlementState(bool TestingRequired, MilkQualityDecision? Decision,
        decimal PayableQuantity, decimal RejectedQuantity, decimal HeldQuantity, decimal PayableFat,
        decimal PayableSnf, bool FullyRejected, bool Reconciles);

    private static void ValidateMoney(decimal amount, string label)
    {
        if (amount <= 0 || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new OperationalOperationException($"{label} amount must be positive and have no more than two decimal places.");
    }

    private static void CheckRowVersion(string? encoded, byte[] actual, string message)
    {
        if (string.IsNullOrWhiteSpace(encoded)) throw new OperationalOperationException(message);
        byte[] expected;
        try { expected = Convert.FromBase64String(encoded); }
        catch (FormatException) { throw new OperationalOperationException(message); }
        if (!CryptographicOperations.FixedTimeEquals(expected, actual)) throw new OperationalOperationException(message);
    }

    private static FarmerPaymentDetails ToPaymentDetails(FarmerPayment x) => new(x.Id, x.SettlementId, x.PaymentDate,
        x.Amount, x.PaymentMethod, x.ReferenceNumber, x.Remarks, x.Status, x.ReversedAmount, x.Amount - x.ReversedAmount,
        x.RecordedBy, x.CreatedAtUtc, Convert.ToBase64String(x.RowVersion));

    private static FarmerPaymentAdjustmentDetails ToAdjustmentDetails(FarmerPaymentAdjustment x) => new(x.Id, x.FarmerPaymentId,
        x.FarmerId, x.Amount, x.Reason, x.Status, x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc,
        x.ReviewNotes, Convert.ToBase64String(x.RowVersion));

    private static FarmerSettlementAddendumDetails ToAddendumDetails(FarmerSettlementAddendum x) => new(x.Id, x.SettlementId,
        x.FarmerId, x.MilkCollectionId, x.FarmerLedgerEntryId, x.CollectionDate, x.MilkType, x.QuantityLitres,
        x.FatPercentage, x.SNFPercentage, x.RatePerLitre, x.Amount, x.Reason, x.Status, x.RequestedBy,
        x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc, x.ReviewNotes, Convert.ToBase64String(x.RowVersion));

    private static FarmerAdvanceRecoveryDetails ToAdvanceRecoveryDetails(FarmerAdvanceRecovery x) => new(x.Id,
        x.FarmerAdvanceId, x.FarmerSettlementId, x.RecoveryDate, x.Amount, x.Source, x.SourceReferenceId,
        x.ReversalOfRecoveryId, x.PaymentMethod, x.TransactionReference, x.Remarks, x.PostedAtUtc, x.CreatedBy);

    private static FarmerSettlementReversalDetails ToSettlementReversalDetails(FarmerSettlementReversal x) => new(x.Id,
        x.SettlementId, x.FarmerId, x.Reason, x.Status, x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy,
        x.ReviewedAtUtc, x.ReviewNotes, Convert.ToBase64String(x.RowVersion));

    private static void ValidateAddendumReplay(FarmerSettlementAddendum existing, Guid collectionId, string reason)
    {
        if (existing.MilkCollectionId != collectionId || existing.Reason != reason)
            throw new OperationalOperationException("This addendum request key was already used with different details.");
    }
}
