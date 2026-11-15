using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Core.Entities;

public enum MilkPricingMethod
{
    FixedRate = 1,
    FatBased = 2,
    FatSnfMatrix = 3
}

public enum MilkRateChartStatus
{
    Draft = 1,
    Approved = 2,
    Active = 3,
    Retired = 4
}

public enum MilkPricingAction
{
    CollectionCreatedPending = 1,
    CollectionAutomaticallyPriced = 2,
    PendingCollectionPriced = 3,
    PendingCollectionAttempted = 4,
    QualityDecisionPriced = 5,
    QualityDecisionPending = 6
}

/// <summary>Tenant-specific choices used by milk pricing. No rates are seeded.</summary>
public sealed class TenantMilkPricingSettings : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public MilkPricingMethod? CowPricingMethod { get; set; }
    public MilkPricingMethod? BuffaloPricingMethod { get; set; }
    public int AmountDecimalPlaces { get; set; } = 2;
    public int RateDecimalPlaces { get; set; } = 2;
    public MidpointRounding MidpointRoundingMode { get; set; } = MidpointRounding.AwayFromZero;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// One immutable, tenant-scoped rate chart version. A new version has a new code and points to
/// its predecessor, so the code remains unique while version history is still traversable.
/// </summary>
public sealed class MilkRateChart : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string ChartCode { get; set; }
    public required string ChartName { get; set; }
    public MilkType MilkType { get; set; }
    public MilkPricingMethod PricingMethod { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public MilkRateChartStatus Status { get; set; } = MilkRateChartStatus.Draft;
    public int VersionNumber { get; set; } = 1;
    public Guid? PreviousVersionId { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ActivatedBy { get; set; }
    public DateTimeOffset? ActivatedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public required string UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<MilkRateChartDetail> Details { get; set; } = [];
}

/// <summary>
/// Fixed charts use one detail with only RatePerLitre. Fat charts use FatValue. Matrix charts use
/// Fat/SNF ranges; upper-bound inclusion flags are validated from the final band in each axis.
/// </summary>
public sealed class MilkRateChartDetail : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkRateChartId { get; set; }
    public int SortOrder { get; set; }
    public decimal? FatValue { get; set; }
    public decimal? FatFrom { get; set; }
    public decimal? FatTo { get; set; }
    public bool FatUpperInclusive { get; set; }
    public decimal? SNFFrom { get; set; }
    public decimal? SNFTo { get; set; }
    public bool SNFUpperInclusive { get; set; }
    public decimal RatePerLitre { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Append-only evidence for every initial or pending-collection pricing decision.</summary>
public sealed class MilkPricingHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid? MilkRateChartId { get; set; }
    public Guid? MilkRateChartDetailId { get; set; }
    public Guid? PreviousPricingHistoryId { get; set; }
    public MilkType MilkType { get; set; }
    public MilkPricingStatus PricingStatus { get; set; }
    public MilkPricingAction PricingAction { get; set; }
    public DateTimeOffset PricingTimestampUtc { get; set; }
    public decimal AppliedQuantityLitres { get; set; }
    public decimal AppliedFatPercentage { get; set; }
    public decimal AppliedSNFPercentage { get; set; }
    public decimal? AppliedRatePerLitre { get; set; }
    public decimal? CalculatedAmount { get; set; }
    public string? PricingReason { get; set; }
    public DateTimeOffset CalculatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CalculatedBy { get; set; }
}
