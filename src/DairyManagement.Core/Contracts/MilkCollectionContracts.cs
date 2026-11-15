using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CreateMilkCollectionRequest(
    [Required] Guid FarmerId,
    [Required] DateOnly CollectionDate,
    [EnumDataType(typeof(ShiftType))] ShiftType ShiftType,
    [EnumDataType(typeof(MilkType))] MilkType MilkType,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres,
    [Range(typeof(decimal), "0", "100")] decimal FatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal SNFPercentage,
    Guid? CollectorId,
    Guid? RouteId,
    [Required] Guid ClientEntryId,
    [Range(typeof(decimal), "-90", "90")] decimal? Latitude = null,
    [Range(typeof(decimal), "-180", "180")] decimal? Longitude = null,
    [Range(typeof(decimal), "0", "1000000")] decimal? LocationAccuracyMeters = null,
    DateTimeOffset? LocationCapturedAtUtc = null,
    [StringLength(128)] string? DeviceId = null,
    DateTimeOffset? ClientCreatedAtUtc = null,
    GpsCaptureStatus LocationCaptureStatus = GpsCaptureStatus.NotProvided,
    int? GpsPolicyRevision = null,
    AnimalMilkSourceStatus? AnimalSourceStatus = null,
    bool AnimalAllocationComplete = false,
    IReadOnlyList<MilkAnimalContributionRequest>? AnimalContributions = null);

public sealed record MilkAnimalContributionRequest(Guid AnimalId,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres,
    [Range(typeof(decimal), "0", "100")] decimal? FatPercentage = null,
    [Range(typeof(decimal), "0", "100")] decimal? SNFPercentage = null);

public sealed record MilkCollectionSettingsRequest(
    [Required, StringLength(100)] string TimeZoneId,
    [Range(0, 3650)] int AllowedPastEntryDays,
    [Range(0, 3650)] int AllowedFutureEntryDays,
    [Range(typeof(decimal), "0", "100")] decimal MinimumFatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal MaximumFatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal ReviewMinimumFatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal ReviewMaximumFatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal MinimumSNFPercentage,
    [Range(typeof(decimal), "0", "100")] decimal MaximumSNFPercentage,
    [Range(typeof(decimal), "0", "100")] decimal ReviewMinimumSNFPercentage,
    [Range(typeof(decimal), "0", "100")] decimal ReviewMaximumSNFPercentage,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal? ReviewAboveQuantityLitres,
    TenantGpsPolicy GpsPolicy = TenantGpsPolicy.Optional,
    [Range(typeof(decimal), "0.01", "1000000")] decimal? MaximumGpsAccuracyMeters = null,
    [Range(1, 36500)] int? GpsRetentionDays = null);

public sealed record MilkCollectionSettingsDetails(
    Guid TenantId,
    string TimeZoneId,
    int AllowedPastEntryDays,
    int AllowedFutureEntryDays,
    decimal MinimumFatPercentage,
    decimal MaximumFatPercentage,
    decimal ReviewMinimumFatPercentage,
    decimal ReviewMaximumFatPercentage,
    decimal MinimumSNFPercentage,
    decimal MaximumSNFPercentage,
    decimal ReviewMinimumSNFPercentage,
    decimal ReviewMaximumSNFPercentage,
    decimal? ReviewAboveQuantityLitres,
    DateTimeOffset UpdatedAtUtc,
    TenantGpsPolicy GpsPolicy,
    int GpsPolicyRevision,
    decimal? MaximumGpsAccuracyMeters,
    int? GpsRetentionDays);

public sealed record MilkCollectionFarmerOption(Guid Id, string FarmerCode, string FullName, string MobileNumber, string Village);

public sealed record MilkCollectionListItem(
    Guid Id,
    Guid FarmerId,
    string FarmerCode,
    string FarmerName,
    string? CollectorName,
    string? RouteName,
    DateOnly CollectionDate,
    ShiftType ShiftType,
    MilkType MilkType,
    decimal QuantityLitres,
    decimal FatPercentage,
    decimal SNFPercentage,
    decimal? RatePerLitre,
    decimal? TotalAmount,
    MilkPricingStatus PricingStatus,
    MilkCollectionStatus CollectionStatus,
    MilkCollectionSyncStatus SyncStatus);

public sealed record MilkCollectionDetails(
    Guid Id,
    Guid TenantId,
    Guid FarmerId,
    string FarmerCode,
    string FarmerName,
    Guid? CollectorId,
    string? CollectorName,
    Guid? RouteId,
    string? RouteName,
    DateOnly CollectionDate,
    DateTimeOffset CollectionTimeUtc,
    ShiftType ShiftType,
    MilkType MilkType,
    decimal QuantityLitres,
    decimal FatPercentage,
    decimal SNFPercentage,
    decimal? RatePerLitre,
    decimal? TotalAmount,
    Guid? MilkRateChartId,
    Guid? MilkRateChartDetailId,
    MilkPricingStatus PricingStatus,
    MilkCollectionStatus CollectionStatus,
    MilkCollectionSyncStatus SyncStatus,
    decimal? Latitude,
    decimal? Longitude,
    decimal? LocationAccuracyMeters,
    DateTimeOffset? LocationCapturedAtUtc,
    GpsCaptureStatus LocationCaptureStatus,
    int GpsPolicyRevision,
    DateTimeOffset? LocationScrubbedAtUtc,
    Guid ClientEntryId,
    string? DeviceId,
    DateTimeOffset? ClientCreatedAtUtc,
    DateTimeOffset ServerReceivedAtUtc,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    string? ReviewReasons,
    string RowVersion,
    bool IsWithdrawalHold = false);

public sealed record MilkCollectionPage(IReadOnlyList<MilkCollectionListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record MilkCollectionCreateResult(MilkCollectionDetails Collection, bool AlreadyProcessed);

public sealed record MilkCollectionDailySummary(
    DateOnly Date,
    int CollectionCount,
    decimal TotalQuantityLitres,
    decimal CowQuantityLitres,
    decimal BuffaloQuantityLitres,
    int RequiresReviewCount,
    int PendingPricingCount,
    decimal? PricedAmount);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MilkCollectionSyncOutcome
{
    Accepted = 1,
    AlreadyProcessed = 2,
    Rejected = 3,
    Conflict = 4,
    RequiresReview = 5
}

public sealed record MilkCollectionSyncEntryRequest(
    Guid FarmerId,
    DateOnly CollectionDate,
    ShiftType ShiftType,
    MilkType MilkType,
    decimal QuantityLitres,
    decimal FatPercentage,
    decimal SNFPercentage,
    Guid? CollectorId,
    Guid? RouteId,
    Guid ClientEntryId,
    decimal? Latitude = null,
    decimal? Longitude = null,
    decimal? LocationAccuracyMeters = null,
    DateTimeOffset? LocationCapturedAtUtc = null,
    string? DeviceId = null,
    DateTimeOffset? ClientCreatedAtUtc = null,
    GpsCaptureStatus LocationCaptureStatus = GpsCaptureStatus.NotProvided,
    int? GpsPolicyRevision = null,
    AnimalMilkSourceStatus? AnimalSourceStatus = null,
    bool AnimalAllocationComplete = false,
    IReadOnlyList<MilkAnimalContributionRequest>? AnimalContributions = null)
{
    public CreateMilkCollectionRequest ToCollectionRequest() => new(FarmerId, CollectionDate, ShiftType, MilkType,
        QuantityLitres, FatPercentage, SNFPercentage, CollectorId, RouteId, ClientEntryId, Latitude, Longitude,
        LocationAccuracyMeters, LocationCapturedAtUtc, DeviceId, ClientCreatedAtUtc, LocationCaptureStatus, GpsPolicyRevision,
        AnimalSourceStatus, AnimalAllocationComplete, AnimalContributions);

    public static implicit operator MilkCollectionSyncEntryRequest(CreateMilkCollectionRequest request) =>
        new(request.FarmerId, request.CollectionDate, request.ShiftType, request.MilkType, request.QuantityLitres,
            request.FatPercentage, request.SNFPercentage, request.CollectorId, request.RouteId, request.ClientEntryId,
            request.Latitude, request.Longitude, request.LocationAccuracyMeters, request.LocationCapturedAtUtc,
            request.DeviceId, request.ClientCreatedAtUtc, request.LocationCaptureStatus, request.GpsPolicyRevision,
            request.AnimalSourceStatus, request.AnimalAllocationComplete, request.AnimalContributions);
}

public sealed record SyncMilkCollectionsRequest([Required, MinLength(1), MaxLength(100)] IReadOnlyList<MilkCollectionSyncEntryRequest> Entries);

public sealed record MilkCollectionSyncItemResult(
    Guid ClientEntryId,
    MilkCollectionSyncOutcome Outcome,
    Guid? CollectionId,
    DateTimeOffset? ServerReceivedAtUtc,
    string? RowVersion,
    string? Message);

public sealed record MilkCollectionSyncResponse(IReadOnlyList<MilkCollectionSyncItemResult> Results);

public sealed record MilkCollectionSyncStatusItem(Guid ClientEntryId, Guid CollectionId,
    DateTimeOffset ServerReceivedAtUtc, MilkCollectionStatus CollectionStatus, string RowVersion);

public sealed record MilkCollectionSyncStatusResponse(IReadOnlyList<MilkCollectionSyncStatusItem> Results);

public sealed record TenantPermissionGrantDetails(Guid Id, string UserId, string FullName, string Email,
    TenantMilkCollectionPermission Permission, DateTimeOffset GrantedAtUtc, string GrantedBy);
public sealed record TenantPermissionGrantRequest([Required] string UserId, TenantMilkCollectionPermission Permission);
public sealed record TenantMilkCollectionPermissionUser(string UserId, string FullName, string Email);

public sealed record MilkCollectionAdjustmentRequest(
    [Required, StringLength(500, MinimumLength = 5)] string Reason,
    [Required] string ExpectedRowVersion,
    [Required] Guid FarmerId,
    DateOnly CollectionDate,
    [EnumDataType(typeof(ShiftType))] ShiftType ShiftType,
    [EnumDataType(typeof(MilkType))] MilkType MilkType,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres,
    [Range(typeof(decimal), "0", "100")] decimal FatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal SNFPercentage,
    Guid? CollectorId,
    Guid? RouteId);
public sealed record MilkCollectionAdjustmentDetails(Guid Id, Guid MilkCollectionId, string Reason,
    MilkCollectionAdjustmentStatus Status, MilkCollectionValues OriginalValues, MilkCollectionValues ProposedValues,
    string RequestedBy, DateTimeOffset RequestedAtUtc, string? ReviewedBy, DateTimeOffset? ReviewedAtUtc,
    string? ReviewNotes, string ExpectedCollectionRowVersion);
public sealed record MilkCollectionAdjustmentResult(MilkCollectionAdjustmentDetails Adjustment);

public sealed record MilkCollectionValues(
    Guid FarmerId,
    Guid? CollectorId,
    Guid? RouteId,
    DateOnly CollectionDate,
    ShiftType ShiftType,
    MilkType MilkType,
    decimal QuantityLitres,
    decimal FatPercentage,
    decimal SNFPercentage);

public sealed record CreateMilkCollectionCorrectionRequest(
    [Required, StringLength(500, MinimumLength = 5)] string Reason,
    [Required] string ExpectedRowVersion,
    [Required] Guid FarmerId,
    DateOnly CollectionDate,
    [EnumDataType(typeof(ShiftType))] ShiftType ShiftType,
    [EnumDataType(typeof(MilkType))] MilkType MilkType,
    [Range(typeof(decimal), "0.001", "999999999.999")] decimal QuantityLitres,
    [Range(typeof(decimal), "0", "100")] decimal FatPercentage,
    [Range(typeof(decimal), "0", "100")] decimal SNFPercentage,
    Guid? CollectorId,
    Guid? RouteId);

public sealed record ReviewMilkCollectionCorrectionRequest([StringLength(500)] string? ReviewNotes);

public sealed record MilkCollectionCorrectionDetails(
    Guid Id,
    Guid MilkCollectionId,
    string FarmerCode,
    string FarmerName,
    string Reason,
    MilkCollectionCorrectionStatus Status,
    MilkCollectionValues BeforeValues,
    MilkCollectionValues ProposedValues,
    string RequestedBy,
    DateTimeOffset RequestedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewNotes,
    string ExpectedCollectionRowVersion);

public sealed record MilkCollectionCorrectionResult(MilkCollectionCorrectionDetails Correction, bool AppliedImmediately);
public sealed record MilkCollectionCorrectionPage(IReadOnlyList<MilkCollectionCorrectionDetails> Items, int Page, int PageSize, int TotalCount);
