using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class BankPaymentManagementService
{
    private sealed record SourcePayable(BankBeneficiaryType BeneficiaryType, Guid BeneficiaryId,
        Guid? PayrollPeriodId, Guid? PayrollLineId, string BeneficiaryName, decimal Outstanding);

    public async Task<IReadOnlyList<BankPayableOption>> GetEligiblePayablesAsync(BankPaymentSourceType sourceType, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsCreateBatch, ct);
        if (!Enum.IsDefined(sourceType)) throw new OperationalOperationException("Choose a supported payment source.");
        var candidates = new List<(Guid Id, string Label)>();
        if (sourceType == BankPaymentSourceType.FarmerSettlement)
        {
            var settlements = await Db.FarmerSettlements.AsNoTracking().Where(x => x.TenantId == tenant
                && x.Status == FarmerSettlementStatus.Finalized && x.IsCurrent)
                .OrderByDescending(x => x.CycleEndDate)
                .Select(x => new { x.Id, x.CycleStartDate, x.CycleEndDate }).ToListAsync(ct);
            candidates.AddRange(settlements.Select(x => (x.Id, $"Settlement {x.CycleStartDate:dd MMM yyyy} – {x.CycleEndDate:dd MMM yyyy}")));
        }
        else
        {
            var payrollLines = await (from line in Db.WorkerPayrollLines.AsNoTracking()
                join period in Db.WorkerPayrollPeriods.AsNoTracking() on new { line.TenantId, Id = line.PayrollPeriodId }
                    equals new { period.TenantId, period.Id }
                where line.TenantId == tenant && (period.Status == WorkerPayrollStatus.Approved || period.Status == WorkerPayrollStatus.PartiallyPaid)
                    && Db.WorkerPayrollApprovals.Any(a => a.TenantId == tenant && a.PayrollPeriodId == period.Id)
                orderby period.PeriodEnd descending
                select new { line.Id, period.PeriodStart, period.PeriodEnd }).ToListAsync(ct);
            candidates.AddRange(payrollLines.Select(x => (x.Id, $"Payroll {x.PeriodStart:dd MMM yyyy} – {x.PeriodEnd:dd MMM yyyy}")));
        }

        var options = new List<BankPayableOption>(candidates.Count);
        foreach (var candidate in candidates)
        {
            ct.ThrowIfCancellationRequested();
            SourcePayable payable;
            try { payable = await GetSourcePayableAsync(tenant, sourceType, candidate.Id, ct); }
            catch (OperationalOperationException) { continue; }
            var reserved = await Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenant
                && x.SourceType == sourceType && x.SourceRecordId == candidate.Id
                && x.ReservationStatus == BankPaymentReservationStatus.Active)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var available = decimal.Round(payable.Outstanding - reserved, 2, MidpointRounding.AwayFromZero);
            if (available <= 0m) continue;
            var accounts = await Db.BeneficiaryBankAccounts.AsNoTracking().Where(x => x.TenantId == tenant
                && x.BeneficiaryType == payable.BeneficiaryType && x.BeneficiaryId == payable.BeneficiaryId
                && x.IsActive && (x.VerificationStatus == BankAccountVerificationStatus.FormatValidated
                    || x.VerificationStatus == BankAccountVerificationStatus.ProviderVerified))
                .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.BankName)
                .Select(x => new BankAccountChoice(x.Id, x.BankName, "••••" + x.AccountNumberLast4, x.IFSC, x.IsPrimary)).ToListAsync(ct);
            options.Add(new(candidate.Id, sourceType, payable.BeneficiaryId, payable.BeneficiaryName,
                candidate.Label, available, accounts));
        }
        return options.OrderBy(x => x.BeneficiaryName).ThenByDescending(x => x.SourceLabel).ToArray();
    }

    public async Task<BankPaymentBatchDetails> CreateBatchAsync(CreateBankPaymentBatchRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsCreateBatch, ct);
        var actor = RequireUserId();
        if (!Enum.IsDefined(request.SourceType) || request.IdempotencyKey == Guid.Empty || request.BatchDate == DateOnly.MinValue)
            throw new OperationalOperationException("Choose a valid payment source and batch date, and provide an idempotency key.");
        if (request.Items.Count is < 1 or > 500 || request.Items.Any(x => x.Amount is < 0.01m or > 999_999_999.99m))
            throw new OperationalOperationException("A batch needs 1–500 items, each with a positive supported amount.");
        if (request.Items.Select(x => x.SourceRecordId).Distinct().Count() != request.Items.Count)
            throw new OperationalOperationException("A payable can appear only once in a batch.");

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null)
        {
            var previous = await Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId == existing.Id)
                .OrderBy(x => x.SourceRecordId).Select(x => new { x.SourceRecordId, x.BankAccountId, x.Amount }).ToListAsync(ct);
            var requested = request.Items.OrderBy(x => x.SourceRecordId).Select(x => new { x.SourceRecordId, x.BankAccountId, x.Amount }).ToArray();
            if (existing.SourceType != request.SourceType || existing.BatchDate != request.BatchDate ||
                !previous.SequenceEqual(requested)) throw new OperationalOperationException("This batch idempotency key was already used with different details.");
            await transaction.CommitAsync(ct); return await MapBatchAsync(existing, ct);
        }

        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        var batchId = Guid.NewGuid();
        var batch = new BankPaymentBatch { Id = batchId, TenantId = tenant,
            BatchNumber = $"BP-{request.BatchDate:yyyyMMdd}-{batchId:N}"[..20].ToUpperInvariant(),
            IdempotencyKey = request.IdempotencyKey, SourceType = request.SourceType,
            BatchDate = request.BatchDate, CurrencyCode = settings.CurrencyCode, Status = BankPaymentBatchStatus.Draft,
            CreatedBy = actor };
        Db.BankPaymentBatches.Add(batch); Touch(batch);

        var items = new List<BankPaymentBatchItem>(request.Items.Count);
        foreach (var requested in request.Items)
        {
            var payable = await GetSourcePayableAsync(tenant, request.SourceType, requested.SourceRecordId, ct);
            var account = await Db.BeneficiaryBankAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == requested.BankAccountId
                && x.BeneficiaryType == payable.BeneficiaryType && x.BeneficiaryId == payable.BeneficiaryId && x.IsActive, ct)
                ?? throw new OperationalOperationException("Choose an active bank account belonging to this payable beneficiary.");
            if (account.VerificationStatus is BankAccountVerificationStatus.Rejected or BankAccountVerificationStatus.Unverified)
                throw new OperationalOperationException("Bank account format must be validated before a batch can be created.");
            var reserved = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.SourceType == request.SourceType
                && x.SourceRecordId == requested.SourceRecordId && x.ReservationStatus == BankPaymentReservationStatus.Active)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            if (requested.Amount > payable.Outstanding - reserved)
                throw new OperationalOperationException($"Amount for {payable.BeneficiaryName} exceeds the available payable after reservations ({Math.Max(0m, payable.Outstanding - reserved):0.00}).");
            var item = new BankPaymentBatchItem { TenantId = tenant, BatchId = batch.Id, SourceType = request.SourceType,
                SourceRecordId = requested.SourceRecordId,
                FarmerSettlementId = request.SourceType == BankPaymentSourceType.FarmerSettlement ? requested.SourceRecordId : null,
                WorkerPayrollLineId = payable.PayrollLineId, WorkerPayrollPeriodId = payable.PayrollPeriodId,
                BankAccountId = account.Id, BeneficiaryType = payable.BeneficiaryType, BeneficiaryId = payable.BeneficiaryId,
                BeneficiaryNameSnapshot = payable.BeneficiaryName, AccountNumberEncryptedSnapshot = account.AccountNumberEncrypted,
                AccountLast4Snapshot = account.AccountNumberLast4, BankNameSnapshot = account.BankName, IFSCSnapshot = account.IFSC,
                Amount = decimal.Round(requested.Amount, 2, MidpointRounding.AwayFromZero),
                PaymentReference = NewPaymentReference(), SourcePaymentIdempotencyKey = Guid.NewGuid(),
                Status = BankPaymentItemStatus.Reserved, ReservationStatus = BankPaymentReservationStatus.Active };
            Touch(item); items.Add(item); Db.BankPaymentBatchItems.Add(item);
        }
        batch.TotalItems = items.Count; batch.TotalAmount = items.Sum(x => x.Amount);
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "BatchCreated", actor,
            $"{batch.BatchNumber}; source={batch.SourceType}; items={batch.TotalItems}; total={batch.TotalAmount:0.00}; reason={request.Reason.Trim()}.");
        AddApprovalHistory(batch, "Created", null, BankPaymentBatchStatus.Draft, actor, request.Reason);
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return await MapBatchAsync(batch, ct);
    }

    public async Task<BankPaymentValidationResult> ValidateBatchAsync(Guid id, string expectedRowVersion, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsValidate, ct);
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, expectedRowVersion);
        if (batch.Status is not (BankPaymentBatchStatus.Draft or BankPaymentBatchStatus.ValidationFailed))
            throw new OperationalOperationException("Only a draft or validation-failed batch can be validated.");
        var errors = await RevalidateBatchItemsAsync(batch, ct);
        batch.Status = errors.Count == 0 ? BankPaymentBatchStatus.Validated : BankPaymentBatchStatus.ValidationFailed;
        batch.ValidationErrorsJson = JsonSerializer.Serialize(errors); batch.TotalItems = await Db.BankPaymentBatchItems.CountAsync(x => x.TenantId == tenant && x.BatchId == id, ct);
        batch.TotalAmount = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == id).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        Touch(batch); AddApprovalHistory(batch, "Validated", BankPaymentBatchStatus.Draft, batch.Status, RequireUserId(), errors.Count == 0 ? "All payable, account and reservation checks passed." : string.Join("; ", errors));
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "BatchValidated", RequireUserId(), $"errors={errors.Count}.");
        await Db.SaveChangesAsync(ct);
        return new(batch.Id, batch.Status, errors, batch.TotalItems, batch.TotalAmount, Version(batch.RowVersion));
    }

    public async Task<BankPaymentBatchDetails> RequestApprovalAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsCreateBatch, ct);
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, request.ExpectedRowVersion);
        if (batch.Status != BankPaymentBatchStatus.Validated) throw new OperationalOperationException("Only a validated batch can be sent for approval.");
        batch.Status = BankPaymentBatchStatus.PendingApproval; Touch(batch);
        AddApprovalHistory(batch, "SubmittedForApproval", BankPaymentBatchStatus.Validated, batch.Status, RequireUserId(), request.Reason);
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "SubmittedForApproval", RequireUserId(), request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return await MapBatchAsync(batch, ct);
    }

    public async Task<BankPaymentBatchDetails> ApproveBatchAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsApprove, ct); var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, request.ExpectedRowVersion);
        if (batch.Status != BankPaymentBatchStatus.PendingApproval) throw new OperationalOperationException("This batch is not waiting for approval.");
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        if (settings.RequireMakerChecker && batch.CreatedBy == actor)
            throw new UnauthorizedAccessException("A different user must approve this batch under the maker-checker rule.");
        var errors = await RevalidateBatchItemsAsync(batch, ct);
        if (errors.Count > 0) throw new OperationalOperationException("Batch revalidation failed: " + string.Join("; ", errors));
        batch.Status = BankPaymentBatchStatus.Approved; batch.ApprovedBy = actor; batch.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(batch);
        AddApprovalHistory(batch, "Approved", BankPaymentBatchStatus.PendingApproval, batch.Status, actor, request.Reason);
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "BatchApproved", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return await MapBatchAsync(batch, ct);
    }

    public async Task<BankPaymentBatchDetails> RejectBatchAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsApprove, ct); var actor = RequireUserId();
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, request.ExpectedRowVersion);
        if (batch.Status != BankPaymentBatchStatus.PendingApproval) throw new OperationalOperationException("Only a pending batch can be rejected.");
        batch.Status = BankPaymentBatchStatus.Rejected; batch.RejectedBy = actor; batch.RejectedAtUtc = DateTimeOffset.UtcNow;
        batch.RejectionReason = request.Reason.Trim(); Touch(batch);
        var items = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == batch.Id && x.ReservationStatus == BankPaymentReservationStatus.Active).ToListAsync(ct);
        foreach (var item in items) { item.ReservationStatus = BankPaymentReservationStatus.Released; item.Status = BankPaymentItemStatus.Cancelled; Touch(item); }
        AddApprovalHistory(batch, "Rejected", BankPaymentBatchStatus.PendingApproval, batch.Status, actor, request.Reason);
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "BatchRejected", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return await MapBatchAsync(batch, ct);
    }

    public async Task<BankPaymentBatchDetails> CancelBatchAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsCancel, ct); var actor = RequireUserId();
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, request.ExpectedRowVersion);
        if (batch.Status is not (BankPaymentBatchStatus.Draft or BankPaymentBatchStatus.ValidationFailed or BankPaymentBatchStatus.Validated
            or BankPaymentBatchStatus.PendingApproval or BankPaymentBatchStatus.Rejected or BankPaymentBatchStatus.Approved))
            throw new OperationalOperationException("An exported or submitted batch cannot be cancelled because the bank file may still be used.");
        var from = batch.Status; batch.Status = BankPaymentBatchStatus.Cancelled; Touch(batch);
        var items = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == batch.Id && x.ReservationStatus == BankPaymentReservationStatus.Active).ToListAsync(ct);
        foreach (var item in items) { item.ReservationStatus = BankPaymentReservationStatus.Released; item.Status = BankPaymentItemStatus.Cancelled; Touch(item); }
        AddApprovalHistory(batch, "Cancelled", from, batch.Status, actor, request.Reason);
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "BatchCancelled", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return await MapBatchAsync(batch, ct);
    }

    private async Task<List<string>> RevalidateBatchItemsAsync(BankPaymentBatch batch, CancellationToken ct)
    {
        var errors = new List<string>();
        var items = await Db.BankPaymentBatchItems.Where(x => x.TenantId == batch.TenantId && x.BatchId == batch.Id).ToListAsync(ct);
        if (items.Count == 0) errors.Add("Batch has no payable items.");
        foreach (var item in items)
        {
            try
            {
                var payable = await GetSourcePayableAsync(batch.TenantId, item.SourceType, item.SourceRecordId, ct);
                if (payable.BeneficiaryId != item.BeneficiaryId || payable.BeneficiaryType != item.BeneficiaryType)
                    errors.Add($"{item.PaymentReference}: beneficiary no longer matches source payable.");
                var account = await Db.BeneficiaryBankAccounts.SingleOrDefaultAsync(x => x.TenantId == batch.TenantId && x.Id == item.BankAccountId, ct);
                if (account is null || !account.IsActive || account.BeneficiaryType != item.BeneficiaryType || account.BeneficiaryId != item.BeneficiaryId)
                    errors.Add($"{item.PaymentReference}: beneficiary bank account is no longer active.");
                else if (account.AccountNumberEncrypted != item.AccountNumberEncryptedSnapshot || account.IFSC != item.IFSCSnapshot)
                    errors.Add($"{item.PaymentReference}: bank account changed after the batch was created; cancel and create a new batch.");
                var others = await Db.BankPaymentBatchItems.Where(x => x.TenantId == batch.TenantId && x.SourceType == item.SourceType
                    && x.SourceRecordId == item.SourceRecordId && x.ReservationStatus == BankPaymentReservationStatus.Active && x.BatchId != batch.Id)
                    .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
                if (item.Amount > payable.Outstanding - others)
                    errors.Add($"{item.PaymentReference}: source payable was reduced or reserved by another batch.");
            }
            catch (OperationalOperationException exception) { errors.Add($"{item.PaymentReference}: {exception.Message}"); }
        }
        return errors;
    }

    private async Task<SourcePayable> GetSourcePayableAsync(Guid tenant, BankPaymentSourceType sourceType, Guid sourceId, CancellationToken ct)
    {
        if (sourceType == BankPaymentSourceType.FarmerSettlement)
        {
            var settlement = await Db.FarmerSettlements.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == sourceId
                && x.Status == FarmerSettlementStatus.Finalized && x.IsCurrent)
                .Select(x => new { x.Id, x.FarmerId, x.TotalMilkAmount, x.AdvanceRecoveryAmount, x.FarmerCreditRecoveryAmount })
                .SingleOrDefaultAsync(ct) ?? throw new OperationalOperationException("Only a current finalized farmer settlement can be selected.");
            var name = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == settlement.FarmerId).Select(x => x.FullName).SingleAsync(ct);
            var addenda = await Db.FarmerSettlementAddenda.Where(x => x.TenantId == tenant && x.SettlementId == sourceId
                && x.Status == FarmerSettlementAddendumStatus.Approved).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var paid = await Db.FarmerPayments.Where(x => x.TenantId == tenant && x.SettlementId == sourceId)
                .SumAsync(x => (decimal?)(x.Amount - x.ReversedAmount), ct) ?? 0m;
            return new(BankBeneficiaryType.Farmer, settlement.FarmerId, null, null, name,
                Math.Max(0m, settlement.TotalMilkAmount + addenda - settlement.AdvanceRecoveryAmount - settlement.FarmerCreditRecoveryAmount - paid));
        }
        if (sourceType == BankPaymentSourceType.WorkerPayroll)
        {
            var data = await (from line in Db.WorkerPayrollLines.AsNoTracking()
                join period in Db.WorkerPayrollPeriods.AsNoTracking() on new { line.TenantId, Id = line.PayrollPeriodId } equals new { period.TenantId, period.Id }
                join worker in Db.Workers.AsNoTracking() on new { line.TenantId, Id = line.WorkerId } equals new { worker.TenantId, worker.Id }
                where line.TenantId == tenant && line.Id == sourceId
                    && (period.Status == WorkerPayrollStatus.Approved || period.Status == WorkerPayrollStatus.PartiallyPaid)
                select new { line.Id, line.WorkerId, line.PayrollPeriodId, line.NetAmount, worker.FullName }).SingleOrDefaultAsync(ct)
                ?? throw new OperationalOperationException("Only a worker line from approved or partially-paid payroll can be selected.");
            if (!await Db.WorkerPayrollApprovals.AnyAsync(x => x.TenantId == tenant && x.PayrollPeriodId == data.PayrollPeriodId, ct))
                throw new OperationalOperationException("Worker payroll must have an approval record before payment selection.");
            var paid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenant && x.PayrollPeriodId == data.PayrollPeriodId
                && x.WorkerId == data.WorkerId && x.Status == WorkerPaymentStatus.Posted).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            return new(BankBeneficiaryType.Worker, data.WorkerId, data.PayrollPeriodId, data.Id, data.FullName, Math.Max(0m, data.NetAmount - paid));
        }
        throw new OperationalOperationException("Unsupported payment source.");
    }

    private static string NewPaymentReference() => "DF" + Guid.NewGuid().ToString("N")[..22].ToUpperInvariant();

    private void AddApprovalHistory(BankPaymentBatch batch, string action, BankPaymentBatchStatus? from,
        BankPaymentBatchStatus to, string actor, string? reason)
        => Db.BankPaymentApprovalHistory.Add(new BankPaymentApprovalHistory { TenantId = batch.TenantId, BatchId = batch.Id,
            Action = action, FromStatus = from?.ToString(), ToStatus = to.ToString(), ActorId = actor,
            Reason = (reason ?? "").Trim() });
}
