using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IMilkCollectionService
{
    Task<MilkCollectionSettingsDetails?> GetSettingsAsync(CancellationToken cancellationToken);
    Task<MilkCollectionSettingsDetails> SaveSettingsAsync(MilkCollectionSettingsRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkCollectionFarmerOption>> SearchFarmersAsync(string? search, int take, CancellationToken cancellationToken, DateOnly? collectionDate = null);
    Task<IReadOnlyList<MilkCollectionFarmerOption>> GetOfflineFarmersAsync(DateOnly? collectionDate, int take, CancellationToken cancellationToken);
    Task<MilkCollectionCreateResult> CreateAsync(CreateMilkCollectionRequest request, CancellationToken cancellationToken);
    Task<MilkCollectionCreateResult> CreateOfflineAsync(CreateMilkCollectionRequest request, CancellationToken cancellationToken);
    Task<MilkCollectionPage> SearchAsync(string? search, DateOnly? from, DateOnly? to, Guid? farmerId, Guid? collectorId,
        Guid? routeId, ShiftType? shiftType, MilkType? milkType, MilkCollectionStatus? status,
        string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken);
    Task<MilkCollectionDetails?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<MilkCollectionDailySummary> GetDailySummaryAsync(DateOnly date, CancellationToken cancellationToken);
}

public interface ITenantMilkCollectionPermissionService
{
    Task<bool> HasAsync(TenantMilkCollectionPermission permission, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantPermissionGrantDetails>> ListAsync(CancellationToken cancellationToken);
    Task GrantAsync(TenantPermissionGrantRequest request, CancellationToken cancellationToken);
    Task RevokeAsync(Guid grantId, CancellationToken cancellationToken);
}

public interface IMilkCollectionSyncService
{
    Task<MilkCollectionSyncResponse> SyncAsync(SyncMilkCollectionsRequest request, CancellationToken cancellationToken);
    Task<MilkCollectionSyncStatusResponse> GetStatusAsync(IReadOnlyCollection<Guid> clientEntryIds, CancellationToken cancellationToken);
}

public interface IMilkRateCalculator
{
    Task<MilkPricingResult> CalculateAsync(Guid tenantId, DateTimeOffset pricingTimestampUtc, MilkType milkType,
        decimal quantityLitres, decimal fatPercentage, decimal snfPercentage, CancellationToken cancellationToken);
}

public interface IRateChartService
{
    Task<TenantMilkPricingSettingsDetails?> GetSettingsAsync(CancellationToken cancellationToken);
    Task<TenantMilkPricingSettingsDetails> SaveSettingsAsync(TenantMilkPricingSettingsRequest request, CancellationToken cancellationToken);
    Task<MilkRateChartPage> SearchAsync(MilkType? milkType, MilkRateChartStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<MilkRateChartDetails?> GetAsync(Guid chartId, CancellationToken cancellationToken);
    Task<MilkRateChartDetails> CreateDraftAsync(SaveMilkRateChartRequest request, CancellationToken cancellationToken);
    Task<MilkRateChartDetails> UpdateDraftAsync(Guid chartId, SaveMilkRateChartRequest request, CancellationToken cancellationToken);
    Task<MilkRateChartDetails> DuplicateAsync(Guid chartId, string newChartCode, string newChartName, CancellationToken cancellationToken);
    Task<MilkRateChartDetails> ApproveAsync(Guid chartId, string expectedRowVersion, CancellationToken cancellationToken);
    Task<MilkRateChartDetails> ActivateAsync(Guid chartId, string expectedRowVersion, CancellationToken cancellationToken);
    Task<MilkRateChartDetails> RetireAsync(Guid chartId, DateTimeOffset effectiveToUtc, string expectedRowVersion, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkRateChartSummary>> VersionHistoryAsync(Guid chartId, CancellationToken cancellationToken);
    Task<MilkRateChartVersionComparison> CompareVersionsAsync(Guid firstChartId, Guid secondChartId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkPricingHistoryDetails>> PricingHistoryAsync(Guid collectionId, CancellationToken cancellationToken);
    Task<MilkPricingResult> PreviewAsync(MilkPricingPreviewRequest request, CancellationToken cancellationToken);
}

public interface IPendingMilkPricingService
{
    Task<PendingMilkPricingBatchResult> ProcessAsync(int take, CancellationToken cancellationToken);
}

public interface IMilkRateChartWorkbookService
{
    Task<SaveMilkRateChartRequest> ImportAsync(Stream workbook, CancellationToken cancellationToken);
    Task<byte[]> ExportAsync(Guid chartId, CancellationToken cancellationToken);
}

public interface IMilkCollectionCorrectionService
{
    Task<MilkCollectionCorrectionResult> RequestAsync(Guid collectionId, CreateMilkCollectionCorrectionRequest request, CancellationToken cancellationToken);
    Task<MilkCollectionCorrectionPage> SearchAsync(MilkCollectionCorrectionStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<MilkCollectionCorrectionDetails?> GetAsync(Guid correctionId, CancellationToken cancellationToken);
    Task<MilkCollectionCorrectionResult?> ApproveAsync(Guid correctionId, ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken);
    Task<bool> RejectAsync(Guid correctionId, ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkCollectionCorrectionDetails>> HistoryAsync(Guid collectionId, CancellationToken cancellationToken);
}

public interface IMilkCollectionAdjustmentService
{
    Task<MilkCollectionAdjustmentResult> RequestAsync(Guid collectionId, MilkCollectionAdjustmentRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkCollectionAdjustmentDetails>> SearchAsync(MilkCollectionAdjustmentStatus? status, CancellationToken cancellationToken);
    Task<MilkCollectionAdjustmentResult?> ApproveAsync(Guid adjustmentId, ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken);
    Task<bool> RejectAsync(Guid adjustmentId, ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken);
}
