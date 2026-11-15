using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Analytics;

public sealed class FarmerPortalQueryService(ApplicationDbContext db, IFarmerPortalAuthenticationService authentication,
    IFarmerPortalSlipRenderer slipRenderer, IFarmerPortalSlipStorage slipStorage) : IFarmerPortalQueryService
{
    public async Task<FarmerPortalMe> GetMeAsync(Guid sessionId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, false, ct);
        var account = await db.FarmerPortalAccounts.AsNoTracking().SingleAsync(x => x.Id == context.PortalAccountId, ct);
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == context.IdentityUserId, ct);
        var memberships = await authentication.GetMembershipsAsync(sessionId, ct);
        var selected = memberships.SingleOrDefault(x => x.Id == context.MembershipId);
        return new FarmerPortalMe(account.Id, user.FullName, MaskMobile(account.MobileNumber), account.PreferredCulture,
            memberships, context.MembershipId, selected?.DairyName, selected?.FarmerCode);
    }

    public async Task<FarmerPortalProfile> GetProfileAsync(Guid sessionId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var account = await db.FarmerPortalAccounts.AsNoTracking().SingleAsync(x => x.Id == context.PortalAccountId, ct);
        var farmer = await db.Farmers.AsNoTracking().SingleAsync(x => x.Id == context.FarmerId && x.TenantId == context.TenantId, ct);
        var dairyNames = await authentication.GetMembershipsAsync(sessionId, ct);
        var bank = await db.BeneficiaryBankAccounts.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.BeneficiaryType == BankBeneficiaryType.Farmer && x.BeneficiaryId == farmer.Id
                && x.IsPrimary && x.IsActive)
            .Select(x => new { x.AccountNumberLast4, x.BankName }).FirstOrDefaultAsync(ct);
        return new FarmerPortalProfile(farmer.FullName, farmer.FarmerCode, MaskMobile(account.MobileNumber), farmer.Address,
            farmer.Village, farmer.District, farmer.State, farmer.Pincode,
            dairyNames.Select(x => x.DairyName).ToArray(), bank is null ? null : $"•••• {bank.AccountNumberLast4}",
            bank?.BankName, account.PreferredCulture, account.MobileVerifiedAtUtc);
    }

    public async Task<FarmerPortalDashboardSummary> GetDashboardAsync(Guid sessionId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var tenantId = context.TenantId!.Value; var farmerId = context.FarmerId!.Value;
        var farmer = await db.Farmers.AsNoTracking().SingleAsync(x => x.Id == farmerId && x.TenantId == tenantId, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, ct);
        var zoneId = await db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).FirstOrDefaultAsync(ct);
        var today = TenantToday(zoneId);
        var cycle = FarmerSettlementCycleCalculator.Calculate(today);
        var collections = await db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && x.CollectionDate >= cycle.StartDate && x.CollectionDate <= cycle.EndDate)
            .OrderByDescending(x => x.CollectionDate).ThenByDescending(x => x.CollectionTimeUtc).ToListAsync(ct);
        var collectionIds = collections.Select(x => x.Id).ToArray();
        var decisions = await LatestDecisionsAsync(tenantId, collectionIds, ct);
        var qualityFlags = await LoadQualityTestingFlagsAsync(tenantId, collections.Select(x => x.CollectionDate), ct);
        var finalizedRanges = await db.FarmerSettlements.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && x.IsCurrent && x.Status == FarmerSettlementStatus.Finalized
                && x.CycleStartDate <= cycle.EndDate && x.CycleEndDate >= cycle.StartDate)
            .Select(x => new { x.CycleStartDate, x.CycleEndDate }).ToListAsync(ct);
        decimal accepted = 0, pendingQuality = 0, held = 0, rejected = 0, estimate = 0;
        foreach (var collection in collections)
        {
            var testingRequired = qualityFlags.GetValueOrDefault(collection.CollectionDate);
            if (decisions.TryGetValue(collection.Id, out var decision))
            {
                accepted += decision.AcceptedQuantityLitres; held += decision.HeldQuantityLitres; rejected += decision.RejectedQuantityLitres;
            }
            else if (testingRequired) pendingQuality += collection.QuantityLitres;
            else accepted += collection.QuantityLitres;

            var alreadyFinalized = finalizedRanges.Any(x => x.CycleStartDate <= collection.CollectionDate
                && x.CycleEndDate >= collection.CollectionDate);
            var unsettledAndEligible = !alreadyFinalized && collection.PricingStatus == MilkPricingStatus.Priced
                && collection.CollectionStatus is MilkCollectionStatus.Recorded or MilkCollectionStatus.Corrected
                && collection.SyncStatus == MilkCollectionSyncStatus.ServerRecorded
                && (!testingRequired || decisions.ContainsKey(collection.Id));
            if (unsettledAndEligible) estimate += collection.TotalAmount ?? 0m;
        }

        var recent = await BuildCollectionItemsAsync(tenantId, farmerId, collections.Take(10).ToList(), decisions, ct, qualityFlags);
        var finalized = await GetSettlementRowsAsync(tenantId, farmerId, cycle.StartDate, cycle.EndDate, ct);
        var finalizedTotal = finalized.Where(x => x.Status == FarmerSettlementStatus.Finalized).Sum(x => x.NetPayable);
        var paidTotal = finalized.Where(x => x.Status == FarmerSettlementStatus.Finalized).Sum(x => x.ConfirmedPaid);
        var pendingTotal = finalized.Where(x => x.Status == FarmerSettlementStatus.Finalized).Sum(x => x.PendingBankPayment);
        var advanceBalance = await GetAdvanceBalanceAsync(tenantId, farmerId, ct);
        var credit = await FarmerCreditAccounting.GetOutstandingInvoicesAsync(db, tenantId, farmerId, ct);
        var notifications = await GetRecentNotificationsAsync(context, ct);
        return new FarmerPortalDashboardSummary(tenant.DairyName, farmer.FarmerCode, farmer.FullName,
            cycle.StartDate, cycle.EndDate, collections.Sum(x => x.QuantityLitres), accepted, pendingQuality,
            held, rejected, collections.Count(x => x.PricingStatus == MilkPricingStatus.PendingPricing),
            estimate, finalizedTotal, paidTotal, pendingTotal, Math.Max(0m, finalizedTotal - paidTotal - pendingTotal),
            advanceBalance.OutstandingAmount, credit.Sum(x => x.Outstanding), recent, notifications, DateTimeOffset.UtcNow);
    }

    public async Task<FarmerPortalPage<FarmerPortalCollectionItem>> GetCollectionsAsync(Guid sessionId,
        FarmerPortalCollectionPageRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        if (request.From.HasValue && request.To.HasValue && request.From > request.To) throw new ArgumentException("Start date must be before end date.");
        var page = Math.Max(1, request.Page); var size = Math.Clamp(request.PageSize, 1, 100);
        var query = db.MilkCollections.AsNoTracking().Where(x => x.TenantId == context.TenantId && x.FarmerId == context.FarmerId);
        if (request.From is DateOnly from) query = query.Where(x => x.CollectionDate >= from);
        if (request.To is DateOnly to) query = query.Where(x => x.CollectionDate <= to);
        if (request.MilkType is MilkType type) query = query.Where(x => x.MilkType == type);
        if (request.Status is MilkCollectionStatus status) query = query.Where(x => x.CollectionStatus == status);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.CollectionDate).ThenByDescending(x => x.CollectionTimeUtc)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var decisions = await LatestDecisionsAsync(context.TenantId!.Value, rows.Select(x => x.Id).ToArray(), ct);
        var qualityFlags = await LoadQualityTestingFlagsAsync(context.TenantId.Value, rows.Select(x => x.CollectionDate), ct);
        var items = await BuildCollectionItemsAsync(context.TenantId.Value, context.FarmerId!.Value, rows, decisions, ct, qualityFlags);
        return new FarmerPortalPage<FarmerPortalCollectionItem>(items, page, size, total);
    }

    public async Task<FarmerPortalCollectionDetails?> GetCollectionAsync(Guid sessionId, Guid collectionId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var collection = await db.MilkCollections.AsNoTracking().SingleOrDefaultAsync(x => x.Id == collectionId
            && x.TenantId == context.TenantId && x.FarmerId == context.FarmerId, ct);
        if (collection is null) return null;
        var qualityFlags = await LoadQualityTestingFlagsAsync(context.TenantId!.Value, [collection.CollectionDate], ct);
        var qualityRequired = qualityFlags.GetValueOrDefault(collection.CollectionDate);
        var sampleIds = await db.MilkQualitySamples.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.MilkCollectionId == collectionId).Select(x => x.Id).ToArrayAsync(ct);
        var attempts = sampleIds.Length == 0 ? [] : await db.MilkQualityTestAttempts.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && sampleIds.Contains(x.MilkQualitySampleId)).OrderBy(x => x.AttemptNumber)
            .Select(x => new FarmerPortalQualityAttempt(x.AttemptNumber, x.AssessmentStatus, x.FatPercentage, x.SNFPercentage, x.TestedAtUtc)).ToListAsync(ct);
        var history = await db.MilkQualityDecisions.AsNoTracking().Where(x => x.TenantId == context.TenantId && x.MilkCollectionId == collectionId)
            .OrderBy(x => x.SequenceNumber).Select(x => new FarmerPortalQualityHistory(x.Status, x.AcceptedQuantityLitres,
                x.RejectedQuantityLitres, x.HeldQuantityLitres, x.RequiredReason, x.DecidedAtUtc)).ToListAsync(ct);
        var corrections = await db.MilkCollectionCorrections.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.MilkCollectionId == collectionId).OrderBy(x => x.RequestedAtUtc)
            .Select(x => new FarmerPortalCorrectionHistory(x.Status, x.Reason, x.RequestedAtUtc, x.ReviewedAtUtc)).ToListAsync(ct);
        var decisions = await LatestDecisionsAsync(context.TenantId.Value, [collectionId], ct);
        var item = (await BuildCollectionItemsAsync(context.TenantId.Value, context.FarmerId!.Value, [collection], decisions, ct, qualityFlags)).Single();
        return new FarmerPortalCollectionDetails(item, qualityRequired, attempts, history, corrections);
    }

    public async Task<FarmerPortalPage<FarmerPortalSettlementListItem>> GetSettlementsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var rows = await GetSettlementRowsAsync(context.TenantId!.Value, context.FarmerId!.Value, null, null, ct);
        var currentPage = Math.Max(1, page); var size = Math.Clamp(pageSize, 1, 100);
        return new FarmerPortalPage<FarmerPortalSettlementListItem>(rows.Skip((currentPage - 1) * size).Take(size).ToArray(),
            currentPage, size, rows.Count);
    }

    public async Task<FarmerPortalSettlementDetails?> GetSettlementAsync(Guid sessionId, Guid settlementId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var settlement = await db.FarmerSettlements.AsNoTracking().SingleOrDefaultAsync(x => x.Id == settlementId
            && x.TenantId == context.TenantId && x.FarmerId == context.FarmerId && x.IsCurrent, ct);
        if (settlement is null) return null;
        var summary = (await GetSettlementRowsAsync(context.TenantId!.Value, context.FarmerId!.Value,
            settlement.CycleStartDate, settlement.CycleEndDate, ct)).SingleOrDefault(x => x.Id == settlement.Id);
        if (summary is null) return null;
        var lines = await db.FarmerSettlementLines.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.SettlementId == settlementId && x.FarmerId == context.FarmerId)
            .OrderBy(x => x.CollectionDate).ThenBy(x => x.ShiftType)
            .Select(x => new FarmerPortalSettlementLine(x.MilkCollectionId, x.CollectionDate, x.ShiftType,
                x.MilkType, x.QuantityLitres, x.FatPercentage, x.SNFPercentage, x.RatePerLitre, x.Amount,
                x.RejectedQuantityLitres, x.HeldQuantityLitres)).ToListAsync(ct);
        var payments = await GetPaymentsForSettlementAsync(context, settlementId, ct);
        return new FarmerPortalSettlementDetails(summary, lines, payments, settlement.FinalizedAtUtc);
    }

    public async Task<FarmerPortalSettlementSlipDownload?> GetSettlementSlipAsync(Guid sessionId, Guid settlementId, string culture, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var detail = await GetSettlementAsync(sessionId, settlementId, ct);
        if (detail is null || detail.Settlement.Status != FarmerSettlementStatus.Finalized) return null;
        culture = AllowedCulture(culture);
        var artifact = await db.FarmerSettlementSlipArtifacts.SingleOrDefaultAsync(x => x.TenantId == context.TenantId
            && x.FarmerId == context.FarmerId && x.SettlementId == settlementId && x.Culture == culture, ct);
        if (artifact is not null)
        {
            var stored = await slipStorage.ReadAsync(artifact.StorageKey, ct);
            if (stored is not null && Convert.ToHexString(SHA256.HashData(stored)) == artifact.Sha256)
                return new FarmerPortalSettlementSlipDownload($"settlement-{settlementId:N}.pdf", "application/pdf", stored);
        }
        var settlement = await BuildModuleSettlementDetailsAsync(context, detail, ct);
        var dairyName = await db.Tenants.AsNoTracking().Where(x => x.Id == context.TenantId).Select(x => x.DairyName).SingleAsync(ct);
        var farmerCode = await db.Farmers.AsNoTracking().Where(x => x.Id == context.FarmerId && x.TenantId == context.TenantId)
            .Select(x => x.FarmerCode).SingleAsync(ct);
        var bytes = slipRenderer.Render(settlement, dairyName, farmerCode,
            detail.Settlement.ConfirmedPaid, detail.Settlement.PendingBankPayment, detail.Settlement.Outstanding,
            DateTimeOffset.UtcNow, culture);
        var artifactId = Guid.NewGuid();
        var storageKey = await slipStorage.StoreAsync(context.TenantId!.Value, artifactId, bytes, ct);
        var version = (await db.FarmerSettlementSlipArtifacts.Where(x => x.TenantId == context.TenantId
                && x.SettlementId == settlementId && x.Culture == culture).Select(x => (int?)x.Version).MaxAsync(ct) ?? 0) + 1;
        db.FarmerSettlementSlipArtifacts.Add(new FarmerSettlementSlipArtifact { Id = artifactId, TenantId = context.TenantId.Value,
            FarmerId = context.FarmerId!.Value, SettlementId = settlementId, Version = version, Culture = culture,
            StorageKey = storageKey, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), GeneratedAtUtc = DateTimeOffset.UtcNow,
            GeneratedBy = context.IdentityUserId });
        await db.SaveChangesAsync(ct);
        return new FarmerPortalSettlementSlipDownload($"settlement-{settlementId:N}.pdf", "application/pdf", bytes);
    }

    public async Task<FarmerPortalPage<FarmerPortalPaymentItem>> GetPaymentsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var payments = await GetAllPortalPaymentsAsync(context, ct);
        var p = Math.Max(1, page); var s = Math.Clamp(pageSize, 1, 100);
        return new FarmerPortalPage<FarmerPortalPaymentItem>(payments.Skip((p - 1) * s).Take(s).ToArray(), p, s, payments.Count);
    }

    public async Task<FarmerPortalPage<FarmerPortalAdvanceItem>> GetAdvancesAsync(Guid sessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var advances = await db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == context.TenantId && x.FarmerId == context.FarmerId)
            .OrderByDescending(x => x.RequestDate).ToListAsync(ct);
        var ids = advances.Select(x => x.Id).ToArray();
        var disbursement = await db.FarmerAdvanceDisbursements.AsNoTracking().Where(x => x.TenantId == context.TenantId && ids.Contains(x.FarmerAdvanceId))
            .GroupBy(x => x.FarmerAdvanceId).Select(g => new { Id = g.Key, Total = g.Sum(y => y.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Total, ct);
        var recoveryRows = await db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == context.TenantId && ids.Contains(x.FarmerAdvanceId)).ToListAsync(ct);
        var rows = advances.Select(x =>
        {
            var recovered = recoveryRows.Where(r => r.FarmerAdvanceId == x.Id).Sum(r => r.Source == FarmerAdvanceRecoverySource.Reversal ? -r.Amount : r.Amount);
            var paidOut = disbursement.GetValueOrDefault(x.Id);
            return new FarmerPortalAdvanceItem(x.Id, x.AdvanceNumber, x.AdvanceTypeName ?? x.AdvanceTypeCode, x.RequestDate,
                x.ApprovedAmount ?? 0m, paidOut, recovered, Math.Max(0m, paidOut - recovered), x.Status);
        }).ToList();
        var p = Math.Max(1, page); var s = Math.Clamp(pageSize, 1, 100);
        return new FarmerPortalPage<FarmerPortalAdvanceItem>(rows.Skip((p - 1) * s).Take(s).ToArray(), p, s, rows.Count);
    }

    public async Task<FarmerPortalCreditDetails> GetFeedCreditAsync(Guid sessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var outstandingInvoices = await FarmerCreditAccounting.GetOutstandingInvoicesAsync(db, context.TenantId!.Value, context.FarmerId!.Value, ct);
        var sales = await db.InventorySales.AsNoTracking().Where(x => x.TenantId == context.TenantId && x.FarmerId == context.FarmerId
            && x.Status == InventoryDocumentStatus.Posted).OrderBy(x => x.SaleDate).ThenBy(x => x.InvoiceNumber).ToListAsync(ct);
        var transactions = await db.FarmerCreditTransactions.AsNoTracking().Where(x => x.TenantId == context.TenantId
            && x.FarmerId == context.FarmerId).OrderByDescending(x => x.TransactionDate).ThenByDescending(x => x.PostedAtUtc).Take(200).ToListAsync(ct);
        var originalCredits = transactions.Where(x => x.Type == FarmerCreditTransactionType.CreditSale && x.InvoiceSaleId.HasValue)
            .GroupBy(x => x.InvoiceSaleId!.Value).ToDictionary(x => x.Key, x => x.Sum(t => t.DebitAmount - t.CreditAmount));
        var outstandingMap = outstandingInvoices.ToDictionary(x => x.SaleId, x => x.Outstanding);
        var invoiceRows = sales.Select(x => new FarmerPortalCreditItem(x.Id, x.InvoiceNumber, x.SaleDate,
            Math.Max(0m, originalCredits.GetValueOrDefault(x.Id)), outstandingMap.GetValueOrDefault(x.Id))).ToArray();
        var recoveryRows = await db.FarmerCreditRecoveries.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.FarmerId == context.FarmerId).OrderByDescending(x => x.RecoveryDate).Take(200).ToListAsync(ct);
        var recoveryIds = recoveryRows.Select(x => x.Id).ToArray();
        var allocations = await db.FarmerCreditRecoveryAllocations.AsNoTracking().Where(x => x.TenantId == context.TenantId
            && recoveryIds.Contains(x.RecoveryId)).ToListAsync(ct);
        var invoiceNames = sales.ToDictionary(x => x.Id, x => x);
        var recoveries = recoveryRows.Select(r => new FarmerCreditRecoveryDetails(r.Id, r.FarmerSettlementId, r.Amount,
            allocations.Where(a => a.RecoveryId == r.Id).Select(a =>
            {
                var sale = invoiceNames.GetValueOrDefault(a.InvoiceSaleId);
                return new FarmerCreditRecoveryPreview(a.InvoiceSaleId, sale?.InvoiceNumber ?? "Invoice", sale?.SaleDate ?? r.RecoveryDate,
                    a.Amount, a.Amount, 0m);
            }).ToArray(), r.Type)).ToArray();
        var p = Math.Max(1, page); var s = Math.Clamp(pageSize, 1, 100);
        var tx = transactions.Select(x => new FarmerCreditTransactionDetails(x.Id, x.InvoiceSaleId, x.Type,
            x.TransactionDate, x.DebitAmount, x.CreditAmount, x.PostedAtUtc)).ToArray();
        return new FarmerPortalCreditDetails(outstandingInvoices.Sum(x => x.Outstanding),
            invoiceRows.Skip((p - 1) * s).Take(s).ToArray(), tx, recoveries);
    }

    private async Task<List<FarmerPortalSettlementListItem>> GetSettlementRowsAsync(Guid tenantId, Guid farmerId,
        DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var query = db.FarmerSettlements.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId && x.IsCurrent);
        if (from is DateOnly start && to is DateOnly end) query = query.Where(x => x.CycleStartDate == start && x.CycleEndDate == end);
        var settlements = await query.OrderByDescending(x => x.CycleStartDate).ToListAsync(ct);
        if (settlements.Count == 0) return [];
        var ids = settlements.Select(x => x.Id).ToArray();
        var paid = await db.FarmerPayments.AsNoTracking().Where(x => x.TenantId == tenantId && ids.Contains(x.SettlementId))
            .GroupBy(x => x.SettlementId).Select(g => new { Id = g.Key, Total = g.Sum(y => y.Amount - y.ReversedAmount) }).ToDictionaryAsync(x => x.Id, x => x.Total, ct);
        var addenda = await db.FarmerSettlementAddenda.AsNoTracking().Where(x => x.TenantId == tenantId && ids.Contains(x.SettlementId)
                && x.Status == FarmerSettlementAddendumStatus.Approved).GroupBy(x => x.SettlementId)
            .Select(g => new { Id = g.Key, Total = g.Sum(y => y.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Total, ct);
        var pending = await db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.SourceType == BankPaymentSourceType.FarmerSettlement && x.FarmerSettlementId.HasValue
                && ids.Contains(x.FarmerSettlementId.Value) && x.ReservationStatus == BankPaymentReservationStatus.Active
                && x.Status != BankPaymentItemStatus.Succeeded && x.Status != BankPaymentItemStatus.Failed
                && x.Status != BankPaymentItemStatus.Returned && x.Status != BankPaymentItemStatus.Cancelled)
            .GroupBy(x => x.FarmerSettlementId!.Value).Select(g => new { Id = g.Key, Total = g.Sum(y => y.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Total, ct);
        return settlements.Select(x =>
        {
            var payable = x.TotalMilkAmount + addenda.GetValueOrDefault(x.Id) - x.AdvanceRecoveryAmount - x.FarmerCreditRecoveryAmount;
            var confirmed = paid.GetValueOrDefault(x.Id);
            var waiting = pending.GetValueOrDefault(x.Id);
            var outstanding = x.Status == FarmerSettlementStatus.Reversed ? 0m : Math.Max(0m, payable - confirmed - waiting);
            return new FarmerPortalSettlementListItem(x.Id, x.CycleStartDate, x.CycleEndDate, x.Status,
                x.TotalMilkAmount, x.AdvanceRecoveryAmount, x.FarmerCreditRecoveryAmount,
                addenda.GetValueOrDefault(x.Id), payable, confirmed, waiting, outstanding);
        }).ToList();
    }

    private async Task<List<FarmerPortalPaymentItem>> GetPaymentsForSettlementAsync(FarmerPortalContextDetails context, Guid settlementId, CancellationToken ct)
    {
        var records = await db.FarmerPayments.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.FarmerId == context.FarmerId && x.SettlementId == settlementId).ToListAsync(ct);
        return records.Select(x => new FarmerPortalPaymentItem(x.Id, x.SettlementId, x.PaymentDate, x.Amount,
            x.ReversedAmount, x.Amount - x.ReversedAmount, x.PaymentMethod, x.Status, x.ReferenceNumber, x.CreatedAtUtc, true)).ToList();
    }

    private async Task<List<FarmerPortalPaymentItem>> GetAllPortalPaymentsAsync(FarmerPortalContextDetails context, CancellationToken ct)
    {
        var rows = await db.FarmerPayments.AsNoTracking().Where(x => x.TenantId == context.TenantId && x.FarmerId == context.FarmerId)
            .OrderByDescending(x => x.PaymentDate).ThenByDescending(x => x.CreatedAtUtc).Take(1000).ToListAsync(ct);
        var payments = rows.Select(x => new FarmerPortalPaymentItem(x.Id, x.SettlementId, x.PaymentDate, x.Amount,
            x.ReversedAmount, x.Amount - x.ReversedAmount, x.PaymentMethod, x.Status, x.ReferenceNumber, x.CreatedAtUtc, true)).ToList();
        var pending = await db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.SourceType == BankPaymentSourceType.FarmerSettlement && x.BeneficiaryType == BankBeneficiaryType.Farmer
                && x.BeneficiaryId == context.FarmerId && x.ReservationStatus == BankPaymentReservationStatus.Active
                && x.Status != BankPaymentItemStatus.Succeeded && x.Status != BankPaymentItemStatus.Failed
                && x.Status != BankPaymentItemStatus.Returned && x.Status != BankPaymentItemStatus.Cancelled)
            .Join(db.BankPaymentBatches.AsNoTracking(), x => new { x.BatchId, x.TenantId }, b => new { BatchId = b.Id, b.TenantId },
                (x, b) => new { x, b }).OrderByDescending(x => x.x.CreatedAtUtc).Take(1000).ToListAsync(ct);
        payments.AddRange(pending.Select(x => new FarmerPortalPaymentItem(x.x.Id, x.x.FarmerSettlementId, x.b.BatchDate,
            x.x.Amount, 0m, x.x.Amount, FarmerPaymentMethod.BankTransfer, FarmerPaymentStatus.Recorded,
            x.x.PaymentReference, x.x.CreatedAtUtc, false)));
        return payments.OrderByDescending(x => x.PaymentDate).ThenByDescending(x => x.CreatedAtUtc).ToList();
    }

    private async Task<FarmerAdvanceBalance> GetAdvanceBalanceAsync(Guid tenantId, Guid farmerId, CancellationToken ct)
    {
        var farmer = await db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == farmerId)
            .Select(x => new { x.Id, x.FarmerCode, x.FullName }).SingleAsync(ct);
        var ids = await db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId)
            .Select(x => x.Id).ToArrayAsync(ct);
        var disbursed = ids.Length == 0 ? 0m : await db.FarmerAdvanceDisbursements.AsNoTracking().Where(x => x.TenantId == tenantId && ids.Contains(x.FarmerAdvanceId)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var recovered = ids.Length == 0 ? 0m : await db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId && ids.Contains(x.FarmerAdvanceId))
            .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -(decimal?)x.Amount : (decimal?)x.Amount, ct) ?? 0m;
        var active = await db.FarmerAdvances.CountAsync(x => x.TenantId == tenantId && x.FarmerId == farmerId
            && (x.Status == FarmerAdvanceStatus.Disbursed || x.Status == FarmerAdvanceStatus.PartiallyDisbursed || x.Status == FarmerAdvanceStatus.PartiallyRecovered), ct);
        return new FarmerAdvanceBalance(farmer.Id, farmer.FarmerCode, farmer.FullName, disbursed, recovered,
            Math.Max(0m, disbursed - recovered), active, DateTimeOffset.UtcNow);
    }

    private async Task<List<FarmerPortalCollectionItem>> BuildCollectionItemsAsync(Guid tenantId, Guid farmerId,
        List<MilkCollection> collections, Dictionary<Guid, MilkQualityDecision> decisions, CancellationToken ct,
        IReadOnlyDictionary<DateOnly, bool>? qualityFlags = null)
    {
        qualityFlags ??= await LoadQualityTestingFlagsAsync(tenantId, collections.Select(x => x.CollectionDate), ct);
        var collectorIds = collections.Where(x => x.CollectorId.HasValue).Select(x => x.CollectorId!.Value).Distinct().ToArray();
        var collectors = collectorIds.Length == 0 ? new Dictionary<Guid, string>() : await db.Collectors.AsNoTracking()
            .Where(x => x.TenantId == tenantId && collectorIds.Contains(x.Id)).Select(x => new { x.Id, x.FullName })
            .ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        var result = new List<FarmerPortalCollectionItem>();
        foreach (var x in collections)
        {
            var qualityRequired = qualityFlags.GetValueOrDefault(x.CollectionDate);
            var accepted = decisions.TryGetValue(x.Id, out var decision) ? decision.AcceptedQuantityLitres : qualityRequired ? 0m : x.QuantityLitres;
            var rejected = decision?.RejectedQuantityLitres ?? 0m; var held = decision?.HeldQuantityLitres ?? (qualityRequired && decision is null ? x.QuantityLitres : 0m);
            result.Add(new FarmerPortalCollectionItem(x.Id, x.CollectionDate, x.ShiftType, x.MilkType, x.QuantityLitres,
                x.FatPercentage, x.SNFPercentage, x.RatePerLitre, x.TotalAmount, x.PricingStatus, x.CollectionStatus,
                accepted, rejected, held, x.CollectorId is Guid collector && collectors.TryGetValue(collector, out var name) ? name : null,
                x.CreatedAtUtc));
        }
        return result;
    }

    private async Task<Dictionary<Guid, MilkQualityDecision>> LatestDecisionsAsync(Guid tenantId, Guid[] collectionIds, CancellationToken ct)
    {
        if (collectionIds.Length == 0) return [];
        var rows = await db.MilkQualityDecisions.AsNoTracking().Where(x => x.TenantId == tenantId && collectionIds.Contains(x.MilkCollectionId))
            .OrderByDescending(x => x.SequenceNumber).ThenByDescending(x => x.DecidedAtUtc).ToListAsync(ct);
        return rows.GroupBy(x => x.MilkCollectionId).ToDictionary(x => x.Key, x => x.First());
    }

    private async Task<bool> IsQualityTestingRequiredAsync(Guid tenantId, DateOnly date, CancellationToken ct)
        => await db.TenantQualityConfigurations.AsNoTracking().Where(x => x.TenantId == tenantId && x.EffectiveFrom <= date)
            .OrderByDescending(x => x.EffectiveFrom).Select(x => (bool?)x.QualityTestingRequired).FirstOrDefaultAsync(ct) ?? false;

    private async Task<Dictionary<DateOnly, bool>> LoadQualityTestingFlagsAsync(Guid tenantId,
        IEnumerable<DateOnly> collectionDates, CancellationToken ct)
    {
        var dates = collectionDates.Distinct().Order().ToArray();
        if (dates.Length == 0) return [];
        var maxDate = dates[dates.Length - 1];
        var configurations = await db.TenantQualityConfigurations.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.EffectiveFrom <= maxDate)
            .OrderBy(x => x.EffectiveFrom).Select(x => new { x.EffectiveFrom, x.QualityTestingRequired }).ToListAsync(ct);
        var result = new Dictionary<DateOnly, bool>();
        var configIndex = -1;
        foreach (var date in dates)
        {
            while (configIndex + 1 < configurations.Count && configurations[configIndex + 1].EffectiveFrom <= date) configIndex++;
            result[date] = configIndex >= 0 && configurations[configIndex].QualityTestingRequired;
        }
        return result;
    }

    private async Task<IReadOnlyList<FarmerPortalNotificationItem>> GetRecentNotificationsAsync(FarmerPortalContextDetails context, CancellationToken ct)
    {
        var culture = await db.FarmerPortalAccounts.AsNoTracking().Where(x => x.Id == context.PortalAccountId)
            .Select(x => x.PreferredCulture).SingleAsync(ct);
        var rows = await db.FarmerPortalNotifications.AsNoTracking().Where(x => x.TenantId == context.TenantId
                && x.FarmerId == context.FarmerId && x.PortalAccountId == context.PortalAccountId && x.MembershipId == context.MembershipId)
            .OrderByDescending(x => x.CreatedAtUtc).Take(5).ToListAsync(ct);
        return rows.Select(x => NotificationText(x, culture)).ToArray();
    }

    private async Task<FarmerSettlementDetails> BuildModuleSettlementDetailsAsync(FarmerPortalContextDetails context,
        FarmerPortalSettlementDetails detail, CancellationToken ct)
    {
        var tenantName = await db.Tenants.AsNoTracking().Where(x => x.Id == context.TenantId).Select(x => x.DairyName).SingleAsync(ct);
        var farmer = await db.Farmers.AsNoTracking().Where(x => x.Id == context.FarmerId && x.TenantId == context.TenantId).SingleAsync(ct);
        var lines = detail.Collections.Select(x => new FarmerSettlementLineDetails(x.MilkCollectionId, x.CollectionDate, x.ShiftType,
            x.MilkType, x.QuantityLitres, x.FatPercentage, x.SNFPercentage, x.RatePerLitre, x.Amount,
            null, x.QuantityLitres + x.RejectedLitres + x.HeldLitres, x.RejectedLitres, x.HeldLitres)).ToArray();
        var payments = detail.Payments.Where(x => x.IsBankConfirmed).Select(x => new FarmerPaymentDetails(x.Id, detail.Settlement.Id,
            x.PaymentDate, x.Amount, x.Method, x.Reference, null, x.Status, x.ReversedAmount, x.NetAmount,
            "farmer-portal-readonly", x.CreatedAtUtc, "")).ToArray();
        return new FarmerSettlementDetails(detail.Settlement.Id, farmer.Id, tenantName, farmer.FarmerCode, farmer.FullName,
            detail.Settlement.CycleStartDate, detail.Settlement.CycleEndDate, detail.Settlement.Status,
            detail.Settlement.GrossMilkAmount, detail.Settlement.ApprovedAddendumAmount, detail.Settlement.NetPayable,
            detail.Settlement.ConfirmedPaid, detail.Settlement.Outstanding, DateTimeOffset.UtcNow, detail.FinalizedAtUtc,
            "", lines, [], payments, [], detail.Settlement.AdvanceRecoveryAmount, null, null, false,
            detail.Settlement.FeedCreditRecoveryAmount, null, null);
    }

    internal static FarmerPortalNotificationItem NotificationText(FarmerPortalNotification n, string culture)
    {
        var isHindi = culture == "hi-IN"; var isGujarati = culture == "gu-IN";
        var title = n.Type switch
        {
            FarmerPortalNotificationType.CollectionRecorded => isHindi ? "दूध संग्रह दर्ज हुआ" : isGujarati ? "દૂધ સંગ્રહ નોંધાયો" : "Collection recorded",
            FarmerPortalNotificationType.CollectionCorrected => isHindi ? "संग्रह सुधारा गया" : isGujarati ? "સંગ્રહ સુધારાયો" : "Collection corrected",
            FarmerPortalNotificationType.QualityUpdated => isHindi ? "गुणवत्ता अपडेट हुई" : isGujarati ? "ગુણવત્તા અપડેટ થઈ" : "Quality updated",
            FarmerPortalNotificationType.SettlementFinalized => isHindi ? "निपटान अंतिम हुआ" : isGujarati ? "પતાવટ અંતિમ થઈ" : "Settlement finalized",
            FarmerPortalNotificationType.PaymentConfirmed => isHindi ? "भुगतान की पुष्टि हुई" : isGujarati ? "ચુકવણીની પુષ્ટિ થઈ" : "Payment confirmed",
            FarmerPortalNotificationType.AdvanceRecoveryPosted => isHindi ? "अग्रिम वसूली दर्ज हुई" : isGujarati ? "એડવાન્સ વસૂલાત નોંધાઈ" : "Advance recovery posted",
            FarmerPortalNotificationType.FeedCreditRecoveryPosted => isHindi ? "चारा क्रेडिट वसूली दर्ज हुई" : isGujarati ? "ચારા ક્રેડિટ વસૂલાત નોંધાઈ" : "Feed credit recovery posted",
            FarmerPortalNotificationType.LivestockHealthAlert => isHindi ? "पशु स्वास्थ्य सूचना" : isGujarati ? "પશુ આરોગ્ય સૂચના" : "Animal health reminder",
            _ => isHindi ? "सहायता अनुरोध अपडेट हुआ" : isGujarati ? "સહાય વિનંતી અપડેટ થઈ" : "Support request updated"
        };
        return new FarmerPortalNotificationItem(n.Id, n.Type, title, title, n.CreatedAtUtc, n.ReadAtUtc);
    }

    internal static DateOnly TenantToday(string? zoneId)
    {
        try
        {
            var id = string.IsNullOrWhiteSpace(zoneId) ? "Asia/Kolkata" : zoneId;
            TimeZoneInfo zone;
            try { zone = TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) when (id == "Asia/Kolkata") { zone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"); }
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        }
        catch { return DateOnly.FromDateTime(DateTime.UtcNow); }
    }

    private static string AllowedCulture(string culture) => culture is "hi-IN" or "gu-IN" ? culture : "en-IN";
    private static string MaskMobile(string number) => number.Length <= 4 ? "****" : $"******{number[^4..]}";
}
