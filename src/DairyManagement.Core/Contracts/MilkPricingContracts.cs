using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record MilkRateChartDetailRequest(
    int SortOrder,
    decimal? FatValue,
    decimal? FatFrom,
    decimal? FatTo,
    bool FatUpperInclusive,
    decimal? SNFFrom,
    decimal? SNFTo,
    bool SNFUpperInclusive,
    [Range(typeof(decimal), "0.01", "999999999999.99")] decimal RatePerLitre);

public sealed record SaveMilkRateChartRequest(
    [Required, StringLength(40, MinimumLength = 2)] string ChartCode,
    [Required, StringLength(120, MinimumLength = 2)] string ChartName,
    [EnumDataType(typeof(MilkType))] MilkType MilkType,
    [EnumDataType(typeof(MilkPricingMethod))] MilkPricingMethod PricingMethod,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    [Required] IReadOnlyList<MilkRateChartDetailRequest> Details,
    string? ExpectedRowVersion = null);

public sealed record TenantMilkPricingSettingsRequest(
    MilkPricingMethod? CowPricingMethod,
    MilkPricingMethod? BuffaloPricingMethod,
    [Range(2, 2)] int AmountDecimalPlaces = 2,
    [Range(2, 2)] int RateDecimalPlaces = 2,
    MidpointRounding MidpointRoundingMode = MidpointRounding.AwayFromZero,
    string? ExpectedRowVersion = null);

public sealed record TenantMilkPricingSettingsDetails(
    Guid TenantId,
    MilkPricingMethod? CowPricingMethod,
    MilkPricingMethod? BuffaloPricingMethod,
    int AmountDecimalPlaces,
    int RateDecimalPlaces,
    MidpointRounding MidpointRoundingMode,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy,
    string RowVersion);

public sealed record MilkRateChartDetailDetails(
    Guid Id,
    int SortOrder,
    decimal? FatValue,
    decimal? FatFrom,
    decimal? FatTo,
    bool FatUpperInclusive,
    decimal? SNFFrom,
    decimal? SNFTo,
    bool SNFUpperInclusive,
    decimal RatePerLitre);

public sealed record MilkRateChartSummary(
    Guid Id,
    string ChartCode,
    string ChartName,
    MilkType MilkType,
    MilkPricingMethod PricingMethod,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    MilkRateChartStatus Status,
    int VersionNumber,
    Guid? PreviousVersionId,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? ActivatedBy,
    DateTimeOffset? ActivatedAtUtc,
    int DetailCount,
    string RowVersion);

public sealed record MilkRateChartDetails(
    Guid Id,
    Guid TenantId,
    string ChartCode,
    string ChartName,
    MilkType MilkType,
    MilkPricingMethod PricingMethod,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    MilkRateChartStatus Status,
    int VersionNumber,
    Guid? PreviousVersionId,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? ActivatedBy,
    DateTimeOffset? ActivatedAtUtc,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    string RowVersion,
    IReadOnlyList<MilkRateChartDetailDetails> Details);

public sealed record MilkRateChartVersionComparison(
    MilkRateChartDetails Earlier,
    MilkRateChartDetails Later);

public sealed record MilkRateChartPage(
    IReadOnlyList<MilkRateChartSummary> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record MilkPricingPreviewRequest(
    [EnumDataType(typeof(MilkType))] MilkType MilkType,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres,
    [Range(typeof(decimal), "0", "100")] decimal FatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal SNFPercentage,
    DateTimeOffset PricingTimestampUtc);

public sealed record MilkPricingResult(
    MilkPricingStatus Status,
    decimal? RatePerLitre,
    decimal? TotalAmount,
    Guid? MilkRateChartId,
    Guid? MilkRateChartDetailId,
    MilkPricingMethod? PricingMethod,
    DateTimeOffset PricingTimestampUtc,
    string? PendingReason);

public sealed record MilkPricingHistoryDetails(
    Guid Id,
    Guid MilkCollectionId,
    Guid? MilkRateChartId,
    Guid? MilkRateChartDetailId,
    Guid? PreviousPricingHistoryId,
    MilkType MilkType,
    MilkPricingStatus PricingStatus,
    MilkPricingAction PricingAction,
    DateTimeOffset PricingTimestampUtc,
    decimal AppliedQuantityLitres,
    decimal AppliedFatPercentage,
    decimal AppliedSNFPercentage,
    decimal? AppliedRatePerLitre,
    decimal? CalculatedAmount,
    string? PricingReason,
    DateTimeOffset CalculatedAtUtc,
    string CalculatedBy);

public sealed record PendingMilkPricingBatchResult(
    int SelectedRecords,
    int PricedRecords,
    int StillPendingRecords,
    int SkippedConcurrentRecords,
    IReadOnlyList<string> Errors);
