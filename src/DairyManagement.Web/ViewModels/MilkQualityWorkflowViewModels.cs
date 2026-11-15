using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class MilkQualityQueueViewModel
{
    public IReadOnlyList<MilkQualityCollectionDetails> Items { get; set; } = [];
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public bool UnresolvedOnly { get; set; } = true;
}

public sealed class MilkQualityDetailsViewModel
{
    public MilkQualityCollectionDetails Detail { get; set; } = null!;
    public bool CanRecordTests { get; set; }
    public bool CanDecide { get; set; }
    public bool CanApproveRetest { get; set; }
    public QualitySampleForm Sample { get; set; } = new();
    public QualityTestForm Test { get; set; } = new();
    public QualityDecisionForm Decision { get; set; } = new();
    public QualityRetestForm Retest { get; set; } = new();
    public QualityRetestReviewForm RetestReview { get; set; } = new();
}

public sealed class QualitySampleForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid MilkCollectionId { get; set; }
    [StringLength(80)] public string? SampleNumber { get; set; }
    public DateTimeOffset? CollectedAtUtc { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
}

public sealed class QualityTestForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid SampleId { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? FatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? SNFPercentage { get; set; }
    [Range(typeof(decimal), "-100", "100")] public decimal? TemperatureCelsius { get; set; }
    [Range(typeof(decimal), "0.000001", "999999999999")] public decimal? Density { get; set; }
    [StringLength(32)] public string? DensityUnit { get; set; }
    [Range(typeof(decimal), "0", "999999999999")] public decimal? Acidity { get; set; }
    [StringLength(32)] public string? AcidityUnit { get; set; }
    [StringLength(100)] public string? AcidityMethod { get; set; }
    public MilkAdulterationTestType AdulterationTestType { get; set; } = MilkAdulterationTestType.Other;
    public MilkAdulterationResult AdulterationResult { get; set; } = MilkAdulterationResult.NotTested;
    [StringLength(100)] public string? AdulterationMethod { get; set; }
    [Required, StringLength(100)] public string TestMethod { get; set; } = "";
    [StringLength(100)] public string? DeviceId { get; set; }
    public DateTimeOffset TestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    [StringLength(1000)] public string? Notes { get; set; }
}

public sealed class QualityAdulterationTestForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid SampleId { get; set; }
    public Guid TestAttemptId { get; set; }
    public MilkAdulterationTestType TestType { get; set; } = MilkAdulterationTestType.AddedWater;
    public MilkAdulterationResult Result { get; set; } = MilkAdulterationResult.NotTested;
    [StringLength(100)] public string? Method { get; set; }
    public DateTimeOffset TestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    [StringLength(1000)] public string? Notes { get; set; }
    [StringLength(500)] public string? EvidenceReference { get; set; }
}

public sealed class QualityDecisionAllocationForm
{
    public Guid TestAttemptId { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal AcceptedQuantityLitres { get; set; }
}

public sealed class QualityDecisionForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid CollectionId { get; set; }
    [Required] public string ExpectedCollectionRowVersion { get; set; } = "";
    public List<QualityDecisionAllocationForm> Allocations { get; set; } = [];
    [Range(typeof(decimal), "0", "999999999.999")] public decimal RejectedQuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal HeldQuantityLitres { get; set; }
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
    public Guid? RetestRequestId { get; set; }
}

public sealed class QualityRetestForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid SampleId { get; set; }
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
}

public sealed class QualityRetestReviewForm
{
    public Guid RequestId { get; set; }
    public bool Approve { get; set; }
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
    [Required, StringLength(24)] public string ExpectedRowVersion { get; set; } = "";
}
