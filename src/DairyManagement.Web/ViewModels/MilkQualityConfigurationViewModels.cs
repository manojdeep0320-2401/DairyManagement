using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class TenantQualityConfigurationPageViewModel
{
    public IReadOnlyList<TenantQualityConfigurationDetails> History { get; set; } = [];
    [DataType(DataType.Date)] public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool QualityTestingRequired { get; set; }
    [Required] public string ExpectedLatestRowVersion { get; set; } = "";
}

public sealed class MilkQualityStandardsPageViewModel
{
    public MilkType? MilkTypeFilter { get; set; }
    public MilkQualityStandardStatus? StatusFilter { get; set; }
    public IReadOnlyList<MilkQualityStandardDetails> Items { get; set; } = [];
}

public sealed class MilkQualityStandardEditViewModel
{
    public Guid? Id { get; set; }
    [Required] public MilkType? MilkType { get; set; }
    [DataType(DataType.Date)] public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [DataType(DataType.Date)] public DateOnly? EffectiveTo { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? MinimumFatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? MaximumFatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? MinimumSNFPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? MaximumSNFPercentage { get; set; }
    [Range(typeof(decimal), "-100", "100")] public decimal? MinimumTemperatureCelsius { get; set; }
    [Range(typeof(decimal), "-100", "100")] public decimal? MaximumTemperatureCelsius { get; set; }
    [Range(typeof(decimal), "0.000001", "999999999999")] public decimal? MinimumDensity { get; set; }
    [Range(typeof(decimal), "0.000001", "999999999999")] public decimal? MaximumDensity { get; set; }
    [StringLength(32)] public string? DensityUnit { get; set; }
    [Range(typeof(decimal), "0", "999999999999")] public decimal? MinimumAcidity { get; set; }
    [Range(typeof(decimal), "0", "999999999999")] public decimal? MaximumAcidity { get; set; }
    [StringLength(32)] public string? AcidityUnit { get; set; }
    [StringLength(100)] public string? AcidityMethod { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    public string ExpectedRowVersion { get; set; } = "";

    public MilkQualityStandardRequest ToRequest() => new(MilkType ?? DairyManagement.Core.Entities.MilkType.Cow,
        EffectiveFrom, EffectiveTo, MinimumFatPercentage, MaximumFatPercentage, MinimumSNFPercentage,
        MaximumSNFPercentage, MinimumTemperatureCelsius, MaximumTemperatureCelsius, MinimumDensity,
        MaximumDensity, DensityUnit, MinimumAcidity, MaximumAcidity, AcidityUnit, AcidityMethod,
        Notes, ExpectedRowVersion);

    public static MilkQualityStandardEditViewModel FromDetails(MilkQualityStandardDetails item) => new()
    {
        Id = item.Id,
        MilkType = item.MilkType,
        EffectiveFrom = item.EffectiveFrom,
        EffectiveTo = item.EffectiveTo,
        MinimumFatPercentage = item.MinimumFatPercentage,
        MaximumFatPercentage = item.MaximumFatPercentage,
        MinimumSNFPercentage = item.MinimumSNFPercentage,
        MaximumSNFPercentage = item.MaximumSNFPercentage,
        MinimumTemperatureCelsius = item.MinimumTemperatureCelsius,
        MaximumTemperatureCelsius = item.MaximumTemperatureCelsius,
        MinimumDensity = item.MinimumDensity,
        MaximumDensity = item.MaximumDensity,
        DensityUnit = item.DensityUnit,
        MinimumAcidity = item.MinimumAcidity,
        MaximumAcidity = item.MaximumAcidity,
        AcidityUnit = item.AcidityUnit,
        AcidityMethod = item.AcidityMethod,
        Notes = item.Notes,
        ExpectedRowVersion = item.RowVersion
    };
}
