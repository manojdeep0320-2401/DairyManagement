using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class MilkCollectionEntryViewModel
{
    [Required] public Guid? FarmerId { get; set; }
    [DataType(DataType.Date)] public DateOnly CollectionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [Required] public ShiftType? ShiftType { get; set; }
    [Required] public MilkType? MilkType { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal QuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal FatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal SNFPercentage { get; set; }
    public Guid? CollectorId { get; set; }
    public Guid? RouteId { get; set; }
    [Required] public Guid ClientEntryId { get; set; } = Guid.NewGuid();
    [Range(typeof(decimal), "-90", "90")] public decimal? Latitude { get; set; }
    [Range(typeof(decimal), "-180", "180")] public decimal? Longitude { get; set; }
    [Range(typeof(decimal), "0", "1000000")] public decimal? LocationAccuracyMeters { get; set; }
    public DateTimeOffset? LocationCapturedAtUtc { get; set; }
    public GpsCaptureStatus LocationCaptureStatus { get; set; } = GpsCaptureStatus.NotProvided;
    public int? GpsPolicyRevision { get; set; }
    [StringLength(128)] public string? DeviceId { get; set; }
    public DateTimeOffset? ClientCreatedAtUtc { get; set; }
    public AnimalMilkSourceStatus AnimalSourceStatus { get; set; } = AnimalMilkSourceStatus.MixedUnknown;
    public bool AnimalAllocationComplete { get; set; }
    public List<MilkAnimalContributionLineViewModel> AnimalContributions { get; set; } = [new()];
}

public sealed class MilkAnimalContributionLineViewModel
{
    public Guid? AnimalId { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal? QuantityLitres { get; set; }
}

public sealed class MilkCollectionSettingsViewModel
{
    [Required, StringLength(100)] public string TimeZoneId { get; set; } = "Asia/Kolkata";
    [Required, Range(0, 3650)] public int? AllowedPastEntryDays { get; set; }
    [Required, Range(0, 3650)] public int? AllowedFutureEntryDays { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? MinimumFatPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? MaximumFatPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? ReviewMinimumFatPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? ReviewMaximumFatPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? MinimumSNFPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? MaximumSNFPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? ReviewMinimumSNFPercentage { get; set; }
    [Required, Range(typeof(decimal), "0", "100")] public decimal? ReviewMaximumSNFPercentage { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal? ReviewAboveQuantityLitres { get; set; }
    [Required] public TenantGpsPolicy GpsPolicy { get; set; } = TenantGpsPolicy.Optional;
    [Range(typeof(decimal), "0.01", "1000000")] public decimal? MaximumGpsAccuracyMeters { get; set; }
    [Range(1, 36500)] public int? GpsRetentionDays { get; set; }
}

public sealed class MilkCollectionCorrectionViewModel
{
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
    [Required] public string ExpectedRowVersion { get; set; } = "";
    [Required] public Guid? FarmerId { get; set; }
    [DataType(DataType.Date)] public DateOnly CollectionDate { get; set; }
    [Required] public ShiftType? ShiftType { get; set; }
    [Required] public MilkType? MilkType { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal QuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal FatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal SNFPercentage { get; set; }
    public Guid? CollectorId { get; set; }
    public Guid? RouteId { get; set; }
    public string FarmerLabel { get; set; } = "";
    public string? CollectorLabel { get; set; }
    public string? RouteLabel { get; set; }
}

public sealed class MilkCollectionPermissionAdminViewModel
{
    public string? UserId { get; set; }
    public TenantMilkCollectionPermission Permission { get; set; }
    public IReadOnlyList<TenantMilkCollectionPermissionUser> Users { get; set; } = [];
    public IReadOnlyList<TenantPermissionGrantDetails> Grants { get; set; } = [];
}

public sealed class MilkCollectionAdjustmentViewModel
{
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
    [Required] public string ExpectedRowVersion { get; set; } = "";
    [Required] public Guid? FarmerId { get; set; }
    [DataType(DataType.Date)] public DateOnly CollectionDate { get; set; }
    [Required] public ShiftType? ShiftType { get; set; }
    [Required] public MilkType? MilkType { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal QuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal FatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal SNFPercentage { get; set; }
    public Guid? CollectorId { get; set; }
    public Guid? RouteId { get; set; }
    public string FarmerLabel { get; set; } = "";
    public string? CollectorLabel { get; set; }
    public string? RouteLabel { get; set; }
    public Guid CollectionId { get; set; }
}
