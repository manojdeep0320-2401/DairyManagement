using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.AccessChillingCentres)]
[DairyManagement.Core.Security.SaasFeature("CHILLING_CENTRES")]
public sealed class ChillingOperationsController(IChillingOperationsService chilling, IChillingCentreService centres,
    IReportExportService exports) : Controller
{
    public async Task<IActionResult> Dashboard(DateOnly? date, CancellationToken ct)
    {
        var page = await Load("Dashboard", ct); var selected = date ?? DateOnly.FromDateTime(DateTime.Today);
        page.From = selected; page.To = selected; page.Dashboard = await chilling.GetDashboardAsync(selected, ct);
        page.Alerts = await chilling.GetAlertsAsync(null, ct); return View("Workspace", page);
    }

    public async Task<IActionResult> Stock(Guid? centreId, CancellationToken ct)
    {
        var page = await Load("Stock", ct); page.Stock = await chilling.GetStockAsync(centreId, ct);
        page.Reconciliation = await chilling.ReconcileAsync(centreId, null, ct);
        return View("Workspace", page);
    }

    public async Task<IActionResult> Receipts(Guid? centreId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var page = await Load("Receipts", ct); page.From = from ?? DateOnly.FromDateTime(DateTime.Today.AddDays(-7));
        page.To = to ?? DateOnly.FromDateTime(DateTime.Today);
        page.Receipts = await chilling.SearchReceiptsAsync(centreId, from, to, 1, 50, ct);
        page.ReceiptForm.CentreId = centreId ?? page.Centres.FirstOrDefault()?.Id ?? Guid.Empty;
        page.ReceiptForm.TankId = page.Tanks.FirstOrDefault(x => x.ChillingCentreId == page.ReceiptForm.CentreId)?.Id ?? Guid.Empty;
        page.ReceiptForm.ReceiptNumber = $"RC-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PostReceipt([Bind(Prefix = "ReceiptForm")] ReceiptEntryForm model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Enter valid receipt details."; return RedirectToAction(nameof(Receipts)); }
        try
        {
            await chilling.PostReceiptAsync(new CreateMilkReceiptRequest(model.IdempotencyKey, model.CentreId, model.TankId,
                model.ReceiptNumber, model.ReceivedAtUtc, [new MilkReceiptSourceRequest(model.CollectionId, "Collection", model.CollectionId,
                    model.MilkType, model.ReceivedQuantityLitres, model.AcceptedQuantityLitres, model.HeldQuantityLitres,
                    model.RejectedQuantityLitres, model.DiscrepancyReason)], model.Remarks), ct);
            TempData["Status"] = "Milk receipt posted to the stock ledger.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Receipts));
    }

    public async Task<IActionResult> Batches(Guid? centreId, string? search, CancellationToken ct)
    {
        var page = await Load("Batches", ct); page.Batches = await chilling.SearchBatchesAsync(centreId, search, 1, 100, ct);
        page.BatchMixForm.CentreId = centreId ?? page.Centres.FirstOrDefault()?.Id ?? Guid.Empty;
        page.BatchMixForm.TankId = page.Tanks.FirstOrDefault(x => x.ChillingCentreId == page.BatchMixForm.CentreId)?.Id ?? Guid.Empty;
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MixBatches([Bind(Prefix = "BatchMixForm")] BatchMixingForm model, CancellationToken ct)
    {
        try
        {
            await chilling.MixBatchesAsync(new MixMilkBatchesRequest(model.IdempotencyKey, model.CentreId, model.TankId,
                [new MilkBatchMixingInputRequest(model.FirstBatchId, model.FirstQuantityLitres),
                 new MilkBatchMixingInputRequest(model.SecondBatchId, model.SecondQuantityLitres)], model.Reason), ct);
            TempData["Status"] = "Batch mixing event posted with source lineage preserved.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Batches));
    }

    public async Task<IActionResult> Temperature(Guid? tankId, CancellationToken ct)
    {
        var page = await Load("Temperature", ct);
        page.TemperatureForm.TankId = tankId ?? page.Tanks.FirstOrDefault()?.Id ?? Guid.Empty;
        if (tankId.HasValue) page.Temperatures = await chilling.GetTemperatureHistoryAsync(tankId.Value, null, null, 1, 50, ct);
        page.Settings = await chilling.GetSettingsAsync(ct);
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordTemperature([Bind(Prefix = "TemperatureForm")] TemperatureEntryForm model, CancellationToken ct)
    {
        try
        {
            await chilling.RecordTemperatureAsync(model.TankId, new RecordTankTemperatureRequest(model.IdempotencyKey,
                model.TemperatureCelsius, model.MeasuredAtUtc, model.DeviceId, model.Remarks), ct);
            TempData["Status"] = "Temperature reading saved to the history.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Temperature), new { tankId = model.TankId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CorrectTemperature(Guid readingId, Guid idempotencyKey, decimal correctedTemperatureCelsius, string reason, CancellationToken ct)
    {
        try { await chilling.CorrectTemperatureAsync(readingId, new CorrectTankTemperatureRequest(idempotencyKey, correctedTemperatureCelsius, reason), ct); TempData["Status"] = "Temperature correction appended and audited."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Temperature));
    }

    public async Task<IActionResult> Transfers(Guid? centreId, MilkTransferStatus? status, CancellationToken ct)
    {
        var page = await Load("Transfers", ct); page.Transfers = await chilling.SearchTransfersAsync(centreId, status, 1, 50, ct);
        page.TransferForm.SourceCentreId = centreId ?? page.Centres.FirstOrDefault()?.Id ?? Guid.Empty;
        page.TransferForm.SourceTankId = page.Tanks.FirstOrDefault(x => x.ChillingCentreId == page.TransferForm.SourceCentreId)?.Id ?? Guid.Empty;
        page.TransferForm.DestinationCentreId = page.Centres.FirstOrDefault(x => x.Id != page.TransferForm.SourceCentreId)?.Id ?? page.TransferForm.SourceCentreId;
        page.TransferForm.DestinationTankId = page.Tanks.FirstOrDefault(x => x.ChillingCentreId == page.TransferForm.DestinationCentreId)?.Id ?? Guid.Empty;
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestTransfer([Bind(Prefix = "TransferForm")] TransferEntryForm model, CancellationToken ct)
    {
        try
        {
            await chilling.RequestTransferAsync(new CreateMilkTransferRequest(model.IdempotencyKey, model.SourceCentreId,
                model.SourceTankId, model.DestinationCentreId, model.DestinationTankId, model.QuantityLitres, model.Remarks), ct);
            TempData["Status"] = "Transfer request created and queued for approval.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Transfers));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewTransfer(Guid id, bool approve, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.ReviewTransferAsync(id, new ReviewMilkTransferRequest(approve, reason, expectedRowVersion), ct); TempData["Status"] = "Transfer review saved."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Transfers));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DispatchTransfer(Guid id, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.DispatchTransferAsync(id, expectedRowVersion, ct); TempData["Status"] = "Approved transfer dispatched."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Transfers));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReceiveTransfer(Guid id, decimal receivedQuantityLitres, bool isFinalReceipt,
        string? discrepancyReason, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.ReceiveTransferAsync(id, new ReceiveMilkTransferRequest(receivedQuantityLitres, isFinalReceipt, discrepancyReason, expectedRowVersion), ct); TempData["Status"] = "Transfer receipt saved."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Transfers));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveDiscrepancy(Guid id, bool approveShortage, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.ResolveTransferDiscrepancyAsync(id, new ResolveTransferDiscrepancyRequest(approveShortage, reason, expectedRowVersion), ct); TempData["Status"] = "Transfer discrepancy review saved."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Transfers));
    }

    public async Task<IActionResult> Dispatches(Guid? centreId, CancellationToken ct)
    {
        var page = await Load("Dispatches", ct); page.Dispatches = await chilling.SearchDispatchesAsync(centreId, null, null, 1, 50, ct);
        page.DispatchForm.CentreId = centreId ?? page.Centres.FirstOrDefault()?.Id ?? Guid.Empty;
        page.DispatchForm.TankId = page.Tanks.FirstOrDefault(x => x.ChillingCentreId == page.DispatchForm.CentreId)?.Id ?? Guid.Empty;
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDispatch([Bind(Prefix = "DispatchForm")] DispatchEntryForm model, CancellationToken ct)
    {
        try
        {
            var row = await chilling.CreateDispatchAsync(new CreateMilkDispatchRequest(model.IdempotencyKey, model.CentreId,
                model.TankId, model.DestinationType, model.DestinationReference, model.VehicleNumber, model.DriverName,
                model.QuantityLitres, model.Remarks), ct);
            TempData["Status"] = $"Dispatch draft {row.DispatchNumber} created; post it to reduce stock.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Dispatches));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PostDispatch(Guid id, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.PostDispatchAsync(id, expectedRowVersion, ct); TempData["Status"] = "Dispatch posted; stock is reduced."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Dispatches));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelDispatch(Guid id, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.CancelDispatchAsync(id, expectedRowVersion, ct); TempData["Status"] = "Unposted dispatch cancelled."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Dispatches));
    }

    public async Task<IActionResult> Adjustments(Guid? centreId, CancellationToken ct)
    {
        var page = await Load("Adjustments", ct); page.Adjustments = await chilling.SearchAdjustmentsAsync(centreId, null, 1, 50, ct);
        page.AdjustmentForm.CentreId = centreId ?? page.Centres.FirstOrDefault()?.Id ?? Guid.Empty;
        page.AdjustmentForm.TankId = page.Tanks.FirstOrDefault(x => x.ChillingCentreId == page.AdjustmentForm.CentreId)?.Id ?? Guid.Empty;
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestAdjustment([Bind(Prefix = "AdjustmentForm")] AdjustmentEntryForm model, CancellationToken ct)
    {
        try
        {
            await chilling.RequestLossOrAdjustmentAsync(new CreateMilkStockAdjustmentRequest(model.IdempotencyKey,
                model.CentreId, model.TankId, model.Type, model.LossType, model.BatchId, model.MilkType,
                model.QuantityLitres, model.CountedQuantityLitres, model.Reason), ct);
            TempData["Status"] = "Loss/reconciliation request queued for approval.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Adjustments));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAdjustment(Guid id, bool approve, string reason, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.ReviewLossOrAdjustmentAsync(id, new ReviewMilkStockAdjustmentRequest(approve, reason, expectedRowVersion), ct); TempData["Status"] = "Stock adjustment review saved."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Adjustments));
    }

    public async Task<IActionResult> Maintenance(Guid? centreId, CancellationToken ct)
    {
        var page = await Load("Maintenance", ct); page.Maintenance = await chilling.SearchMaintenanceAsync(centreId, null, 1, 50, ct);
        page.MaintenanceForm.TankId = page.Tanks.FirstOrDefault(x => !centreId.HasValue || x.ChillingCentreId == centreId)?.Id ?? Guid.Empty;
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StartMaintenance([Bind(Prefix = "MaintenanceForm")] MaintenanceEntryForm model, CancellationToken ct)
    {
        try { await chilling.StartMaintenanceAsync(model.TankId, new StartTankMaintenanceRequest(model.Reason, model.CleaningType, model.StartedAtUtc, model.NextScheduledCleaningDate, model.Remarks), ct); TempData["Status"] = "Tank is locked for cleaning/maintenance."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Maintenance));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteMaintenance(Guid id, DateTimeOffset endedAtUtc, DateOnly? nextScheduledCleaningDate,
        string? remarks, string expectedRowVersion, CancellationToken ct)
    {
        try { await chilling.CompleteMaintenanceAsync(id, new CompleteTankMaintenanceRequest(endedAtUtc, nextScheduledCleaningDate, remarks, expectedRowVersion), ct); TempData["Status"] = "Tank maintenance completed; the tank is unlocked."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Maintenance));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReopenMaintenance(Guid id, string reason, TankCleaningType cleaningType,
        DateTimeOffset startedAtUtc, DateOnly? nextScheduledCleaningDate, string? remarks, CancellationToken ct)
    {
        try { await chilling.ReopenMaintenanceAsync(id, new ReopenTankMaintenanceRequest(reason, cleaningType, startedAtUtc, nextScheduledCleaningDate, remarks), ct); TempData["Status"] = "Tank maintenance reopened with a new audit record."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Maintenance));
    }

    public async Task<IActionResult> Alerts(CancellationToken ct)
    {
        var page = await Load("Alerts", ct); page.Alerts = await chilling.GetAlertsAsync(null, ct); return View("Workspace", page);
    }

    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        var page = await Load("Settings", ct); page.Settings = await chilling.GetSettingsAsync(ct);
        if (page.Settings is { } x) page.SettingsForm = new TemperatureSettingsForm
        {
            WarningMinimumCelsius = x.WarningMinimumCelsius, WarningMaximumCelsius = x.WarningMaximumCelsius,
            CriticalMinimumCelsius = x.CriticalMinimumCelsius, CriticalMaximumCelsius = x.CriticalMaximumCelsius,
            StaleReadingAfterMinutes = x.StaleReadingAfterMinutes, MissingReadingAfterMinutes = x.MissingReadingAfterMinutes
        };
        return View("Workspace", page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSettings([Bind(Prefix = "SettingsForm")] TemperatureSettingsForm model, CancellationToken ct)
    {
        try { await chilling.UpdateSettingsAsync(new TenantChillingSettingsRequest(model.WarningMinimumCelsius, model.WarningMaximumCelsius,
            model.CriticalMinimumCelsius, model.CriticalMaximumCelsius, model.StaleReadingAfterMinutes, model.MissingReadingAfterMinutes), ct); TempData["Status"] = "Temperature policy updated."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Settings));
    }

    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to, Guid? centreId, CancellationToken ct)
    {
        var page = await Load("Reports", ct); page.From = from ?? DateOnly.FromDateTime(DateTime.Today.AddDays(-6));
        page.To = to ?? DateOnly.FromDateTime(DateTime.Today); page.SelectedCentreId = centreId;
        page.Report = await chilling.GetReportAsync(page.From, page.To, centreId, ct);
        return View("Workspace", page);
    }

    [HttpGet]
    public async Task<IActionResult> Export(DateOnly from, DateOnly to, Guid? centreId, string format = "csv", CancellationToken ct = default)
    {
        try { var file = await exports.ExportChillingAsync(from, to, centreId, format, ct); return File(file.Content, file.ContentType, file.FileName); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Reports), new { from, to, centreId }); }
    }

    private async Task<ChillingOperationsPageViewModel> Load(string section, CancellationToken ct)
    {
        var page = new ChillingOperationsPageViewModel { Section = section };
        var centrePage = await centres.SearchCentresAsync(null, null, 1, 100, ct);
        page.Centres = centrePage.Items;
        var tanks = new List<MilkStorageTankDetails>();
        foreach (var centre in centrePage.Items) tanks.AddRange(await centres.GetTanksAsync(centre.Id, ct));
        page.Tanks = tanks;
        return page;
    }
}
