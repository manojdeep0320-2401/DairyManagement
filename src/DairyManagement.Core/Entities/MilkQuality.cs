namespace DairyManagement.Core.Entities;

/// <summary>Effective-dated tenant switch; a new row is created for every configuration change.</summary>
public sealed class TenantQualityConfiguration : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public int VersionNumber { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public bool QualityTestingRequired { get; set; }
    public bool IsSeededDefault { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum MilkQualityStandardStatus
{
    Draft = 1,
    Approved = 2,
    Retired = 3
}

/// <summary>
/// Optional tenant-defined thresholds for a specific milk type and effective period.
/// Null limits mean that the dairy has chosen not to enforce that measurement.
/// </summary>
public sealed class MilkQualityStandard : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public MilkType MilkType { get; set; }
    public int VersionNumber { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    /// <summary>Exclusive end date. Null means the standard has no scheduled end.</summary>
    public DateOnly? EffectiveTo { get; set; }
    public MilkQualityStandardStatus Status { get; set; } = MilkQualityStandardStatus.Draft;
    public decimal? MinimumFatPercentage { get; set; }
    public decimal? MaximumFatPercentage { get; set; }
    public decimal? MinimumSNFPercentage { get; set; }
    public decimal? MaximumSNFPercentage { get; set; }
    public decimal? MinimumTemperatureCelsius { get; set; }
    public decimal? MaximumTemperatureCelsius { get; set; }
    public decimal? MinimumDensity { get; set; }
    public decimal? MaximumDensity { get; set; }
    public string? DensityUnit { get; set; }
    public decimal? MinimumAcidity { get; set; }
    public decimal? MaximumAcidity { get; set; }
    public string? AcidityUnit { get; set; }
    public string? AcidityMethod { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ApprovedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum MilkQualitySampleType { Routine = 1, Retest = 2 }
public enum MilkQualitySampleStatus { AwaitingTest = 1, Tested = 2, Cancelled = 3 }
public enum MilkAdulterationTestType { AddedWater = 1, Starch = 2, Detergent = 3, Neutralizers = 4, Urea = 5, Other = 6 }
public enum MilkAdulterationResult { Positive = 1, Negative = 2, Inconclusive = 3, NotTested = 4 }
public enum MilkQualityAssessmentStatus { NotConfigured = 1, Incomplete = 2, WithinStandard = 3, OutsideStandard = 4 }
public enum MilkQualityDecisionStatus { Accepted = 1, PartiallyAccepted = 2, OnHold = 3, Rejected = 4 }
public enum MilkQualityRetestStatus { PendingApproval = 1, Approved = 2, Rejected = 3, Consumed = 4 }

/// <summary>A physical sample linked to exactly one original collection; its test attempts remain immutable.</summary>
public sealed class MilkQualitySample : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string SampleNumber { get; set; }
    public MilkQualitySampleType SampleType { get; set; } = MilkQualitySampleType.Routine;
    public MilkQualitySampleStatus Status { get; set; } = MilkQualitySampleStatus.AwaitingTest;
    public DateTimeOffset CollectedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CollectedBy { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<MilkQualityTestAttempt> Attempts { get; set; } = [];
}

/// <summary>Append-only result for a sample attempt. Adulteration is a separately recorded explicit assay result.</summary>
public sealed class MilkQualityTestAttempt : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkQualitySampleId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public int AttemptNumber { get; set; }
    public Guid? MilkQualityStandardId { get; set; }
    public MilkQualityAssessmentStatus AssessmentStatus { get; set; }
    public decimal? FatPercentage { get; set; }
    public decimal? SNFPercentage { get; set; }
    public decimal? TemperatureCelsius { get; set; }
    public decimal? Density { get; set; }
    public string? DensityUnit { get; set; }
    public decimal? Acidity { get; set; }
    public string? AcidityUnit { get; set; }
    public string? AcidityMethod { get; set; }
    public required string TestMethod { get; set; }
    public string? DeviceId { get; set; }
    public DateTimeOffset TestedAtUtc { get; set; }
    public required string TestedBy { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<MilkAdulterationTest> AdulterationTests { get; set; } = [];
}

/// <summary>Separate assay result for one immutable test attempt, including an explicit NotTested outcome.</summary>
public sealed class MilkAdulterationTest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkQualityTestAttemptId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public MilkAdulterationTestType TestType { get; set; } = MilkAdulterationTestType.Other;
    public MilkAdulterationResult Result { get; set; } = MilkAdulterationResult.NotTested;
    public string? Method { get; set; }
    public string? Notes { get; set; }
    public string? EvidenceReference { get; set; }
    public DateTimeOffset TestedAtUtc { get; set; }
    public required string TestedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Append-only decision for a collection. A later decision supersedes it by sequence and reason.</summary>
public sealed class MilkQualityDecision : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public int SequenceNumber { get; set; }
    public MilkQualityDecisionStatus Status { get; set; }
    public decimal AcceptedQuantityLitres { get; set; }
    public decimal RejectedQuantityLitres { get; set; }
    public decimal HeldQuantityLitres { get; set; }
    public string RequiredReason { get; set; } = "";
    public Guid? RetestRequestId { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string DecidedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<MilkQualityDecisionAllocation> Allocations { get; set; } = [];
}

/// <summary>Maps accepted litres to the exact immutable test result used for pricing.</summary>
public sealed class MilkQualityDecisionAllocation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkQualityDecisionId { get; set; }
    public Guid MilkQualityTestAttemptId { get; set; }
    public decimal AcceptedQuantityLitres { get; set; }
}

/// <summary>Owner/quality-manager reviewed authorization; one approved request authorizes one additional test attempt.</summary>
public sealed class MilkQualityRetestRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkQualitySampleId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public MilkQualityRetestStatus Status { get; set; } = MilkQualityRetestStatus.PendingApproval;
    public string RequiredReason { get; set; } = "";
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public Guid? ConsumedTestAttemptId { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum MilkQualityRetestHistoryAction { Requested = 1, Approved = 2, Rejected = 3, Consumed = 4 }

/// <summary>Append-only audit trail of retest request, review and consumption transitions.</summary>
public sealed class MilkQualityRetestHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkQualityRetestRequestId { get; set; }
    public MilkQualityRetestHistoryAction Action { get; set; }
    public required string PerformedBy { get; set; }
    public DateTimeOffset PerformedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Reason { get; set; }
    public Guid? MilkQualityTestAttemptId { get; set; }
}

/// <summary>Per accepted test-allocation rate quote; snapshots exact rate-chart lookup for audit and recalculation safety.</summary>
public sealed class MilkQualityPriceSegment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid MilkQualityDecisionId { get; set; }
    public Guid MilkQualityDecisionAllocationId { get; set; }
    public Guid? MilkRateChartId { get; set; }
    public Guid? MilkRateChartDetailId { get; set; }
    public DateTimeOffset PricingTimestampUtc { get; set; }
    public decimal AppliedQuantityLitres { get; set; }
    public decimal AppliedFatPercentage { get; set; }
    public decimal AppliedSNFPercentage { get; set; }
    public decimal? RatePerLitre { get; set; }
    public decimal? Amount { get; set; }
    public MilkPricingStatus Status { get; set; }
    public string? PricingReason { get; set; }
    public DateTimeOffset CalculatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CalculatedBy { get; set; }
}
