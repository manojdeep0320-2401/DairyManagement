using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

/// <summary>Dashboard filters never contain a tenant identifier; the tenant comes from the authenticated context.</summary>
public sealed record DashboardFilter(
    DateOnly? From = null,
    DateOnly? To = null,
    MilkType? MilkType = null,
    ShiftType? ShiftType = null,
    Guid? RouteId = null,
    Guid? CollectorId = null,
    Guid? FarmerId = null,
    string? Village = null,
    string? Search = null,
    MilkCollectionStatus? CollectionStatus = null,
    MilkPricingStatus? PricingStatus = null,
    MilkCollectionSyncStatus? SyncStatus = null);

public sealed record DashboardCollectionMetrics(
    DateOnly From,
    DateOnly To,
    int CollectionCount,
    int UniqueFarmerCount,
    decimal TotalMilkLitres,
    decimal CowMilkLitres,
    decimal BuffaloMilkLitres,
    decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF,
    decimal PricedPurchaseValue,
    int PendingPricingCount,
    int PricingReviewCount,
    int RequiresReviewCount,
    int SyncConflictCount,
    int PendingSyncCount,
    bool HasIncompletePricing);

public sealed record DashboardFinancialPosition(
    decimal LedgerBalance,
    decimal PayableToFarmers,
    int FarmersWithPayableBalance,
    decimal FinalizedSettlementOutstanding,
    int FinalizedSettlementCount,
    int DraftSettlementCount,
    DateTimeOffset AsOfUtc);

public sealed record DashboardSummary(
    DateOnly BusinessDate,
    DashboardCollectionMetrics Today,
    DashboardCollectionMetrics SelectedPeriod,
    int? ActiveCollectorProfiles,
    DashboardFinancialPosition? FinancialPosition,
    bool CanViewFinancials,
    DateTimeOffset GeneratedAtUtc);

public sealed record DashboardTrendPoint(
    DateOnly Date,
    int CollectionCount,
    decimal TotalMilkLitres,
    decimal CowMilkLitres,
    decimal BuffaloMilkLitres);

public sealed record DashboardMilkTypeSummary(
    MilkType MilkType,
    int CollectionCount,
    int UniqueFarmerCount,
    decimal TotalMilkLitres,
    decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF,
    decimal PricedPurchaseValue,
    int PendingPricingCount);

public sealed record DashboardMilkTypeSummaryResponse(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<DashboardMilkTypeSummary> Items);

public sealed record DashboardQualityByMilkType(
    MilkType MilkType,
    int CollectionCount,
    decimal QuantityLitres,
    decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF);

public sealed record DashboardQualityByFarmer(Guid FarmerId, string FarmerCode, string FarmerName,
    int DecidedCollectionCount, decimal AcceptedQuantityLitres, decimal RejectedQuantityLitres,
    decimal HeldQuantityLitres, int RetestAttemptCount);

public sealed record DashboardQualityByCollector(Guid CollectorId, string CollectorCode, string CollectorName,
    int DecidedCollectionCount, decimal AcceptedQuantityLitres, decimal RejectedQuantityLitres,
    decimal HeldQuantityLitres, int RetestAttemptCount);

public sealed record DashboardQualityTrendPoint(DateOnly Date, Guid? CollectorId, string? CollectorCode,
    string CollectorName, int CollectionCount, decimal QuantityLitres, int SampleCount, int TestAttemptCount,
    int RetestAttemptCount, decimal AcceptedQuantityLitres, decimal RejectedQuantityLitres,
    decimal HeldQuantityLitres, decimal? AcceptedTestWeightedFat, decimal? AcceptedTestWeightedSNF);

public sealed record DashboardAdulterationOutcome(MilkAdulterationTestType TestType, MilkAdulterationResult Result, int AssayCount);

public sealed record DashboardQualitySummary(
    DateOnly From,
    DateOnly To,
    int CollectionCount,
    decimal QuantityLitres,
    decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF,
    int RequiresReviewCount,
    IReadOnlyList<DashboardQualityByMilkType> ByMilkType,
    int SampleCount = 0,
    int TestAttemptCount = 0,
    int PositiveAdulterationTestCount = 0,
    decimal AcceptedQuantityLitres = 0m,
    decimal RejectedQuantityLitres = 0m,
    decimal HeldQuantityLitres = 0m,
    decimal? AcceptedTestWeightedFat = null,
    decimal? AcceptedTestWeightedSNF = null,
    int TestedCollectionCount = 0,
    decimal TestedMilkQuantityLitres = 0m,
    decimal? QualityAcceptanceRatePercent = null,
    int RetestAttemptCount = 0,
    int RetestRequestCount = 0,
    int PendingQualityReviewCount = 0,
    IReadOnlyList<DashboardQualityByFarmer>? ByFarmer = null,
    IReadOnlyList<DashboardQualityByCollector>? ByCollector = null,
    IReadOnlyList<DashboardAdulterationOutcome>? AdulterationOutcomes = null);

public sealed record DashboardPaymentMethodSummary(
    FarmerPaymentMethod PaymentMethod,
    int PaymentCount,
    decimal NetRecordedAmount);

public sealed record DashboardPaymentSummary(
    DateOnly PaymentFrom,
    DateOnly PaymentTo,
    int PaymentCount,
    decimal NetRecordedPayments,
    IReadOnlyList<DashboardPaymentMethodSummary> ByMethod,
    DashboardFinancialPosition CurrentPosition);

public sealed record DashboardCollectorPerformance(
    Guid CollectorId,
    string CollectorCode,
    string CollectorName,
    int CollectionCount,
    int UniqueFarmerCount,
    decimal TotalMilkLitres,
    decimal CowMilkLitres,
    decimal BuffaloMilkLitres,
    decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF,
    int RequiresReviewCount,
    int SyncConflictCount,
    int PendingSyncCount);

public sealed record DashboardRoutePerformance(
    Guid? RouteId,
    string RouteName,
    int CollectionCount,
    int UniqueFarmerCount,
    decimal TotalMilkLitres,
    decimal CowMilkLitres,
    decimal BuffaloMilkLitres,
    decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF,
    int RequiresReviewCount,
    int SyncConflictCount,
    int PendingSyncCount);

public sealed record DashboardPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record MilkCollectionReportRow(
    Guid Id, DateOnly CollectionDate, ShiftType ShiftType, MilkType MilkType, string FarmerCode,
    string FarmerName, string Village, string? CollectorCode, string? CollectorName, string? RouteCode,
    string? RouteName, decimal QuantityLitres, decimal FatPercentage, decimal SNFPercentage,
    decimal? RatePerLitre, decimal? TotalAmount, MilkPricingStatus PricingStatus,
    MilkCollectionStatus CollectionStatus, MilkCollectionSyncStatus SyncStatus);

public sealed record FarmerAnalyticsReportRow(
    Guid FarmerId, string FarmerCode, string FarmerName, string Village, bool IsActive,
    int CollectionCount, int UniqueCollectionDays, decimal TotalMilkLitres, decimal CowMilkLitres,
    decimal BuffaloMilkLitres, decimal? WeightedAverageFat, decimal? WeightedAverageSNF,
    decimal PricedPurchaseValue, int PendingPricingCount);

public sealed record VillageAnalyticsReportRow(
    string Village, int CollectionCount, int UniqueFarmerCount, decimal TotalMilkLitres,
    decimal CowMilkLitres, decimal BuffaloMilkLitres, decimal? WeightedAverageFat,
    decimal? WeightedAverageSNF, decimal PricedPurchaseValue);

public sealed record FarmerOutstandingReportRow(
    Guid FarmerId, string FarmerCode, string FarmerName, bool IsActive, decimal LedgerBalance,
    decimal PayableAmount);

public sealed record SettlementCycleReportRow(
    Guid SettlementId, Guid FarmerId, string FarmerCode, string FarmerName,
    DateOnly CycleStartDate, DateOnly CycleEndDate, FarmerSettlementStatus Status,
    decimal GrossMilkEarnings, decimal ApprovedAddenda, decimal NetPayable,
    decimal NetRecordedPayments, decimal OutstandingAmount);

public sealed record ReportFile(byte[] Content, string ContentType, string FileName, int RowCount);

/// <summary>Ledger totals use the same credit-minus-debit convention as individual farmer ledgers.</summary>
public sealed record FarmerLedgerTenantBalanceSummary(
    decimal LedgerBalance,
    decimal PayableToFarmers,
    int FarmersWithPayableBalance,
    DateTimeOffset AsOfUtc);

/// <summary>Settlement and payment totals preserve Module 6's finalized snapshot/addendum/reversal rules.</summary>
public sealed record FarmerSettlementFinancialDashboardSummary(
    decimal FinalizedSettlementOutstanding,
    int FinalizedSettlementCount,
    int DraftSettlementCount,
    int RecordedPaymentCount,
    decimal NetRecordedPayments,
    IReadOnlyList<DashboardPaymentMethodSummary> PaymentsByMethod,
    DateTimeOffset AsOfUtc);
