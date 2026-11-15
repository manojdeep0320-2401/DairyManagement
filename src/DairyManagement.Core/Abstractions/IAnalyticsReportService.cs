using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IAnalyticsReportService
{
    Task<DashboardPage<MilkCollectionReportRow>> GetCollectionsAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
    Task<DashboardPage<MilkCollectionReportRow>> GetCollectionsForExportAsync(
        DashboardFilter filter, int page, int pageSize, string reportKind, CancellationToken cancellationToken);
    Task<DashboardPage<MilkCollectionReportRow>> GetPendingPricingAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
    Task<DashboardPage<MilkCollectionReportRow>> GetSyncExceptionsAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
    Task<DashboardPage<FarmerAnalyticsReportRow>> GetFarmersAsync(
        DashboardFilter filter, int page, int pageSize, string? sortBy, bool descending,
        CancellationToken cancellationToken);
    Task<DashboardPage<VillageAnalyticsReportRow>> GetVillagesAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
    Task<DashboardPage<FarmerOutstandingReportRow>> GetOutstandingAsync(
        DashboardFilter filter, int page, int pageSize, string? sortBy, bool descending,
        CancellationToken cancellationToken);
    Task<DashboardPage<SettlementCycleReportRow>> GetSettlementCyclesAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
}

public interface IReportExportService
{
    Task<ReportFile> ExportAsync(
        string report, DashboardFilter filter, string format, CancellationToken cancellationToken);
    Task<ReportFile> ExportCollectionsAsync(
        DashboardFilter filter, string format, CancellationToken cancellationToken);
    Task<ReportFile> ExportChillingAsync(DateOnly from, DateOnly to, Guid? centreId, string format,
        CancellationToken cancellationToken);
}
