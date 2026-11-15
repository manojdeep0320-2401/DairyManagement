using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Roles = DairyRoles.Owner + "," + DairyRoles.Manager)]
[DairyManagement.Core.Security.SaasFeature("BANK_PAYMENTS")]
public sealed class BankPaymentsController(IBankPaymentManagementService payments) : Controller
{
    private CancellationToken Ct => HttpContext.RequestAborted;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        try
        {
            ViewBag.Batches = (await payments.SearchBatchesAsync(null, null, 1, 25, Ct)).Items;
            try { ViewBag.Summary = await payments.GetDashboardSummaryAsync(Ct); }
            catch (UnauthorizedAccessException) { ViewBag.Summary = null; }
            return View();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> ApprovalQueue(int page = 1)
    {
        try { return View((await payments.SearchBatchesAsync(BankPaymentBatchStatus.PendingApproval, null, page, 50, Ct)).Items); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Accounts(BankBeneficiaryType? type)
    {
        try { ViewBag.Type = type; return View(await payments.GetBeneficiariesAsync(type, null, Ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> CreateAccount(BankBeneficiaryType type)
    {
        try
        {
            var form = new BankAccountForm { BeneficiaryType = type };
            ViewBag.Beneficiaries = await payments.GetBeneficiaryChoicesAsync(type, Ct);
            return View(form);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Accounts)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAccount(BankAccountForm form)
    {
        if (!ModelState.IsValid)
        {
            try { ViewBag.Beneficiaries = await payments.GetBeneficiaryChoicesAsync(form.BeneficiaryType, Ct); }
            catch (UnauthorizedAccessException) { return Forbid(); }
            return View(form);
        }
        try
        {
            await payments.SaveBeneficiaryAccountAsync(null, new(form.BeneficiaryType, form.BeneficiaryId, form.AccountHolderName,
                form.BankName, form.AccountNumber, form.IFSC, form.AccountType, form.IsPrimary, form.IsActive, form.Reason), Ct);
            TempData["Status"] = "Beneficiary bank account saved. Only the last four digits are displayed in the account list.";
            return RedirectToAction(nameof(Accounts));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); ViewBag.Beneficiaries = await payments.GetBeneficiaryChoicesAsync(form.BeneficiaryType, Ct); return View(form); }
    }

    [HttpGet]
    public async Task<IActionResult> AccountHistory(Guid id)
    {
        try { ViewBag.AccountId = id; return View(await payments.GetBeneficiaryAccountHistoryAsync(id, Ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeAccountStatus(Guid id, ChangeBankAccountStatusRequest request)
    {
        try { await payments.ChangeBeneficiaryBankAccountStatusAsync(id, request, Ct); TempData["Status"] = request.IsActive ? "Bank account reactivated." : "Bank account deactivated."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Accounts));
    }

    [HttpGet]
    public async Task<IActionResult> CreateBatch(BankPaymentSourceType sourceType = BankPaymentSourceType.FarmerSettlement)
    {
        try { return View(await BuildBatchFormAsync(sourceType)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Index)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBatch(BankBatchCreateForm form)
    {
        var selected = form.Items.Where(x => x.Selected && x.Amount > 0).ToArray();
        if (selected.Length == 0) ModelState.AddModelError(string.Empty, "Select at least one payable and enter a positive amount.");
        if (!ModelState.IsValid)
        {
            try { form.Payables = await payments.GetEligiblePayablesAsync(form.SourceType, Ct); }
            catch (UnauthorizedAccessException) { return Forbid(); }
            return View(form);
        }
        try
        {
            var request = new CreateBankPaymentBatchRequest(Guid.NewGuid(), form.SourceType, form.BatchDate,
                selected.Select(x => new CreateBankPaymentBatchItemRequest(x.SourceRecordId, x.BankAccountId, x.Amount)).ToArray(), form.Reason);
            var result = await payments.CreateBatchAsync(request, Ct);
            TempData["Status"] = "Batch created and payable funds reserved. Run validation before requesting approval.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); form.Payables = await payments.GetEligiblePayablesAsync(form.SourceType, Ct); return View(form); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        try
        {
            var result = await payments.GetBatchAsync(id, Ct);
            if (result is null) return NotFound();
            ViewBag.Templates = await payments.GetTemplatesAsync(Ct);
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ValidateBatch(Guid id, string expectedRowVersion)
    {
        try
        {
            var result = await payments.ValidateBatchAsync(id, expectedRowVersion, Ct);
            TempData[result.Errors.Count == 0 ? "Status" : "Error"] = result.Errors.Count == 0
                ? "Validation passed. Send this batch for approval." : string.Join(" ", result.Errors);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> RequestApproval(Guid id, BankPaymentBatchActionRequest request) => RunBatchActionAsync(id, request, payments.RequestApprovalAsync, "Batch sent to the approval queue.");
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Approve(Guid id, BankPaymentBatchActionRequest request) => RunBatchActionAsync(id, request, payments.ApproveBatchAsync, "Batch approved. It can now be exported using a verified template.");
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Reject(Guid id, BankPaymentBatchActionRequest request) => RunBatchActionAsync(id, request, payments.RejectBatchAsync, "Batch rejected and its reservation released.");
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Cancel(Guid id, BankPaymentBatchActionRequest request) => RunBatchActionAsync(id, request, payments.CancelBatchAsync, "Batch cancelled and its reservation released.");

    private async Task<IActionResult> RunBatchActionAsync(Guid id, BankPaymentBatchActionRequest request,
        Func<Guid, BankPaymentBatchActionRequest, CancellationToken, Task<BankPaymentBatchDetails>> action, string success)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Enter a reason and reload the current batch version."; return RedirectToAction(nameof(Details), new { id }); }
        try { await action(id, request, Ct); TempData["Status"] = success; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Export(Guid id, Guid templateVersionId, string expectedRowVersion)
    {
        try { var artifact = await payments.ExportBatchAsync(id, templateVersionId, expectedRowVersion, Ct); TempData["Status"] = "Verified-template export generated. It is not a payment confirmation."; return RedirectToAction(nameof(Download), new { id = artifact.Id }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Details), new { id }); }
    }

    [HttpGet]
    public async Task<IActionResult> Download(Guid id)
    {
        try { var file = await payments.DownloadArtifactAsync(id, Ct); return file is null ? NotFound() : File(file.Content, file.ContentType, file.FileName); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Index)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkSubmitted(Guid id, RecordBankSubmissionRequest request)
    {
        try { await payments.RecordSubmissionAsync(id, request, Ct); TempData["Status"] = "Manual bank submission recorded. Payment remains unconfirmed until a trusted bank response is reconciled."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> ImportResponse(Guid batchId)
    {
        try { await LoadImportListsAsync(); return View(new BankResponseImportForm { BatchId = batchId }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportResponse(BankResponseImportForm form)
    {
        if (form.BatchId == Guid.Empty) ModelState.AddModelError(nameof(form.BatchId), "Choose a batch that was submitted to the bank.");
        if (form.TemplateVersionId == Guid.Empty) ModelState.AddModelError(nameof(form.TemplateVersionId), "Choose a verified response template.");
        if (!ModelState.IsValid || form.File is null || form.File.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "Choose a non-empty bank response file.");
            await LoadImportListsAsync(); return View(form);
        }
        try
        {
            await using var stream = form.File.OpenReadStream();
            var result = await payments.ImportResponseAsync(form.BatchId, form.TemplateVersionId, form.File.FileName, stream, Ct);
            TempData["Status"] = "Response file staged. A separate authorized reviewer must reconcile confirmed results.";
            return RedirectToAction(nameof(ImportDetails), new { id = result.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); await LoadImportListsAsync(); return View(form); }
    }

    [HttpGet]
    public async Task<IActionResult> ImportDetails(Guid id)
    {
        try
        {
            var batch = await payments.SearchBatchesAsync(null, null, 1, 100, Ct);
            ViewBag.BatchNames = batch.Items.ToDictionary(x => x.Id, x => x.BatchNumber);
            var result = await payments.GetResponseImportAsync(id, Ct);
            if (result is null) return NotFound();
            ViewBag.Batch = await payments.GetBatchAsync(result.BatchId, Ct);
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reconcile(Guid id, ReviewBankResponseImportRequest request)
    {
        try { await payments.ReconcileResponseAsync(id, request, Ct); TempData["Status"] = "Response reviewed. Only confirmed successful rows were posted to their source ledgers."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ImportDetails), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveResponseRow(Guid id, Guid rowId, ResolveBankResponseRowRequest request)
    {
        try { await payments.ResolveResponseRowAsync(id, rowId, request, Ct); TempData["Status"] = "Response exception mapped to a batch item. Original imported bank artifact and row were preserved."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ImportDetails), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmLateSuccess(Guid id, Guid rowId, ReviewBankResponseImportRequest request)
    {
        try { await payments.ConfirmLateSuccessAsync(id, rowId, request, Ct); TempData["Status"] = "Late bank success approved and posted once. Any unsent retry draft was cancelled."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(ImportDetails), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Templates()
    {
        try { ViewBag.Templates = await payments.GetTemplatesAsync(Ct); return View(new BankTemplateForm()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTemplate(BankTemplateForm form)
    {
        try
        {
            var columns = JsonSerializer.Deserialize<List<BankExportColumnMapping>>(form.ColumnMappingsJson) ?? [];
            var response = JsonSerializer.Deserialize<BankResponseColumnMapping>(form.ResponseMappingsJson)
                ?? throw new JsonException("Response mapping must be a JSON object.");
            var request = new CreateBankExportTemplateRequest(form.TemplateCode, form.BankName, form.SourceType, form.FileFormat,
                form.EncodingName, form.DateFormat, form.AmountFormat, columns, response, form.SpecificationReference,
                form.SpecificationSha256, form.Reason, form.TemplateId);
            await payments.CreateTemplateAsync(request, Ct);
            TempData["Status"] = "Template version created as disabled draft. Upload and independently verify the real bank specification before use.";
            return RedirectToAction(nameof(Templates));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception exception) when (exception is OperationalOperationException or JsonException)
        { ModelState.AddModelError(string.Empty, exception.Message); ViewBag.Templates = await payments.GetTemplatesAsync(Ct); return View("Templates", form); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyTemplate(BankTemplateEvidenceForm form)
    {
        if (!ModelState.IsValid || form.Evidence is null || form.Evidence.Length == 0)
        { TempData["Error"] = "Select a bank-provided sample or specification and enter its SHA-256 checksum."; return RedirectToAction(nameof(Templates)); }
        try { await using var stream = form.Evidence.OpenReadStream(); await payments.VerifyTemplateAsync(form.VersionId,
                new(form.Reason, form.ExpectedSha256), form.Evidence.FileName, stream, Ct); TempData["Status"] = "Template evidence verified and the version enabled."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Templates));
    }

    [HttpGet]
    public async Task<IActionResult> Failures(int page = 1)
    {
        try { ViewBag.Accounts = await payments.GetBeneficiariesAsync(null, null, Ct); return View(await payments.GetFailuresAsync(page, 50, Ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Reports()
    {
        try
        {
            ViewBag.Summary = await payments.GetDashboardSummaryAsync(Ct);
            ViewBag.BankTotals = await payments.GetBankTotalsAsync(Ct);
            return View(await payments.GetFailuresAsync(1, 50, Ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> History(BankPaymentSourceType? sourceType, BankPaymentItemStatus? status, int page = 1)
    {
        try { return View(await payments.GetPaymentHistoryAsync(sourceType, status, page, 50, Ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(Guid failedItemId, Guid bankAccountId, string reason)
    {
        try
        {
            var result = await payments.RetryFailedItemAsync(new(failedItemId, bankAccountId, reason, Guid.NewGuid()), Ct);
            TempData["Status"] = "A new draft retry batch was created. Validate and approve it before export.";
            return RedirectToAction(nameof(Details), new { id = result.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { TempData["Error"] = exception.Message; return RedirectToAction(nameof(Failures)); }
    }

    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        try { var row = await payments.GetSettingsAsync(Ct); return View(new BankPaymentSettingsForm { RequireMakerChecker = row.RequireMakerChecker,
            RequireSeparateResponseReviewer = row.RequireSeparateResponseReviewer, ArtifactRetentionDays = row.ArtifactRetentionDays,
            CurrencyCode = row.CurrencyCode, ExpectedRowVersion = row.RowVersion }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(BankPaymentSettingsForm form)
    {
        try
        {
            if (!ModelState.IsValid) return View(form);
            await payments.UpdateSettingsAsync(new(form.RequireMakerChecker, form.RequireSeparateResponseReviewer,
                form.ArtifactRetentionDays, form.CurrencyCode, form.ExpectedRowVersion), Ct);
            TempData["Status"] = "Bank-payment settings saved."; return RedirectToAction(nameof(Index));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { ModelState.AddModelError(string.Empty, exception.Message); return View(form); }
    }

    private async Task<BankBatchCreateForm> BuildBatchFormAsync(BankPaymentSourceType sourceType)
    {
        var payables = await payments.GetEligiblePayablesAsync(sourceType, Ct);
        return new BankBatchCreateForm { SourceType = sourceType, BatchDate = DateOnly.FromDateTime(DateTime.UtcNow), Payables = payables,
            Items = payables.Select(x => new BankBatchCreateLineForm { SourceRecordId = x.SourceRecordId,
                BankAccountId = x.BankAccounts.FirstOrDefault(a => a.IsPrimary)?.Id ?? x.BankAccounts.FirstOrDefault()?.Id ?? Guid.Empty,
                Amount = x.OutstandingAmount }).ToList() };
    }

    private async Task LoadImportListsAsync()
    {
        ViewBag.Templates = await payments.GetTemplatesAsync(Ct);
        ViewBag.Batches = (await payments.SearchBatchesAsync(null, null, 1, 100, Ct)).Items
            .Where(x => x.Status is BankPaymentBatchStatus.SubmittedToBank or BankPaymentBatchStatus.PartiallyReconciled or BankPaymentBatchStatus.Reconciled)
            .ToArray();
    }
}
