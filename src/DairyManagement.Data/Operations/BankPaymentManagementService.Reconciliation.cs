using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class BankPaymentManagementService
{
    private sealed record ParsedBankRow(int RowNumber, Dictionary<string, string> Values, string Hash);

    public async Task<BankPaymentResponseImportDetails?> GetResponseImportAsync(Guid importId, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        var import = await Db.BankPaymentResponseImports.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == importId, ct);
        return import is null ? null : await MapImportAsync(import, ct);
    }

    public async Task<BankPaymentResponseImportDetails> ResolveResponseRowAsync(Guid importId, Guid responseRowId,
        ResolveBankResponseRowRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReconcile, ct);
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var import = await Db.BankPaymentResponseImports.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == importId, ct)
            ?? throw new OperationalOperationException("Response import was not found.");
        if (import.Status is BankResponseImportStatus.Reconciled or BankResponseImportStatus.Rejected)
            throw new OperationalOperationException("A completed response import cannot be changed.");
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        if (settings.RequireSeparateResponseReviewer && import.ImportedBy == actor)
            throw new UnauthorizedAccessException("A different authorized reviewer must resolve response exceptions.");
        var response = await Db.BankPaymentResponseRows.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.ImportId == import.Id && x.Id == responseRowId, ct)
            ?? throw new OperationalOperationException("Response row was not found in this import.");
        if (response.MatchStatus is not (BankResponseRowStatus.Unmatched or BankResponseRowStatus.Ambiguous or BankResponseRowStatus.Duplicate))
            throw new OperationalOperationException("Only unmatched, ambiguous or duplicate rows can be manually resolved.");
        var item = await Db.BankPaymentBatchItems.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.BatchId == import.BatchId && x.Id == request.TargetBatchItemId, ct)
            ?? throw new OperationalOperationException("Choose a payment item from this response's batch.");
        if (await Db.BankPaymentReconciliations.AnyAsync(x => x.TenantId == tenant && x.BatchItemId == item.Id, ct)
            || await Db.BankPaymentResponseRows.AnyAsync(x => x.TenantId == tenant && x.ImportId == import.Id
                && x.BatchItemId == item.Id && x.Id != response.Id, ct))
            throw new OperationalOperationException("This payment already has a response row assigned or has already been reconciled.");
        if (response.Status == BankResponsePaymentStatus.Success
            && (response.ConfirmedAmount is not > 0 || response.ConfirmedAmount > item.Amount
                || string.IsNullOrWhiteSpace(response.BankTransactionReference)))
            throw new OperationalOperationException("A successful row needs a positive confirmed amount within the batch item and a bank transaction reference before it can be matched.");

        response.ResolvedPaymentReference = item.PaymentReference;
        response.BatchItemId = item.Id;
        response.MatchStatus = BankResponseRowStatus.Matched;
        response.FailureReason = CleanOptional(response.FailureReason);
        var unresolved = await Db.BankPaymentResponseRows.CountAsync(x => x.TenantId == tenant && x.ImportId == import.Id
            && x.MatchStatus != BankResponseRowStatus.Matched && x.MatchStatus != BankResponseRowStatus.Reconciled, ct);
        import.Status = unresolved == 0 ? BankResponseImportStatus.ReadyForReview : BankResponseImportStatus.PartiallyMatched;
        import.ReviewReason = request.Reason.Trim(); Touch(import);
        AddAudit(tenant, "BankPaymentResponseRow", response.Id, "ExceptionManuallyResolved", actor,
            $"targetItem={item.Id}; sourceReference={response.PaymentReference}; matchedReference={item.PaymentReference}; reason={request.Reason.Trim()}. Original encrypted response remains unchanged.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return await MapImportAsync(import, ct);
    }

    public async Task<BankPaymentBatchDetails> RecordSubmissionAsync(Guid batchId, RecordBankSubmissionRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsMarkSubmitted, ct); var actor = RequireUserId();
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == batchId, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, request.ExpectedRowVersion);
        if (batch.Status != BankPaymentBatchStatus.Exported) throw new OperationalOperationException("Only a newly exported batch can be marked submitted. Export and submission remain different states.");
        var reference = request.BankSubmissionReference.Trim();
        if (await Db.BankSubmissionRecords.AnyAsync(x => x.TenantId == tenant && x.BankSubmissionReference == reference, ct))
            throw new OperationalOperationException("This bank submission reference is already recorded.");
        var record = new BankSubmissionRecord { TenantId = tenant, BatchId = batch.Id,
            BankSubmissionReference = reference, SubmittedBy = actor, Notes = CleanOptional(request.Notes) };
        Db.BankSubmissionRecords.Add(record);
        batch.Status = BankPaymentBatchStatus.SubmittedToBank; batch.SubmittedAtUtc = DateTimeOffset.UtcNow; Touch(batch);
        var items = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == batch.Id
            && x.Status == BankPaymentItemStatus.Exported).ToListAsync(ct);
        foreach (var item in items) { item.Status = BankPaymentItemStatus.Submitted; Touch(item); }
        AddApprovalHistory(batch, "SubmittedToBank", BankPaymentBatchStatus.Exported, batch.Status, actor,
            $"Manual bank portal submission reference: {reference}. This does not confirm payment.");
        AddAudit(tenant, "BankPaymentBatch", batch.Id, "SubmittedToBank", actor,
            $"reference={reference}; confirmedPaid=false; items={items.Count}.");
        await Db.SaveChangesAsync(ct); return await MapBatchAsync(batch, ct);
    }

    public async Task<BankPaymentResponseImportDetails> ImportResponseAsync(Guid batchId, Guid templateVersionId,
        string fileName, Stream content, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsImportResponse, ct); var actor = RequireUserId();
        var batch = await Db.BankPaymentBatches.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == batchId, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        if (batch.Status is not (BankPaymentBatchStatus.SubmittedToBank
            or BankPaymentBatchStatus.PartiallyReconciled or BankPaymentBatchStatus.Reconciled))
            throw new OperationalOperationException("Record the manual bank portal submission before importing its response file.");
        var template = await Db.BankExportTemplateVersions.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == templateVersionId, ct)
            ?? throw new OperationalOperationException("Template version not found.");
        if (!template.IsVerified || template.SourceType != batch.SourceType) throw new OperationalOperationException("Choose the verified response template for this batch source.");
        if (!await Db.BankExportTemplates.AnyAsync(x => x.TenantId == tenant && x.Id == template.TemplateId && x.IsActive, ct))
            throw new OperationalOperationException("The bank template is inactive.");
        var now = DateTimeOffset.UtcNow;
        if (template.EvidenceArtifactId is null || !await Db.BankPaymentArtifacts.AnyAsync(x => x.TenantId == tenant
            && x.Id == template.EvidenceArtifactId && x.Kind == BankPaymentArtifactKind.TemplateEvidence
            && x.DeletedAtUtc == null && x.ExpiresAtUtc > now, ct))
            throw new OperationalOperationException("Template evidence expired. Verify the current bank response specification before importing.");
        var safeName = Path.GetFileName(fileName); var extension = Path.GetExtension(safeName).ToLowerInvariant();
        if (template.FileFormat == BankExportFileFormat.Csv && extension != ".csv" || template.FileFormat == BankExportFileFormat.Xlsx && extension != ".xlsx")
            throw new OperationalOperationException("Response file extension does not match the verified template format.");
        var bytes = await ReadBoundedAsync(content, 20 * 1024 * 1024, ct);
        if (bytes.Length == 0) throw new OperationalOperationException("Response file is empty.");
        var fileHash = Convert.ToHexString(SHA256.HashData(bytes));
        if (await Db.BankPaymentArtifacts.AnyAsync(x => x.TenantId == tenant && x.BatchId == batchId
            && x.Kind == BankPaymentArtifactKind.Response && x.Sha256 == fileHash, ct))
            throw new OperationalOperationException("This exact bank response file was already imported for this batch.");
        var responseMap = JsonSerializer.Deserialize<BankResponseColumnMapping>(template.ResponseMappingsJson)
            ?? throw new OperationalOperationException("Verified response mapping is invalid.");
        var parsed = ParseResponseRows(bytes, template, responseMap);
        if (parsed.Count == 0) throw new OperationalOperationException("Response file contains no payment rows.");
        var items = await Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId == batchId).ToListAsync(ct);
        var byReference = items.ToDictionary(x => x.PaymentReference, StringComparer.OrdinalIgnoreCase);
        var duplicateRefs = parsed.Where(x => x.Values.GetValueOrDefault(responseMap.PaymentReferenceHeader)?.Length > 0)
            .GroupBy(x => x.Values[responseMap.PaymentReferenceHeader], StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var duplicateTransactionRefs = parsed.Where(x => x.Values.GetValueOrDefault(responseMap.BankTransactionReferenceHeader)?.Length > 0)
            .GroupBy(x => x.Values[responseMap.BankTransactionReferenceHeader], StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        var artifact = NewArtifact(tenant, BankPaymentArtifactKind.Response, safeName, EvidenceContentType(extension), bytes, actor, settings.ArtifactRetentionDays);
        artifact.BatchId = batchId;
        var storageKey = await _artifacts.StoreAsync(tenant, artifact.Id, bytes, ct); artifact.StorageKey = storageKey;
        var import = new BankPaymentResponseImport { TenantId = tenant, BatchId = batchId, TemplateVersionId = templateVersionId,
            ArtifactId = artifact.Id, ImportedBy = actor, Status = BankResponseImportStatus.Staged };
        Touch(import);
        try
        {
            Db.BankPaymentArtifacts.Add(artifact); Db.BankPaymentResponseImports.Add(import);
            var matchCount = 0; var exceptionCount = 0;
            foreach (var row in parsed)
            {
                var reference = row.Values.GetValueOrDefault(responseMap.PaymentReferenceHeader)?.Trim();
                var txnRef = row.Values.GetValueOrDefault(responseMap.BankTransactionReferenceHeader)?.Trim();
                var rawAmount = row.Values.GetValueOrDefault(responseMap.AmountHeader)?.Trim();
                var amount = decimal.TryParse(rawAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedAmount) ? parsedAmount : (decimal?)null;
                var rawStatus = row.Values.GetValueOrDefault(responseMap.StatusHeader)?.Trim() ?? "";
                var paymentStatus = MapResponseStatus(rawStatus, responseMap);
                var paymentDate = ParsePaymentDate(row.Values, responseMap);
                var failureReason = responseMap.FailureReasonHeader is null ? null : CleanOptional(row.Values.GetValueOrDefault(responseMap.FailureReasonHeader));
                var isDuplicate = reference is not null && duplicateRefs.Contains(reference)
                    || txnRef is not null && duplicateTransactionRefs.Contains(txnRef);
                var matched = reference is not null && !isDuplicate ? byReference.GetValueOrDefault(reference) : null;
                var matchStatus = isDuplicate ? BankResponseRowStatus.Duplicate : matched is null ? BankResponseRowStatus.Unmatched : BankResponseRowStatus.Matched;
                if (matched is not null) matchCount++; else exceptionCount++;
                if (paymentStatus == BankResponsePaymentStatus.Success && (amount is null or <= 0 || matched is not null && amount > matched.Amount))
                { paymentStatus = BankResponsePaymentStatus.Uncertain; failureReason ??= "Bank response amount is missing, non-positive or exceeds the reserved amount."; }
                var sourceRow = JsonSerializer.Serialize(row.Values);
                if (sourceRow.Length > 5000)
                    throw new OperationalOperationException($"Bank response row {row.RowNumber} is too large to retain safely; reduce the row size and import again.");
                var entity = new BankPaymentResponseRow { TenantId = tenant, ImportId = import.Id, RowNumber = row.RowNumber,
                    RowSha256 = row.Hash, PaymentReference = reference, BankTransactionReference = txnRef,
                    ConfirmedAmount = amount, ConfirmedPaymentDate = paymentDate, Status = paymentStatus,
                    MatchStatus = matchStatus, BatchItemId = matched?.Id, FailureReason = failureReason,
                    RawRowEncryptedJson = _cipher.ProtectResponseData(sourceRow) };
                Db.BankPaymentResponseRows.Add(entity);
            }
            import.Status = exceptionCount > 0 ? BankResponseImportStatus.PartiallyMatched : BankResponseImportStatus.ReadyForReview;
            AddAudit(tenant, "BankPaymentResponseImport", import.Id, "ResponseImported", actor,
                $"batch={batchId}; sha256={fileHash}; rows={parsed.Count}; matched={matchCount}; exceptions={exceptionCount}.");
            await Db.SaveChangesAsync(ct);
            return await MapImportAsync(import, ct);
        }
        catch { await _artifacts.DeleteAsync(storageKey, CancellationToken.None); throw; }
    }

    public async Task<BankPaymentResponseImportDetails> ReconcileResponseAsync(Guid importId,
        ReviewBankResponseImportRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReconcile, ct); var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var import = await Db.BankPaymentResponseImports.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == importId, ct)
            ?? throw new OperationalOperationException("Response import not found.");
        if (import.Status == BankResponseImportStatus.Reconciled) { await transaction.CommitAsync(ct); return await MapImportAsync(import, ct); }
        CheckVersion(import.RowVersion, request.ExpectedRowVersion);
        if (import.Status is BankResponseImportStatus.Rejected) throw new OperationalOperationException("Rejected response imports cannot be reconciled.");
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        if (settings.RequireSeparateResponseReviewer && import.ImportedBy == actor)
            throw new UnauthorizedAccessException("A different authorized user must review and reconcile this bank response file.");
        var batch = await Db.BankPaymentBatches.SingleAsync(x => x.TenantId == tenant && x.Id == import.BatchId, ct);
        var rows = await Db.BankPaymentResponseRows.Where(x => x.TenantId == tenant && x.ImportId == import.Id).OrderBy(x => x.RowNumber).ToListAsync(ct);
        var createdPayrollPaymentPeriods = new HashSet<Guid>();
        foreach (var response in rows.Where(x => x.MatchStatus == BankResponseRowStatus.Matched && x.BatchItemId.HasValue))
        {
            var item = await Db.BankPaymentBatchItems.SingleAsync(x => x.TenantId == tenant && x.BatchId == batch.Id && x.Id == response.BatchItemId, ct);
            var previousResult = await Db.BankPaymentReconciliations.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchItemId == item.Id)
                .Select(x => (BankResponsePaymentStatus?)x.Result).SingleOrDefaultAsync(ct);
            if (previousResult.HasValue)
            {
                if (response.Status == BankResponsePaymentStatus.Success
                    && previousResult is BankResponsePaymentStatus.Failed or BankResponsePaymentStatus.Returned)
                    MarkResponseAmbiguous(response, actor, tenant, "Late bank success conflicts with a previously confirmed failure/return; cancel any unsent retry and approve the late confirmation separately.");
                continue;
            }
            if (response.Status is BankResponsePaymentStatus.Pending or BankResponsePaymentStatus.Uncertain)
            {
                item.Status = response.Status == BankResponsePaymentStatus.Pending ? BankPaymentItemStatus.Pending : BankPaymentItemStatus.Uncertain;
                item.FailureReason = response.FailureReason; Touch(item);
                AddAudit(tenant, "BankPaymentBatchItem", item.Id, response.Status.ToString(), actor,
                    $"Response import {import.Id}; reservation retained; reason={request.Reason.Trim()}.");
                continue;
            }
            if (item.Status is BankPaymentItemStatus.Succeeded or BankPaymentItemStatus.Cancelled) continue;
            if (response.Status == BankResponsePaymentStatus.Success)
            {
                if (response.ConfirmedAmount is not > 0 || response.ConfirmedAmount > item.Amount
                    || string.IsNullOrWhiteSpace(response.BankTransactionReference))
                { MarkResponseAmbiguous(response, actor, tenant, "Successful result requires a positive confirmed amount within the reservation and a bank transaction reference."); continue; }
                if (item.Status is BankPaymentItemStatus.Failed or BankPaymentItemStatus.Returned
                    && await Db.BankPaymentBatchItems.AnyAsync(x => x.TenantId == tenant && x.RetryOfItemId == item.Id, ct))
                { MarkResponseAmbiguous(response, actor, tenant, "Late success conflicts with a retry attempt; resolve the duplicate-transfer risk manually."); continue; }
                var payable = await GetSourcePayableAsync(tenant, item.SourceType, item.SourceRecordId, ct);
                var otherReservations = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.SourceType == item.SourceType
                    && x.SourceRecordId == item.SourceRecordId && x.ReservationStatus == BankPaymentReservationStatus.Active && x.Id != item.Id)
                    .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
                if (response.ConfirmedAmount.Value > payable.Outstanding - otherReservations)
                { MarkResponseAmbiguous(response, actor, tenant, "Confirmed amount would overlap another reservation or exceed the remaining payable."); continue; }
                var paymentId = await PostConfirmedSourcePaymentAsync(tenant, actor, batch, item, response, createdPayrollPaymentPeriods, ct);
                item.SourcePaymentId = paymentId; item.ConfirmedAmount = response.ConfirmedAmount;
                item.BankTransactionReference = response.BankTransactionReference.Trim(); item.Status = BankPaymentItemStatus.Succeeded;
                item.ReservationStatus = BankPaymentReservationStatus.Consumed; item.FailureReason = null; Touch(item);
                Db.BankPaymentReconciliations.Add(new BankPaymentReconciliation { TenantId = tenant, BatchItemId = item.Id,
                    ResponseRowId = response.Id, Result = BankResponsePaymentStatus.Success, ConfirmedAmount = response.ConfirmedAmount,
                    BankTransactionReference = item.BankTransactionReference, ReconciledBy = actor, ReviewReason = request.Reason.Trim(), SourcePaymentId = paymentId });
            }
            else
            {
                var reason = CleanOptional(response.FailureReason) ?? request.Reason.Trim();
                item.Status = response.Status == BankResponsePaymentStatus.Returned ? BankPaymentItemStatus.Returned : BankPaymentItemStatus.Failed;
                item.ReservationStatus = BankPaymentReservationStatus.Released; item.FailureReason = reason; Touch(item);
                Db.BankPaymentReconciliations.Add(new BankPaymentReconciliation { TenantId = tenant, BatchItemId = item.Id,
                    ResponseRowId = response.Id, Result = response.Status, BankTransactionReference = CleanOptional(response.BankTransactionReference),
                    ReconciledBy = actor, ReviewReason = request.Reason.Trim() });
            }
            AddAudit(tenant, "BankPaymentBatchItem", item.Id, response.Status.ToString(), actor,
                $"responseRow={response.Id}; amount={response.ConfirmedAmount}; bankRef={response.BankTransactionReference}; reviewerReason={request.Reason.Trim()}.");
        }
        await Db.SaveChangesAsync(ct);
        foreach (var periodId in createdPayrollPaymentPeriods)
        {
            var period = await Db.WorkerPayrollPeriods.SingleAsync(x => x.TenantId == tenant && x.Id == periodId, ct);
            period.TotalPaid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenant && x.PayrollPeriodId == periodId && x.Status == WorkerPaymentStatus.Posted)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var totalNet = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenant && x.PayrollPeriodId == periodId)
                .SumAsync(x => (decimal?)x.NetAmount, ct) ?? 0m;
            period.Status = period.TotalPaid >= totalNet ? WorkerPayrollStatus.Paid : WorkerPayrollStatus.PartiallyPaid;
            if (!Db.Database.IsSqlServer()) period.RowVersion = RandomNumberGenerator.GetBytes(8);
        }
        if (createdPayrollPaymentPeriods.Count > 0) await Db.SaveChangesAsync(ct);

        import.ReviewedBy = actor; import.ReviewedAtUtc = DateTimeOffset.UtcNow; import.ReviewReason = request.Reason.Trim(); Touch(import);
        var batchItems = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == batch.Id).ToListAsync(ct);
        var outstanding = batchItems.Any(x => x.Status is BankPaymentItemStatus.Reserved or BankPaymentItemStatus.Exported
            or BankPaymentItemStatus.Submitted or BankPaymentItemStatus.Pending or BankPaymentItemStatus.Uncertain);
        var anyReconciled = batchItems.Any(x => x.Status is BankPaymentItemStatus.Succeeded or BankPaymentItemStatus.Failed or BankPaymentItemStatus.Returned);
        if (!outstanding) batch.Status = BankPaymentBatchStatus.Reconciled;
        else if (anyReconciled) batch.Status = BankPaymentBatchStatus.PartiallyReconciled;
        else if (batch.Status == BankPaymentBatchStatus.Exported) batch.Status = BankPaymentBatchStatus.SubmittedToBank;
        Touch(batch);
        var hasExceptions = rows.Any(x => x.MatchStatus is BankResponseRowStatus.Unmatched or BankResponseRowStatus.Ambiguous or BankResponseRowStatus.Duplicate);
        import.Status = hasExceptions ? BankResponseImportStatus.PartiallyMatched
            : outstanding || rows.Any(x => x.Status is BankResponsePaymentStatus.Pending or BankResponsePaymentStatus.Uncertain)
                ? BankResponseImportStatus.ReadyForReview : BankResponseImportStatus.Reconciled;
        AddAudit(tenant, "BankPaymentResponseImport", import.Id, "ResponseReviewed", actor,
            $"batch={batch.BatchNumber}; status={import.Status}; reason={request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return await MapImportAsync(import, ct);
    }

    public async Task<BankPaymentResponseImportDetails> ConfirmLateSuccessAsync(Guid importId, Guid responseRowId,
        ReviewBankResponseImportRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsReconcile, ct);
        var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var import = await Db.BankPaymentResponseImports.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == importId, ct)
            ?? throw new OperationalOperationException("Response import was not found.");
        CheckVersion(import.RowVersion, request.ExpectedRowVersion);
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        if (settings.RequireSeparateResponseReviewer && import.ImportedBy == actor)
            throw new UnauthorizedAccessException("A different authorized user must approve this late bank confirmation.");
        var response = await Db.BankPaymentResponseRows.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.ImportId == import.Id && x.Id == responseRowId, ct)
            ?? throw new OperationalOperationException("Response row was not found in this import.");
        if (response.Status != BankResponsePaymentStatus.Success || !response.BatchItemId.HasValue
            || response.MatchStatus is not (BankResponseRowStatus.Ambiguous or BankResponseRowStatus.Matched))
            throw new OperationalOperationException("Choose an ambiguous successful response row matched to its original payment attempt.");
        var original = await Db.BankPaymentBatchItems.SingleAsync(x => x.TenantId == tenant
            && x.BatchId == import.BatchId && x.Id == response.BatchItemId.Value, ct);
        if (!await Db.BankPaymentReconciliations.AnyAsync(x => x.TenantId == tenant && x.BatchItemId == original.Id
            && (x.Result == BankResponsePaymentStatus.Failed || x.Result == BankResponsePaymentStatus.Returned), ct))
            throw new OperationalOperationException("This is not a late success for a previously confirmed failed or returned payment.");
        if (response.ConfirmedAmount is not > 0 || response.ConfirmedAmount > original.Amount
            || string.IsNullOrWhiteSpace(response.BankTransactionReference))
            throw new OperationalOperationException("Late success requires a positive confirmed amount within the original reservation and a bank transaction reference.");
        if (await Db.BankPaymentLateConfirmations.AnyAsync(x => x.TenantId == tenant && x.BatchItemId == original.Id, ct))
            throw new OperationalOperationException("A late confirmation has already been posted for this payment attempt.");

        var retries = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.RetryOfItemId == original.Id
            && x.ReservationStatus == BankPaymentReservationStatus.Active).ToListAsync(ct);
        foreach (var retry in retries)
        {
            var retryBatch = await Db.BankPaymentBatches.SingleAsync(x => x.TenantId == tenant && x.Id == retry.BatchId, ct);
            if (retryBatch.Status is not (BankPaymentBatchStatus.Draft or BankPaymentBatchStatus.ValidationFailed
                or BankPaymentBatchStatus.Validated or BankPaymentBatchStatus.PendingApproval or BankPaymentBatchStatus.Rejected
                or BankPaymentBatchStatus.Approved))
                throw new OperationalOperationException("A retry may already have been sent to the bank. The late confirmation remains an exception and no payment was posted.");
            var oldStatus = retryBatch.Status;
            retryBatch.Status = BankPaymentBatchStatus.Cancelled; Touch(retryBatch);
            retry.ReservationStatus = BankPaymentReservationStatus.Released; retry.Status = BankPaymentItemStatus.Cancelled; Touch(retry);
            AddApprovalHistory(retryBatch, "LateConfirmationCancelledUnsentRetry", oldStatus, retryBatch.Status, actor,
                $"Late bank success for original attempt {original.PaymentReference}; {request.Reason.Trim()}.");
        }

        var payable = await GetSourcePayableAsync(tenant, original.SourceType, original.SourceRecordId, ct);
        var cancelledRetryIds = retries.Select(x => x.Id).ToArray();
        var otherReservations = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.SourceType == original.SourceType
            && x.SourceRecordId == original.SourceRecordId && x.ReservationStatus == BankPaymentReservationStatus.Active
            && x.Id != original.Id && !cancelledRetryIds.Contains(x.Id))
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (response.ConfirmedAmount.Value > payable.Outstanding - otherReservations)
            throw new OperationalOperationException("Late confirmed amount overlaps another active reservation or exceeds the current source payable.");

        var sourcePaymentId = await PostConfirmedSourcePaymentAsync(tenant, actor,
            await Db.BankPaymentBatches.SingleAsync(x => x.TenantId == tenant && x.Id == original.BatchId, ct),
            original, response, new HashSet<Guid>(), ct);
        var paymentDate = response.ConfirmedPaymentDate ?? await GetTenantLocalBusinessDateAsync(tenant, ct);
        original.SourcePaymentId = sourcePaymentId; original.ConfirmedAmount = response.ConfirmedAmount;
        original.BankTransactionReference = response.BankTransactionReference.Trim();
        original.Status = BankPaymentItemStatus.Succeeded; original.ReservationStatus = BankPaymentReservationStatus.Consumed;
        original.FailureReason = null; Touch(original);
        Db.BankPaymentLateConfirmations.Add(new BankPaymentLateConfirmation { TenantId = tenant, BatchItemId = original.Id,
            ResponseRowId = response.Id, ConfirmedAmount = response.ConfirmedAmount.Value,
            BankTransactionReference = response.BankTransactionReference.Trim(), ConfirmedPaymentDate = paymentDate,
            SourcePaymentId = sourcePaymentId, ApprovedBy = actor, Reason = request.Reason.Trim() });
        response.MatchStatus = BankResponseRowStatus.Reconciled;
        import.ReviewedBy = actor; import.ReviewedAtUtc = DateTimeOffset.UtcNow; import.ReviewReason = request.Reason.Trim(); Touch(import);
        var remainingExceptions = await Db.BankPaymentResponseRows.CountAsync(x => x.TenantId == tenant && x.ImportId == import.Id
            && x.Id != response.Id && x.MatchStatus != BankResponseRowStatus.Reconciled, ct);
        import.Status = remainingExceptions == 0 ? BankResponseImportStatus.Reconciled : BankResponseImportStatus.PartiallyMatched;
        var originalBatch = await Db.BankPaymentBatches.SingleAsync(x => x.TenantId == tenant && x.Id == original.BatchId, ct);
        var originalBatchItems = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == originalBatch.Id).ToListAsync(ct);
        if (originalBatchItems.All(x => x.Status is BankPaymentItemStatus.Succeeded or BankPaymentItemStatus.Failed
                or BankPaymentItemStatus.Returned or BankPaymentItemStatus.Cancelled)) originalBatch.Status = BankPaymentBatchStatus.Reconciled;
        Touch(originalBatch);
        if (original.SourceType == BankPaymentSourceType.WorkerPayroll && original.WorkerPayrollPeriodId is Guid periodId)
        {
            var period = await Db.WorkerPayrollPeriods.SingleAsync(x => x.TenantId == tenant && x.Id == periodId, ct);
            period.TotalPaid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenant && x.PayrollPeriodId == periodId
                && x.Status == WorkerPaymentStatus.Posted).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var totalNet = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenant && x.PayrollPeriodId == periodId)
                .SumAsync(x => (decimal?)x.NetAmount, ct) ?? 0m;
            period.Status = period.TotalPaid >= totalNet ? WorkerPayrollStatus.Paid : WorkerPayrollStatus.PartiallyPaid;
            if (!Db.Database.IsSqlServer()) period.RowVersion = RandomNumberGenerator.GetBytes(8);
        }
        AddAudit(tenant, "BankPaymentLateConfirmation", original.Id, "LateBankSuccessApproved", actor,
            $"responseRow={response.Id}; prior attempt was failed/returned; amount={response.ConfirmedAmount:0.00}; bankRef={response.BankTransactionReference}; reason={request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return await MapImportAsync(import, ct);
    }

    private void MarkResponseAmbiguous(BankPaymentResponseRow row, string actor, Guid tenant, string reason)
    {
        row.MatchStatus = BankResponseRowStatus.Ambiguous; row.FailureReason = reason;
        AddAudit(tenant, "BankPaymentResponseRow", row.Id, "ManualReviewRequired", actor, reason);
    }

    private async Task<Guid> PostConfirmedSourcePaymentAsync(Guid tenant, string actor, BankPaymentBatch batch,
        BankPaymentBatchItem item, BankPaymentResponseRow response, HashSet<Guid> createdPayrollPaymentPeriods, CancellationToken ct)
    {
        var amount = response.ConfirmedAmount!.Value;
        var paymentDate = response.ConfirmedPaymentDate ?? await GetTenantLocalBusinessDateAsync(tenant, ct);
        var bankReference = response.BankTransactionReference!.Trim();
        if (item.SourceType == BankPaymentSourceType.FarmerSettlement)
        {
            var duplicate = await Db.FarmerPayments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == item.SourcePaymentIdempotencyKey, ct);
            if (duplicate is not null)
            {
                if (duplicate.SettlementId != item.FarmerSettlementId || duplicate.Amount != amount || duplicate.ReferenceNumber != bankReference)
                    throw new OperationalOperationException("Source farmer payment idempotency key conflicts with an existing payment.");
                return duplicate.Id;
            }
            var settlement = await Db.FarmerSettlements.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == item.FarmerSettlementId
                && x.Status == FarmerSettlementStatus.Finalized && x.IsCurrent, ct)
                ?? throw new OperationalOperationException("Finalized settlement was reversed or is no longer payable.");
            var addenda = await Db.FarmerSettlementAddenda.Where(x => x.TenantId == tenant && x.SettlementId == settlement.Id
                && x.Status == FarmerSettlementAddendumStatus.Approved).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var farmerPaid = await Db.FarmerPayments.Where(x => x.TenantId == tenant && x.SettlementId == settlement.Id)
                .SumAsync(x => (decimal?)(x.Amount - x.ReversedAmount), ct) ?? 0m;
            var payable = settlement.TotalMilkAmount + addenda - settlement.AdvanceRecoveryAmount - settlement.FarmerCreditRecoveryAmount - farmerPaid;
            if (amount > payable) throw new OperationalOperationException("Confirmed bank amount exceeds the current farmer settlement outstanding balance.");
            var paymentId = Guid.NewGuid();
            var ledger = new FarmerLedgerEntry { TenantId = tenant, FarmerId = settlement.FarmerId, EntryDate = paymentDate,
                EntryType = FarmerLedgerEntryType.Payment, SourceType = FarmerLedgerSourceType.Payment, SourceId = paymentId,
                DebitAmount = amount, Description = "Confirmed bank settlement payment", PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor };
            var payment = new FarmerPayment { Id = paymentId, TenantId = tenant, FarmerId = settlement.FarmerId,
                SettlementId = settlement.Id, FarmerLedgerEntryId = ledger.Id, IdempotencyKey = item.SourcePaymentIdempotencyKey,
                PaymentDate = paymentDate, Amount = amount, PaymentMethod = FarmerPaymentMethod.BankTransfer,
                ReferenceNumber = bankReference, Remarks = $"Bank batch {batch.BatchNumber}; item {item.PaymentReference}.",
                RecordedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
            if (!Db.Database.IsSqlServer()) payment.RowVersion = RandomNumberGenerator.GetBytes(8);
            Db.FarmerLedgerEntries.Add(ledger); Db.FarmerPayments.Add(payment);
            AddAudit(tenant, "FarmerPayment", payment.Id, "ConfirmedBankPaymentPosted", actor,
                $"settlement={settlement.Id}; bankBatch={batch.BatchNumber}; amount={amount:0.00}; bankRef={bankReference}.");
            return payment.Id;
        }

        var priorPayrollPayment = await Db.WorkerPayrollPayments.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.IdempotencyKey == item.SourcePaymentIdempotencyKey, ct);
        if (priorPayrollPayment is not null)
        {
            if (priorPayrollPayment.PayrollPeriodId != item.WorkerPayrollPeriodId || priorPayrollPayment.WorkerId != item.BeneficiaryId
                || priorPayrollPayment.Amount != amount || priorPayrollPayment.PaymentReference != bankReference)
                throw new OperationalOperationException("Source payroll payment idempotency key conflicts with an existing payment.");
            return priorPayrollPayment.Id;
        }
        var period = await Db.WorkerPayrollPeriods.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == item.WorkerPayrollPeriodId
            && (x.Status == WorkerPayrollStatus.Approved || x.Status == WorkerPayrollStatus.PartiallyPaid), ct)
            ?? throw new OperationalOperationException("Approved worker payroll snapshot is no longer payable.");
        if (!await Db.WorkerPayrollApprovals.AnyAsync(x => x.TenantId == tenant && x.PayrollPeriodId == period.Id, ct))
            throw new OperationalOperationException("Approved payroll snapshot is missing.");
        var line = await Db.WorkerPayrollLines.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == item.WorkerPayrollLineId
            && x.PayrollPeriodId == period.Id && x.WorkerId == item.BeneficiaryId, ct)
            ?? throw new OperationalOperationException("Approved payroll line was not found.");
        var workerPaid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenant && x.PayrollPeriodId == period.Id
            && x.WorkerId == item.BeneficiaryId && x.Status == WorkerPaymentStatus.Posted).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (amount > line.NetAmount - workerPaid) throw new OperationalOperationException("Confirmed bank amount exceeds the worker payroll outstanding balance.");
        var payrollPayment = new WorkerPayrollPayment { TenantId = tenant, PayrollPeriodId = period.Id, WorkerId = item.BeneficiaryId,
            IdempotencyKey = item.SourcePaymentIdempotencyKey, Amount = amount, Method = WorkerPaymentMethod.BankTransfer,
            PaymentReference = bankReference, PaymentDate = paymentDate, RecordedBy = actor };
        if (!Db.Database.IsSqlServer()) payrollPayment.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.WorkerPayrollPayments.Add(payrollPayment);
        createdPayrollPaymentPeriods.Add(period.Id);
        AddAudit(tenant, "WorkerPayrollPayment", payrollPayment.Id, "ConfirmedBankPayrollPaymentPosted", actor,
            $"period={period.Id}; worker={item.BeneficiaryId}; bankBatch={batch.BatchNumber}; amount={amount:0.00}; bankRef={bankReference}.");
        // The period roll-up is recomputed after all items in this response are inserted.
        return payrollPayment.Id;
    }

    private async Task<BankPaymentResponseImportDetails> MapImportAsync(BankPaymentResponseImport import, CancellationToken ct)
    {
        var rows = await (from response in Db.BankPaymentResponseRows.AsNoTracking()
            join item in Db.BankPaymentBatchItems.AsNoTracking() on new { TenantId = response.TenantId, Id = response.BatchItemId }
                equals new { item.TenantId, Id = (Guid?)item.Id } into matchedItems
            from item in matchedItems.DefaultIfEmpty()
            where response.TenantId == import.TenantId && response.ImportId == import.Id
            orderby response.RowNumber
            select new BankPaymentResponseRowDetails(response.Id, response.RowNumber, response.PaymentReference,
                response.BankTransactionReference, response.ConfirmedAmount, response.Status, response.ConfirmedPaymentDate,
                response.MatchStatus, response.ResolvedPaymentReference, item == null ? null : item.BeneficiaryNameSnapshot,
                item == null ? null : item.Amount, response.FailureReason))
            .ToListAsync(ct);
        return new(import.Id, import.BatchId, import.ArtifactId, import.Status, import.ImportedBy, import.ImportedAtUtc,
            import.ReviewedBy, import.ReviewedAtUtc, Version(import.RowVersion), rows);
    }

    private static List<ParsedBankRow> ParseResponseRows(byte[] bytes, BankExportTemplateVersion template,
        BankResponseColumnMapping map)
    {
        var records = template.FileFormat == BankExportFileFormat.Csv
            ? ParseCsv(Encoding.GetEncoding(template.EncodingName).GetString(bytes))
            : ParseXlsx(bytes);
        if (records.Count < 2) throw new OperationalOperationException("Bank response must include a header row and payment rows.");
        var headers = records[0].Select(x => x.Trim()).ToArray();
        if (headers.Length is < 4 or > 64 || headers.Any(x => x.Length > 80))
            throw new OperationalOperationException("Bank response must have 4–64 columns and headers up to 80 characters.");
        if (headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Length)
            throw new OperationalOperationException("Bank response has duplicate column headers.");
        var required = new[] { map.PaymentReferenceHeader, map.BankTransactionReferenceHeader, map.AmountHeader, map.StatusHeader };
        var missing = required.Where(x => !headers.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (missing.Length > 0) throw new OperationalOperationException("Bank response is missing required mapped columns: " + string.Join(", ", missing));
        var result = new List<ParsedBankRow>();
        for (var rowIndex = 1; rowIndex < records.Count; rowIndex++)
        {
            var record = records[rowIndex];
            if (record.All(string.IsNullOrWhiteSpace)) continue;
            if (record.Length > headers.Length)
                throw new OperationalOperationException($"Bank response row {rowIndex + 1} has more fields than its header row.");
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var index = 0; index < headers.Length; index++) values[headers[index]] = index < record.Length ? record[index].Trim() : "";
            if (result.Count >= 10_000 || values.Values.Any(x => x.Length > 3000))
                throw new OperationalOperationException("Bank response exceeds the 10,000-row or 3,000-character field limit.");
            var rowNumber = rowIndex + 1;
            var json = JsonSerializer.Serialize(values);
            result.Add(new ParsedBankRow(rowNumber, values, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rowNumber + "\n" + json)))));
        }
        return result;
    }

    private static List<string[]> ParseXlsx(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes); using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.FirstOrDefault() ?? throw new OperationalOperationException("XLSX response has no worksheets.");
        var used = sheet.RangeUsed() ?? throw new OperationalOperationException("XLSX response sheet is empty.");
        var firstRow = used.RangeAddress.FirstAddress.RowNumber; var lastRow = used.RangeAddress.LastAddress.RowNumber;
        var firstCol = used.RangeAddress.FirstAddress.ColumnNumber; var lastCol = used.RangeAddress.LastAddress.ColumnNumber;
        var records = new List<string[]>();
        for (var row = firstRow; row <= lastRow; row++)
        {
            var values = new string[lastCol - firstCol + 1];
            for (var col = firstCol; col <= lastCol; col++) values[col - firstCol] = sheet.Cell(row, col).GetFormattedString(CultureInfo.InvariantCulture);
            records.Add(values);
        }
        return records;
    }

    private static List<string[]> ParseCsv(string text)
    {
        var rows = new List<string[]>(); var fields = new List<string>(); var field = new StringBuilder(); var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
            }
            else if (c == '"' && field.Length == 0) quoted = true;
            else if (c == ',') { fields.Add(field.ToString()); field.Clear(); }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                fields.Add(field.ToString()); field.Clear(); rows.Add(fields.ToArray()); fields.Clear();
            }
            else field.Append(c);
        }
        if (quoted) throw new OperationalOperationException("CSV response contains an unterminated quoted field.");
        if (field.Length > 0 || fields.Count > 0) { fields.Add(field.ToString()); rows.Add(fields.ToArray()); }
        return rows;
    }

    private static BankResponsePaymentStatus MapResponseStatus(string value, BankResponseColumnMapping map)
    {
        if (string.Equals(value, map.SuccessValue, StringComparison.OrdinalIgnoreCase)) return BankResponsePaymentStatus.Success;
        if (string.Equals(value, map.FailureValue, StringComparison.OrdinalIgnoreCase)) return BankResponsePaymentStatus.Failed;
        if (string.Equals(value, map.ReturnedValue, StringComparison.OrdinalIgnoreCase)) return BankResponsePaymentStatus.Returned;
        if (string.Equals(value, map.PendingValue, StringComparison.OrdinalIgnoreCase)) return BankResponsePaymentStatus.Pending;
        return BankResponsePaymentStatus.Uncertain;
    }

    private static DateOnly? ParsePaymentDate(Dictionary<string, string> row, BankResponseColumnMapping map)
    {
        if (string.IsNullOrWhiteSpace(map.PaymentDateHeader) || !row.TryGetValue(map.PaymentDateHeader, out var value) || string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParseExact(value, map.PaymentDateFormat ?? "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        return DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ? date : null;
    }
}
