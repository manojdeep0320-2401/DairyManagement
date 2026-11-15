using DairyManagement.Core.Contracts;

namespace DairyManagement.Web.ViewModels;

public sealed record DashboardPageViewModel(
    DashboardFilter Filter,
    DashboardSummary Summary,
    IReadOnlyList<DashboardTrendPoint> Trend,
    DashboardMilkTypeSummaryResponse MilkTypes,
    DashboardQualitySummary Quality,
    DashboardPage<DashboardCollectorPerformance> CollectorPerformance,
    DashboardPage<DashboardRoutePerformance> RoutePerformance,
    DashboardPaymentSummary? Payments,
    IReadOnlyList<RouteListItem> RouteOptions,
    IReadOnlyList<CollectorListItem> CollectorOptions);

public sealed record DashboardRefreshPayload(
    DashboardSummary Summary,
    IReadOnlyList<DashboardTrendPoint> Trend,
    DashboardMilkTypeSummaryResponse MilkTypes,
    DashboardQualitySummary Quality,
    DashboardPage<DashboardCollectorPerformance> CollectorPerformance,
    DashboardPage<DashboardRoutePerformance> RoutePerformance,
    DashboardPaymentSummary? Payments,
    DateTimeOffset RefreshedAtUtc);

public sealed record ReportCenterPageViewModel(
    DashboardFilter Filter,
    DashboardPage<MilkCollectionReportRow> Collections,
    IReadOnlyList<RouteListItem> RouteOptions,
    IReadOnlyList<CollectorListItem> CollectorOptions,
    DateOnly From,
    DateOnly To);
