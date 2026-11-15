using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class BankPaymentManagementService
{
    public async Task<BankPaymentBatchDetails?> GetRetryBatchForFailedItemAsync(Guid failedItemId, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsRetryFailed, ct);
        var item = await Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenant && x.RetryOfItemId == failedItemId
                && x.ReservationStatus == BankPaymentReservationStatus.Active)
            .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (item is null) return null;
        var batch = await Db.BankPaymentBatches.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == item.BatchId, ct);
        return batch is null ? null : await MapBatchAsync(batch, ct);
    }

    public async Task<BankPaymentBatchDetails> RetryFailedItemAsync(CreateBankPaymentRetryRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsRetryFailed, ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Retry idempotency key is required.");
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) { await transaction.CommitAsync(ct); return await MapBatchAsync(existing, ct); }
        var failed = await Db.BankPaymentBatchItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.FailedItemId, ct)
            ?? throw new OperationalOperationException("Failed payment attempt was not found.");
        if (failed.Status is not (BankPaymentItemStatus.Failed or BankPaymentItemStatus.Returned)
            || failed.ReservationStatus != BankPaymentReservationStatus.Released)
            throw new OperationalOperationException("Only a terminal, confirmed failed or returned attempt can be retried.");
        if (!await Db.BankPaymentReconciliations.AnyAsync(x => x.TenantId == tenant && x.BatchItemId == failed.Id
            && (x.Result == BankResponsePaymentStatus.Failed || x.Result == BankResponsePaymentStatus.Returned), ct))
            throw new OperationalOperationException("A trusted response has not confirmed this payment failure.");
        var source = await GetSourcePayableAsync(tenant, failed.SourceType, failed.SourceRecordId, ct);
        var reserved = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.SourceType == failed.SourceType
            && x.SourceRecordId == failed.SourceRecordId && x.ReservationStatus == BankPaymentReservationStatus.Active)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (failed.Amount > source.Outstanding - reserved)
            throw new OperationalOperationException("Source payable no longer has enough unreserved balance for this retry.");
        var account = await Db.BeneficiaryBankAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.BankAccountId
            && x.BeneficiaryType == failed.BeneficiaryType && x.BeneficiaryId == failed.BeneficiaryId && x.IsActive
            && (x.VerificationStatus == BankAccountVerificationStatus.FormatValidated || x.VerificationStatus == BankAccountVerificationStatus.ProviderVerified), ct)
            ?? throw new OperationalOperationException("Retry requires a currently active, format-validated bank account for the same beneficiary.");
        var batchId = Guid.NewGuid(); var businessDate = await GetTenantLocalBusinessDateAsync(tenant, ct);
        var batch = new BankPaymentBatch { Id = batchId, TenantId = tenant,
            BatchNumber = $"BP-{businessDate:yyyyMMdd}-{batchId:N}"[..20].ToUpperInvariant(),
            IdempotencyKey = request.IdempotencyKey, SourceType = failed.SourceType, BatchDate = businessDate,
            CurrencyCode = "INR", Status = BankPaymentBatchStatus.Draft, TotalItems = 1, TotalAmount = failed.Amount, CreatedBy = actor };
        Touch(batch); Db.BankPaymentBatches.Add(batch);
        var item = new BankPaymentBatchItem { TenantId = tenant, BatchId = batch.Id, SourceType = failed.SourceType,
            SourceRecordId = failed.SourceRecordId, FarmerSettlementId = failed.FarmerSettlementId,
            WorkerPayrollPeriodId = failed.WorkerPayrollPeriodId, WorkerPayrollLineId = failed.WorkerPayrollLineId,
            BankAccountId = account.Id, BeneficiaryType = failed.BeneficiaryType, BeneficiaryId = failed.BeneficiaryId,
            BeneficiaryNameSnapshot = source.BeneficiaryName, AccountNumberEncryptedSnapshot = account.AccountNumberEncrypted,
            AccountLast4Snapshot = account.AccountNumberLast4, BankNameSnapshot = account.BankName, IFSCSnapshot = account.IFSC,
            Amount = failed.Amount, PaymentReference = NewPaymentReference(), SourcePaymentIdempotencyKey = Guid.NewGuid(),
            Status = BankPaymentItemStatus.Reserved, ReservationStatus = BankPaymentReservationStatus.Active,
            RetryOfItemId = failed.Id, RetryReason = request.Reason.Trim() };
        Touch(item); Db.BankPaymentBatchItems.Add(item);
        AddApprovalHistory(batch, "RetryCreated", null, BankPaymentBatchStatus.Draft, actor,
            $"Retry of {failed.PaymentReference}; new reference {item.PaymentReference}; {request.Reason.Trim()}.");
        AddAudit(tenant, "BankPaymentBatchItem", item.Id, "ConfirmedFailureRetryCreated", actor,
            $"failedItem={failed.Id}; amount={item.Amount:0.00}; previousReference={failed.PaymentReference}; newReference={item.PaymentReference}; reason={request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return await MapBatchAsync(batch, ct);
    }

    private async Task<DateOnly> GetTenantLocalBusinessDateAsync(Guid tenant, CancellationToken ct)
    {
        var zoneId = await Db.TenantExpenseSettings.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(ct) ?? "Asia/Kolkata";
        try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zoneId)).DateTime); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The dairy time zone is not supported; update the tenant expense settings before retrying."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The dairy time zone is invalid; update the tenant expense settings before retrying."); }
    }

    public async Task<BankPaymentDashboardSummary> GetDashboardSummaryAsync(CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReports, ct);
        var batches = Db.BankPaymentBatches.AsNoTracking().Where(x => x.TenantId == tenant);
        var pending = await batches.CountAsync(x => x.Status == BankPaymentBatchStatus.PendingApproval, ct);
        var drafts = await batches.CountAsync(x => x.Status == BankPaymentBatchStatus.Draft || x.Status == BankPaymentBatchStatus.ValidationFailed || x.Status == BankPaymentBatchStatus.Validated, ct);
        var submissions = await batches.CountAsync(x => x.Status == BankPaymentBatchStatus.Exported, ct);
        var activeItems = Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenant);
        var reserved = await activeItems.Where(x => x.ReservationStatus == BankPaymentReservationStatus.Active)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var paid = (await Db.BankPaymentReconciliations.AsNoTracking().Where(x => x.TenantId == tenant && x.Result == BankResponsePaymentStatus.Success)
            .SumAsync(x => (decimal?)x.ConfirmedAmount, ct) ?? 0m)
            + (await Db.BankPaymentLateConfirmations.AsNoTracking().Where(x => x.TenantId == tenant)
                .SumAsync(x => (decimal?)x.ConfirmedAmount, ct) ?? 0m);
        var failed = await activeItems.Where(x => x.Status == BankPaymentItemStatus.Failed || x.Status == BankPaymentItemStatus.Returned)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var exceptions = await Db.BankPaymentResponseRows.AsNoTracking().Where(x => x.TenantId == tenant
            && (x.MatchStatus == BankResponseRowStatus.Unmatched || x.MatchStatus == BankResponseRowStatus.Ambiguous || x.MatchStatus == BankResponseRowStatus.Duplicate))
            .CountAsync(ct);
        exceptions += await Db.BankPaymentResponseImports.AsNoTracking().CountAsync(x => x.TenantId == tenant
            && (x.Status == BankResponseImportStatus.Staged || x.Status == BankResponseImportStatus.PartiallyMatched || x.Status == BankResponseImportStatus.ReadyForReview), ct);
        return new(drafts, pending, submissions, exceptions, reserved, paid, failed);
    }

    public async Task<IReadOnlyList<BankPaymentFailureDetails>> GetFailuresAsync(int page, int pageSize, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReports, ct);
        if (page < 1 || pageSize is < 1 or > 100) throw new OperationalOperationException("Page must be positive and page size must be between 1 and 100.");
        return await (from item in Db.BankPaymentBatchItems.AsNoTracking()
            join batch in Db.BankPaymentBatches.AsNoTracking() on new { item.TenantId, Id = item.BatchId } equals new { batch.TenantId, batch.Id }
            where item.TenantId == tenant && (item.Status == BankPaymentItemStatus.Failed || item.Status == BankPaymentItemStatus.Returned)
            orderby item.CreatedAtUtc descending
            select new BankPaymentFailureDetails(batch.Id, batch.BatchNumber, item.Id, item.PaymentReference,
                item.SourceType, item.BeneficiaryType, item.BeneficiaryId, item.BeneficiaryNameSnapshot, item.Amount, item.Status, item.FailureReason,
                item.BankTransactionReference, item.CreatedAtUtc)).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BankPaymentBankTotal>> GetBankTotalsAsync(CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReports, ct);
        return await Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenant)
            .GroupBy(x => x.BankNameSnapshot)
            .Select(group => new BankPaymentBankTotal(group.Key, group.Count(), group.Sum(x => x.Amount),
                group.Sum(x => x.ConfirmedAmount ?? 0m),
                group.Sum(x => x.ReservationStatus == BankPaymentReservationStatus.Active ? x.Amount : 0m)))
            .OrderBy(x => x.BankName).ToListAsync(ct);
    }

    public async Task<BankPaymentHistoryPage> GetPaymentHistoryAsync(BankPaymentSourceType? sourceType,
        BankPaymentItemStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReports, ct);
        if (page < 1 || pageSize is < 1 or > 100) throw new OperationalOperationException("Page must be positive and page size must be between 1 and 100.");
        var query = from item in Db.BankPaymentBatchItems.AsNoTracking()
                    join batch in Db.BankPaymentBatches.AsNoTracking() on new { item.TenantId, Id = item.BatchId } equals new { batch.TenantId, batch.Id }
                    where item.TenantId == tenant
                    select new { item, batch };
        if (sourceType.HasValue) query = query.Where(x => x.item.SourceType == sourceType.Value);
        if (status.HasValue) query = query.Where(x => x.item.Status == status.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.item.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new BankPaymentHistoryItem(x.batch.Id, x.batch.BatchNumber, x.batch.BatchDate,
                x.item.SourceType, x.item.Id, x.item.PaymentReference, x.item.BeneficiaryNameSnapshot,
                x.item.BankNameSnapshot, "••••" + x.item.AccountLast4Snapshot, x.item.Amount, x.item.Status,
                x.item.ConfirmedAmount, x.item.BankTransactionReference, x.item.CreatedAtUtc)).ToListAsync(ct);
        return new(rows, page, pageSize, total);
    }
}
