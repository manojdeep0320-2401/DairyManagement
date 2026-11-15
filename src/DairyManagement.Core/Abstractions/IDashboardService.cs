using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(DashboardFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<DashboardTrendPoint>> GetCollectionTrendAsync(DashboardFilter filter, CancellationToken cancellationToken);
    Task<DashboardMilkTypeSummaryResponse> GetMilkTypeSummaryAsync(DashboardFilter filter, CancellationToken cancellationToken);
    Task<DashboardQualitySummary> GetQualitySummaryAsync(DashboardFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<DashboardQualityTrendPoint>> GetQualityTrendAsync(DashboardFilter filter, CancellationToken cancellationToken);
    Task<DashboardPaymentSummary> GetPaymentSummaryAsync(DashboardFilter filter, CancellationToken cancellationToken);
    Task<DashboardPage<DashboardCollectorPerformance>> GetCollectorPerformanceAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
    Task<DashboardPage<DashboardRoutePerformance>> GetRoutePerformanceAsync(
        DashboardFilter filter, int page, int pageSize, CancellationToken cancellationToken);
}
