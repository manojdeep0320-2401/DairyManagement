using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record TenantQualityConfigurationRequest(
    DateOnly EffectiveFrom,
    bool QualityTestingRequired,
    [Required, StringLength(24)] string ExpectedLatestRowVersion);

public sealed record TenantQualityConfigurationDetails(
    Guid Id,
    int VersionNumber,
    DateOnly EffectiveFrom,
    bool QualityTestingRequired,
    bool IsSeededDefault,
    DateTimeOffset CreatedAtUtc,
    string? CreatedBy,
    string RowVersion);

public sealed record MilkQualityStandardRequest(
    [EnumDataType(typeof(MilkType))] MilkType MilkType,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    [Range(typeof(decimal), "0", "100")] decimal? MinimumFatPercentage = null,
    [Range(typeof(decimal), "0", "100")] decimal? MaximumFatPercentage = null,
    [Range(typeof(decimal), "0", "100")] decimal? MinimumSNFPercentage = null,
    [Range(typeof(decimal), "0", "100")] decimal? MaximumSNFPercentage = null,
    [Range(typeof(decimal), "-100", "100")] decimal? MinimumTemperatureCelsius = null,
    [Range(typeof(decimal), "-100", "100")] decimal? MaximumTemperatureCelsius = null,
    [Range(typeof(decimal), "0.000001", "999999999999")] decimal? MinimumDensity = null,
    [Range(typeof(decimal), "0.000001", "999999999999")] decimal? MaximumDensity = null,
    [StringLength(32)] string? DensityUnit = null,
    [Range(typeof(decimal), "0", "999999999999")] decimal? MinimumAcidity = null,
    [Range(typeof(decimal), "0", "999999999999")] decimal? MaximumAcidity = null,
    [StringLength(32)] string? AcidityUnit = null,
    [StringLength(100)] string? AcidityMethod = null,
    [StringLength(500)] string? Notes = null,
    [StringLength(24)] string ExpectedRowVersion = "");

public sealed record MilkQualityStandardDetails(
    Guid Id,
    MilkType MilkType,
    int VersionNumber,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    MilkQualityStandardStatus Status,
    decimal? MinimumFatPercentage,
    decimal? MaximumFatPercentage,
    decimal? MinimumSNFPercentage,
    decimal? MaximumSNFPercentage,
    decimal? MinimumTemperatureCelsius,
    decimal? MaximumTemperatureCelsius,
    decimal? MinimumDensity,
    decimal? MaximumDensity,
    string? DensityUnit,
    decimal? MinimumAcidity,
    decimal? MaximumAcidity,
    string? AcidityUnit,
    string? AcidityMethod,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? ApprovedBy,
    string RowVersion);

public sealed record MilkQualityStandardApprovalRequest([Required, StringLength(24)] string ExpectedRowVersion);
public sealed record RetireMilkQualityStandardRequest(DateOnly EffectiveTo,
    [Required, StringLength(24)] string ExpectedRowVersion);
