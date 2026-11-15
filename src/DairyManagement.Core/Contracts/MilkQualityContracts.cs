using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CreateMilkQualitySampleRequest(Guid IdempotencyKey, Guid MilkCollectionId, string? SampleNumber,
    DateTimeOffset? CollectedAtUtc, string? Notes);

public sealed record RecordMilkQualityTestRequest(
    Guid IdempotencyKey,
    [Range(typeof(decimal), "0", "100")] decimal? FatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal? SNFPercentage,
    [Range(typeof(decimal), "-100", "100")] decimal? TemperatureCelsius,
    [Range(typeof(decimal), "0.000001", "999999999999")] decimal? Density,
    [StringLength(32)] string? DensityUnit,
    [Range(typeof(decimal), "0", "999999999999")] decimal? Acidity,
    [StringLength(32)] string? AcidityUnit,
    [StringLength(100)] string? AcidityMethod,
    MilkAdulterationResult AdulterationResult,
    [StringLength(100)] string? AdulterationMethod,
    [Required, StringLength(100)] string TestMethod,
    [StringLength(100)] string? DeviceId,
    DateTimeOffset TestedAtUtc,
    [StringLength(1000)] string? Notes)
{
    public MilkAdulterationTestType AdulterationTestType { get; init; } = MilkAdulterationTestType.Other;
}

public sealed record RecordMilkAdulterationTestRequest(Guid IdempotencyKey,
    MilkAdulterationTestType TestType, MilkAdulterationResult Result,
    [StringLength(100)] string? Method, DateTimeOffset TestedAtUtc,
    [StringLength(1000)] string? Notes, [StringLength(500)] string? EvidenceReference);

public sealed record RequestMilkRetestRequest(Guid IdempotencyKey, [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record ReviewMilkRetestRequest(bool Approve, [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required, StringLength(24)] string ExpectedRowVersion);

public sealed record MilkQualityDecisionAllocationRequest(Guid TestAttemptId,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal AcceptedQuantityLitres);

public sealed record RecordMilkQualityDecisionRequest(
    Guid IdempotencyKey,
    [Required] IReadOnlyList<MilkQualityDecisionAllocationRequest> Allocations,
    [Range(typeof(decimal), "0", "999999999.999")] decimal RejectedQuantityLitres,
    [Range(typeof(decimal), "0", "999999999.999")] decimal HeldQuantityLitres,
    [Required, StringLength(500, MinimumLength = 3)] string Reason,
    Guid? RetestRequestId,
    [StringLength(24)] string? ExpectedCollectionRowVersion);

public sealed record MilkQualityTestAttemptDetails(Guid Id, int AttemptNumber, Guid SampleId, Guid? StandardId,
    MilkQualityAssessmentStatus AssessmentStatus, decimal? FatPercentage, decimal? SNFPercentage,
    decimal? TemperatureCelsius, decimal? Density, string? DensityUnit, decimal? Acidity,
    string? AcidityUnit, string? AcidityMethod, MilkAdulterationResult AdulterationResult,
    string? AdulterationMethod, string TestMethod, string? DeviceId, DateTimeOffset TestedAtUtc,
    string TestedBy, string? Notes, IReadOnlyList<MilkAdulterationTestDetails>? AdulterationTests = null);

public sealed record MilkAdulterationTestDetails(Guid Id, MilkAdulterationTestType TestType,
    MilkAdulterationResult Result, string? Method, DateTimeOffset TestedAtUtc,
    string TestedBy, string? Notes, string? EvidenceReference);

public sealed record MilkQualitySampleDetails(Guid Id, Guid MilkCollectionId, string SampleNumber,
    MilkQualitySampleType SampleType, MilkQualitySampleStatus Status, DateTimeOffset CollectedAtUtc,
    string CollectedBy, string? Notes, IReadOnlyList<MilkQualityTestAttemptDetails> Attempts);

public sealed record MilkQualityRetestDetails(Guid Id, Guid SampleId, MilkQualityRetestStatus Status,
    string Reason, string RequestedBy, DateTimeOffset RequestedAtUtc, string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc, string? ReviewReason, string RowVersion,
    IReadOnlyList<MilkQualityRetestHistoryDetails>? History = null);

public sealed record MilkQualityRetestHistoryDetails(MilkQualityRetestHistoryAction Action,
    string PerformedBy, DateTimeOffset PerformedAtUtc, string? Reason, Guid? TestAttemptId);

public sealed record MilkQualityDecisionDetails(Guid Id, int SequenceNumber, MilkQualityDecisionStatus Status,
    decimal AcceptedQuantityLitres, decimal RejectedQuantityLitres, decimal HeldQuantityLitres,
    string Reason, Guid? RetestRequestId, string DecidedBy, DateTimeOffset DecidedAtUtc,
    IReadOnlyList<MilkQualityDecisionAllocationRequest> Allocations);

public sealed record MilkQualityCollectionDetails(Guid CollectionId, string FarmerCode, string FarmerName,
    DateOnly CollectionDate, MilkType MilkType, decimal OriginalQuantityLitres, decimal OriginalFatPercentage,
    decimal OriginalSNFPercentage, bool QualityTestingRequired, MilkPricingStatus PricingStatus,
    decimal? PayableQuantityLitres, decimal? PayableAmount, MilkQualityDecisionDetails? CurrentDecision,
    IReadOnlyList<MilkQualitySampleDetails> Samples, IReadOnlyList<MilkQualityRetestDetails> RetestRequests,
    string RowVersion, bool CollectionRequiresReview = false, bool SyncConflict = false, Guid? FarmerId = null);

public enum MilkQualityAlertType
{
    PendingReview = 1,
    HeldQuantity = 2,
    RejectedQuantity = 3,
    FatOutsideStandard = 4,
    SNFOutsideStandard = 5,
    TemperatureOutsideStandard = 6,
    OtherMeasurementOutsideStandard = 7,
    PositiveAdulteration = 8
}

public sealed record MilkQualityAlertDetails(string AlertKey, MilkQualityAlertType Type,
    Guid CollectionId, string FarmerCode, string FarmerName, DateOnly CollectionDate,
    string Summary, Guid? SampleId, Guid? TestAttemptId, Guid? AssayId, DateTimeOffset DetectedAtUtc);
