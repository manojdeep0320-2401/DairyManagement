using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize, Route("api/v1/bank-payments")]
[DairyManagement.Core.Security.SaasFeature("BANK_PAYMENTS")]
public sealed class BankPaymentsController(IBankPaymentManagementService payments) : ControllerBase
{
    [HttpGet("beneficiaries")]
    public async Task<IActionResult> Beneficiaries([FromQuery] BankBeneficiaryType? type, [FromQuery] Guid? beneficiaryId, CancellationToken ct)
        => await ExecuteAsync(() => payments.GetBeneficiariesAsync(type, beneficiaryId, ct));

    [HttpGet("beneficiaries/choices")]
    public async Task<IActionResult> BeneficiaryChoices([FromQuery] BankBeneficiaryType type, CancellationToken ct)
        => await ExecuteAsync(() => payments.GetBeneficiaryChoicesAsync(type, ct));

    [HttpPost("beneficiaries")]
    public async Task<IActionResult> CreateBeneficiary([FromBody] UpsertBeneficiaryBankAccountRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.SaveBeneficiaryAccountAsync(null, request, ct), StatusCodes.Status201Created);

    [HttpPut("beneficiaries/{id:guid}")]
    public async Task<IActionResult> UpdateBeneficiary(Guid id, [FromBody] UpsertBeneficiaryBankAccountRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.SaveBeneficiaryAccountAsync(id, request, ct));

    [HttpPatch("beneficiaries/{id:guid}/status")]
    public async Task<IActionResult> ChangeBeneficiaryStatus(Guid id, [FromBody] ChangeBankAccountStatusRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ChangeBeneficiaryBankAccountStatusAsync(id, request, ct));

    [HttpGet("beneficiaries/{id:guid}/history")]
    public async Task<IActionResult> AccountHistory(Guid id, CancellationToken ct)
        => await ExecuteAsync(() => payments.GetBeneficiaryAccountHistoryAsync(id, ct));

    [HttpGet("payables")]
    public async Task<IActionResult> EligiblePayables([FromQuery] BankPaymentSourceType sourceType, CancellationToken ct)
        => await ExecuteAsync(() => payments.GetEligiblePayablesAsync(sourceType, ct));

    [HttpGet("batches")]
    public async Task<IActionResult> Batches([FromQuery] BankPaymentBatchStatus? status, [FromQuery] BankPaymentSourceType? sourceType,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => await ExecuteAsync(() => payments.SearchBatchesAsync(status, sourceType, page, pageSize, ct));

    [HttpPost("batches")]
    public async Task<IActionResult> CreateBatch([FromBody] CreateBankPaymentBatchRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.CreateBatchAsync(request, ct), StatusCodes.Status201Created);

    [HttpGet("batches/{id:guid}")]
    public async Task<IActionResult> Batch(Guid id, CancellationToken ct)
    {
        try { var row = await payments.GetBatchAsync(id, ct); return row is null ? NotFound() : Ok(row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpPost("batches/{id:guid}/validate")]
    public async Task<IActionResult> ValidateBatch(Guid id, [FromBody] ValidateBankBatchRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ValidateBatchAsync(id, request.ExpectedRowVersion, ct));

    [HttpPost("batches/{id:guid}/request-approval")]
    public async Task<IActionResult> RequestApproval(Guid id, [FromBody] BankPaymentBatchActionRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.RequestApprovalAsync(id, request, ct));

    [HttpPost("batches/{id:guid}/approve")]
    public async Task<IActionResult> ApproveBatch(Guid id, [FromBody] BankPaymentBatchActionRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ApproveBatchAsync(id, request, ct));

    [HttpPost("batches/{id:guid}/reject")]
    public async Task<IActionResult> RejectBatch(Guid id, [FromBody] BankPaymentBatchActionRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.RejectBatchAsync(id, request, ct));

    [HttpPost("batches/{id:guid}/cancel")]
    public async Task<IActionResult> CancelBatch(Guid id, [FromBody] BankPaymentBatchActionRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.CancelBatchAsync(id, request, ct));

    [HttpPost("batches/{id:guid}/export")]
    public async Task<IActionResult> ExportBatch(Guid id, [FromBody] ExportBankBatchRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ExportBatchAsync(id, request.TemplateVersionId, request.ExpectedRowVersion, ct));

    [HttpGet("artifacts/{id:guid}")]
    public async Task<IActionResult> DownloadArtifact(Guid id, CancellationToken ct)
    {
        try { var file = await payments.DownloadArtifactAsync(id, ct); return file is null ? NotFound() : File(file.Content, file.ContentType, file.FileName); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("batches/{id:guid}/mark-submitted")]
    public async Task<IActionResult> MarkSubmitted(Guid id, [FromBody] RecordBankSubmissionRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.RecordSubmissionAsync(id, request, ct));

    [HttpPost("responses/import")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> ImportResponse([FromForm] ImportBankResponseForm form, CancellationToken ct)
    {
        if (form.File is null || form.File.Length == 0) return BadRequest(new { message = "Select a non-empty bank response file." });
        await using var stream = form.File.OpenReadStream();
        return await ExecuteAsync(() => payments.ImportResponseAsync(form.BatchId, form.TemplateVersionId, form.File.FileName, stream, ct), StatusCodes.Status201Created);
    }

    [HttpGet("responses/{id:guid}")]
    public async Task<IActionResult> ResponseImport(Guid id, CancellationToken ct)
    {
        try { var row = await payments.GetResponseImportAsync(id, ct); return row is null ? NotFound() : Ok(row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("responses/{id:guid}/reconcile")]
    public async Task<IActionResult> Reconcile(Guid id, [FromBody] ReviewBankResponseImportRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ReconcileResponseAsync(id, request, ct));

    [HttpPost("responses/{importId:guid}/rows/{rowId:guid}/resolve")]
    public async Task<IActionResult> ResolveResponseRow(Guid importId, Guid rowId,
        [FromBody] ResolveBankResponseRowRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ResolveResponseRowAsync(importId, rowId, request, ct));

    [HttpPost("responses/{importId:guid}/rows/{rowId:guid}/confirm-late-success")]
    public async Task<IActionResult> ConfirmLateSuccess(Guid importId, Guid rowId,
        [FromBody] ReviewBankResponseImportRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.ConfirmLateSuccessAsync(importId, rowId, request, ct));

    [HttpPost("items/{id:guid}/request-retry")]
    public async Task<IActionResult> RequestRetry(Guid id, [FromBody] RetryBankPaymentRequest request, CancellationToken ct)
    {
        var command = new CreateBankPaymentRetryRequest(id, request.BankAccountId, request.Reason, request.IdempotencyKey);
        return await ExecuteAsync(() => payments.RetryFailedItemAsync(command, ct), StatusCodes.Status201Created);
    }

    [HttpPost("items/{id:guid}/approve-retry")]
    public async Task<IActionResult> ApproveRetry(Guid id, [FromBody] BankPaymentBatchActionRequest request, CancellationToken ct)
    {
        try
        {
            var retry = await payments.GetRetryBatchForFailedItemAsync(id, ct);
            return retry is null ? NotFound() : Ok(await payments.ApproveBatchAsync(retry.Id, request, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpGet("templates")]
    public async Task<IActionResult> Templates(CancellationToken ct)
        => await ExecuteAsync(() => payments.GetTemplatesAsync(ct));

    [HttpPost("templates")]
    public async Task<IActionResult> CreateTemplate([FromBody] CreateBankExportTemplateRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.CreateTemplateAsync(request, ct), StatusCodes.Status201Created);

    [HttpPost("templates/{versionId:guid}/verify")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> VerifyTemplate(Guid versionId, [FromForm] VerifyBankTemplateForm form, CancellationToken ct)
    {
        if (form.Evidence is null || form.Evidence.Length == 0) return BadRequest(new { message = "Select bank-provided specification evidence." });
        await using var stream = form.Evidence.OpenReadStream();
        return await ExecuteAsync(() => payments.VerifyTemplateAsync(versionId, new(form.Reason, form.ExpectedSha256), form.Evidence.FileName, stream, ct));
    }

    [HttpGet("reports/summary")]
    public async Task<IActionResult> Summary(CancellationToken ct) => await ExecuteAsync(() => payments.GetDashboardSummaryAsync(ct));

    [HttpGet("reports/failures")]
    public async Task<IActionResult> Failures([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => await ExecuteAsync(() => payments.GetFailuresAsync(page, pageSize, ct));

    [HttpGet("reports/banks")]
    public async Task<IActionResult> BankTotals(CancellationToken ct) => await ExecuteAsync(() => payments.GetBankTotalsAsync(ct));

    [HttpGet("history")]
    public async Task<IActionResult> History([FromQuery] BankPaymentSourceType? sourceType, [FromQuery] BankPaymentItemStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => await ExecuteAsync(() => payments.GetPaymentHistoryAsync(sourceType, status, page, pageSize, ct));

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct) => await ExecuteAsync(() => payments.GetSettingsAsync(ct));

    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateBankPaymentSettingsRequest request, CancellationToken ct)
        => await ExecuteAsync(() => payments.UpdateSettingsAsync(request, ct));

    private async Task<IActionResult> ExecuteAsync<T>(Func<Task<T>> action, int successStatus = StatusCodes.Status200OK)
    {
        try
        {
            var result = await action();
            return successStatus == StatusCodes.Status201Created ? StatusCode(successStatus, result) : Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException exception) { return Conflict(new { message = exception.Message }); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }
}

public sealed record ValidateBankBatchRequest(string ExpectedRowVersion);
public sealed record ExportBankBatchRequest(Guid TemplateVersionId, string ExpectedRowVersion);
public sealed record ImportBankResponseForm(Guid BatchId, Guid TemplateVersionId, IFormFile? File);
public sealed record RetryBankPaymentRequest(Guid FailedItemId, Guid BankAccountId, string Reason, Guid IdempotencyKey);
public sealed record VerifyBankTemplateForm(string Reason, string ExpectedSha256, IFormFile? Evidence);
