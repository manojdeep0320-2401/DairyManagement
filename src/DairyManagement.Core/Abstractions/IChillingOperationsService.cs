using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IChillingOperationsService
{
    Task<ChillingSettingsDetails> GetSettingsAsync(CancellationToken ct);
    Task<ChillingSettingsDetails> UpdateSettingsAsync(TenantChillingSettingsRequest request, CancellationToken ct);
    Task<MilkReceiptDetails> PostReceiptAsync(CreateMilkReceiptRequest request, CancellationToken ct);
    Task<IReadOnlyList<MilkReceiptDetails>> SearchReceiptsAsync(Guid? centreId, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct);
    Task<MilkReceiptDetails?> GetReceiptAsync(Guid receiptId, CancellationToken ct);
    Task<int> ApplyQualityReleasesAsync(Guid? receiptId, CancellationToken ct);
    Task<IReadOnlyList<MilkBatchDetails>> SearchBatchesAsync(Guid? centreId, string? search, int page, int pageSize, CancellationToken ct);
    Task<MilkBatchMixingDetails> MixBatchesAsync(MixMilkBatchesRequest request, CancellationToken ct);
    Task<IReadOnlyList<MilkTankStockDetails>> GetStockAsync(Guid? centreId, CancellationToken ct);
    Task<IReadOnlyList<StockReconciliationResult>> ReconcileAsync(Guid? centreId, Guid? tankId, CancellationToken ct);
    Task<TankTemperatureReadingDetails> RecordTemperatureAsync(Guid tankId, RecordTankTemperatureRequest request, CancellationToken ct);
    Task<TankTemperatureReadingDetails> CorrectTemperatureAsync(Guid readingId, CorrectTankTemperatureRequest request, CancellationToken ct);
    Task<IReadOnlyList<TankTemperatureReadingDetails>> GetTemperatureHistoryAsync(Guid tankId, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize, CancellationToken ct);
    Task<MilkTransferDetails> RequestTransferAsync(CreateMilkTransferRequest request, CancellationToken ct);
    Task<MilkTransferDetails> ReviewTransferAsync(Guid transferId, ReviewMilkTransferRequest request, CancellationToken ct);
    Task<MilkTransferDetails> DispatchTransferAsync(Guid transferId, string expectedRowVersion, CancellationToken ct);
    Task<MilkTransferDetails> ReceiveTransferAsync(Guid transferId, ReceiveMilkTransferRequest request, CancellationToken ct);
    Task<MilkTransferDetails> ResolveTransferDiscrepancyAsync(Guid transferId, ResolveTransferDiscrepancyRequest request, CancellationToken ct);
    Task<IReadOnlyList<MilkTransferDetails>> SearchTransfersAsync(Guid? centreId, MilkTransferStatus? status, int page, int pageSize, CancellationToken ct);
    Task<MilkDispatchDetails> CreateDispatchAsync(CreateMilkDispatchRequest request, CancellationToken ct);
    Task<MilkDispatchDetails> PostDispatchAsync(Guid dispatchId, string expectedRowVersion, CancellationToken ct);
    Task<bool> CancelDispatchAsync(Guid dispatchId, string expectedRowVersion, CancellationToken ct);
    Task<IReadOnlyList<MilkDispatchDetails>> SearchDispatchesAsync(Guid? centreId, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct);
    Task<MilkStockAdjustmentDetails> RequestLossOrAdjustmentAsync(CreateMilkStockAdjustmentRequest request, CancellationToken ct);
    Task<MilkStockAdjustmentDetails> ReviewLossOrAdjustmentAsync(Guid adjustmentId, ReviewMilkStockAdjustmentRequest request, CancellationToken ct);
    Task<IReadOnlyList<MilkStockAdjustmentDetails>> SearchAdjustmentsAsync(Guid? centreId, ApprovalStatus? status, int page, int pageSize, CancellationToken ct);
    Task<TankMaintenanceDetails> StartMaintenanceAsync(Guid tankId, StartTankMaintenanceRequest request, CancellationToken ct);
    Task<TankMaintenanceDetails> CompleteMaintenanceAsync(Guid maintenanceId, CompleteTankMaintenanceRequest request, CancellationToken ct);
    Task<TankMaintenanceDetails> ReopenMaintenanceAsync(Guid maintenanceId, ReopenTankMaintenanceRequest request, CancellationToken ct);
    Task<IReadOnlyList<TankMaintenanceDetails>> SearchMaintenanceAsync(Guid? centreId, bool? openOnly, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<ChillingAlertDetails>> GetAlertsAsync(Guid? centreId, CancellationToken ct);
    Task<IReadOnlyList<ChillingCentreDashboard>> GetDashboardAsync(DateOnly businessDate, CancellationToken ct);
    Task<IReadOnlyList<ChillingReportRow>> GetReportAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct);
}
