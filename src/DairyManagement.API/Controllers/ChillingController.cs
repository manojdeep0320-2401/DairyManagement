using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.AccessChillingCentres)]
[Route("api/v1/chilling")]
[DairyManagement.Core.Security.SaasFeature("CHILLING_CENTRES")]
public sealed class ChillingController(IChillingOperationsService chilling, IReportExportService exports) : ControllerBase
{
    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct) => await Run(() => chilling.GetSettingsAsync(ct));

    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSettings(TenantChillingSettingsRequest request, CancellationToken ct) =>
        await Run(() => chilling.UpdateSettingsAsync(request, ct));

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard([FromQuery] DateOnly? date, CancellationToken ct) =>
        await Run(() => chilling.GetDashboardAsync(date ?? DateOnly.FromDateTime(DateTime.UtcNow), ct));

    [HttpGet("stock")]
    public async Task<IActionResult> Stock([FromQuery] Guid? centreId, CancellationToken ct) =>
        await Run(() => chilling.GetStockAsync(centreId, ct));

    [HttpGet("reports/stock")]
    public async Task<IActionResult> StockReport([FromQuery] Guid? centreId, [FromQuery] Guid? tankId, CancellationToken ct) =>
        await Run(() => chilling.ReconcileAsync(centreId, tankId, ct));

    [HttpGet("reports/losses")]
    public async Task<IActionResult> LossReport([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? centreId, CancellationToken ct) => await Run(() => chilling.GetReportAsync(from, to, centreId, ct));

    [HttpGet("reports/export")]
    public async Task<IActionResult> Export([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? centreId, [FromQuery] string format = "csv", CancellationToken ct = default)
    {
        try { var file = await exports.ExportChillingAsync(from, to, centreId, format, ct); return File(file.Content, file.ContentType, file.FileName); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts([FromQuery] Guid? centreId, CancellationToken ct) =>
        await Run(() => chilling.GetAlertsAsync(centreId, ct));

    [HttpGet("receipts")]
    public async Task<IActionResult> Receipts([FromQuery] Guid? centreId, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        await Run(() => chilling.SearchReceiptsAsync(centreId, from, to, page, pageSize, ct));

    [HttpPost("receipts")]
    public async Task<IActionResult> CreateReceipt(CreateMilkReceiptRequest request, CancellationToken ct)
    {
        try { var row = await chilling.PostReceiptAsync(request, ct); return CreatedAtAction(nameof(GetReceipt), new { id = row.Id }, row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("receipts/{id:guid}")]
    public async Task<IActionResult> GetReceipt(Guid id, CancellationToken ct)
    {
        try { var row = await chilling.GetReceiptAsync(id, ct); return row is null ? NotFound() : Ok(row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("receipts/{id:guid}/quality-release")]
    public async Task<IActionResult> QualityRelease(Guid id, CancellationToken ct) => await Run(() => chilling.ApplyQualityReleasesAsync(id, ct));

    [HttpGet("batches")]
    public async Task<IActionResult> Batches([FromQuery] Guid? centreId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        await Run(() => chilling.SearchBatchesAsync(centreId, search, page, pageSize, ct));

    [HttpPost("batches/mix")]
    public async Task<IActionResult> MixBatches(MixMilkBatchesRequest request, CancellationToken ct) =>
        await Run(() => chilling.MixBatchesAsync(request, ct));

    [HttpPost("transfers")]
    public async Task<IActionResult> RequestTransfer(CreateMilkTransferRequest request, CancellationToken ct)
    {
        try { var row = await chilling.RequestTransferAsync(request, ct); return CreatedAtAction(nameof(Transfers), new { centreId = row.SourceCentreId }, row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("transfers")]
    public async Task<IActionResult> Transfers([FromQuery] Guid? centreId, [FromQuery] MilkTransferStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        await Run(() => chilling.SearchTransfersAsync(centreId, status, page, pageSize, ct));

    [HttpPost("transfers/{id:guid}/approve")]
    public async Task<IActionResult> ApproveTransfer(Guid id, ReviewMilkTransferRequest request, CancellationToken ct) =>
        await Run(() => chilling.ReviewTransferAsync(id, request, ct));

    [HttpPost("transfers/{id:guid}/dispatch")]
    public async Task<IActionResult> DispatchTransfer(Guid id, [FromBody] string expectedRowVersion, CancellationToken ct) =>
        await Run(() => chilling.DispatchTransferAsync(id, expectedRowVersion, ct));

    [HttpPost("transfers/{id:guid}/receive")]
    public async Task<IActionResult> ReceiveTransfer(Guid id, ReceiveMilkTransferRequest request, CancellationToken ct) =>
        await Run(() => chilling.ReceiveTransferAsync(id, request, ct));

    [HttpPost("transfers/{id:guid}/discrepancy")]
    public async Task<IActionResult> ResolveTransferDiscrepancy(Guid id, ResolveTransferDiscrepancyRequest request, CancellationToken ct) =>
        await Run(() => chilling.ResolveTransferDiscrepancyAsync(id, request, ct));

    [HttpGet("dispatches")]
    public async Task<IActionResult> Dispatches([FromQuery] Guid? centreId, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        await Run(() => chilling.SearchDispatchesAsync(centreId, from, to, page, pageSize, ct));

    [HttpPost("dispatches")]
    public async Task<IActionResult> CreateDispatch(CreateMilkDispatchRequest request, CancellationToken ct)
    {
        try { var row = await chilling.CreateDispatchAsync(request, ct); return CreatedAtAction(nameof(Dispatches), new { centreId = row.CentreId }, row); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("dispatches/{id:guid}/post")]
    public async Task<IActionResult> PostDispatch(Guid id, [FromBody] string expectedRowVersion, CancellationToken ct) =>
        await Run(() => chilling.PostDispatchAsync(id, expectedRowVersion, ct));

    [HttpPost("dispatches/{id:guid}/cancel")]
    public async Task<IActionResult> CancelDispatch(Guid id, [FromBody] string expectedRowVersion, CancellationToken ct) =>
        await Run(() => chilling.CancelDispatchAsync(id, expectedRowVersion, ct));

    [HttpPost("tanks/{id:guid}/temperature")]
    public async Task<IActionResult> RecordTemperature(Guid id, RecordTankTemperatureRequest request, CancellationToken ct) =>
        await Run(() => chilling.RecordTemperatureAsync(id, request, ct));

    [HttpGet("tanks/{id:guid}/temperature-history")]
    public async Task<IActionResult> TemperatureHistory(Guid id, [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await Run(() => chilling.GetTemperatureHistoryAsync(id, from, to, page, pageSize, ct));

    [HttpPost("tanks/{tankId:guid}/temperature-history/{readingId:guid}/correct")]
    public async Task<IActionResult> CorrectTemperature(Guid tankId, Guid readingId, CorrectTankTemperatureRequest request, CancellationToken ct) =>
        await Run(() => chilling.CorrectTemperatureAsync(readingId, request, ct));

    [HttpPost("tanks/{id:guid}/cleaning")]
    public async Task<IActionResult> StartCleaning(Guid id, StartTankMaintenanceRequest request, CancellationToken ct) =>
        await Run(() => chilling.StartMaintenanceAsync(id, request, ct));

    [HttpGet("maintenance")]
    public async Task<IActionResult> Maintenance([FromQuery] Guid? centreId, [FromQuery] bool? openOnly,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        await Run(() => chilling.SearchMaintenanceAsync(centreId, openOnly, page, pageSize, ct));

    [HttpPost("maintenance/{id:guid}/complete")]
    public async Task<IActionResult> CompleteMaintenance(Guid id, CompleteTankMaintenanceRequest request, CancellationToken ct) =>
        await Run(() => chilling.CompleteMaintenanceAsync(id, request, ct));

    [HttpPost("maintenance/{id:guid}/reopen")]
    public async Task<IActionResult> ReopenMaintenance(Guid id, ReopenTankMaintenanceRequest request, CancellationToken ct) =>
        await Run(() => chilling.ReopenMaintenanceAsync(id, request, ct));

    [HttpPost("stock-adjustments")]
    public async Task<IActionResult> RequestAdjustment(CreateMilkStockAdjustmentRequest request, CancellationToken ct) =>
        await Run(() => chilling.RequestLossOrAdjustmentAsync(request, ct));

    [HttpGet("stock-adjustments")]
    public async Task<IActionResult> Adjustments([FromQuery] Guid? centreId, [FromQuery] ApprovalStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        await Run(() => chilling.SearchAdjustmentsAsync(centreId, status, page, pageSize, ct));

    [HttpPost("stock-adjustments/{id:guid}/review")]
    public async Task<IActionResult> ReviewAdjustment(Guid id, ReviewMilkStockAdjustmentRequest request, CancellationToken ct) =>
        await Run(() => chilling.ReviewLossOrAdjustmentAsync(id, request, ct));

    private async Task<IActionResult> Run<T>(Func<Task<T>> operation)
    {
        try { return Ok(await operation()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }
}
