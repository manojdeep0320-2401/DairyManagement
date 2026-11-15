using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class MilkPricingSettingsViewModel
{
    [EnumDataType(typeof(MilkPricingMethod))] public MilkPricingMethod? CowPricingMethod { get; set; }
    [EnumDataType(typeof(MilkPricingMethod))] public MilkPricingMethod? BuffaloPricingMethod { get; set; }
    public string? ExpectedRowVersion { get; set; }
}

public sealed class MilkRateChartEditViewModel
{
    public Guid? Id { get; set; }
    [Required, StringLength(40, MinimumLength = 2)] public string ChartCode { get; set; } = "";
    [Required, StringLength(120, MinimumLength = 2)] public string ChartName { get; set; } = "";
    [Required] public MilkType? MilkType { get; set; }
    [Required] public MilkPricingMethod? PricingMethod { get; set; }
    [Required, DataType(DataType.DateTime)] public DateTime EffectiveFromLocal { get; set; }
    [DataType(DataType.DateTime)] public DateTime? EffectiveToLocal { get; set; }
    public string? ExpectedRowVersion { get; set; }
    public MilkRateChartStatus? Status { get; set; }
    public string TimeZoneName { get; set; } = "Asia/Kolkata";
    public List<MilkRateChartDetailEditViewModel> Details { get; set; } = [new()];

    public SaveMilkRateChartRequest ToRequest(TimeZoneInfo timeZone)
    {
        var items = Details.Select((item, index) => new MilkRateChartDetailRequest(index, item.FatValue,
            item.FatFrom, item.FatTo, item.FatUpperInclusive, item.SNFFrom, item.SNFTo,
            item.SNFUpperInclusive, item.RatePerLitre)).ToList();
        return new SaveMilkRateChartRequest(ChartCode, ChartName, MilkType ?? 0, PricingMethod ?? 0,
            LocalToUtc(EffectiveFromLocal, timeZone), EffectiveToLocal.HasValue ? LocalToUtc(EffectiveToLocal.Value, timeZone) : null,
            items, ExpectedRowVersion);
    }

    private static DateTimeOffset LocalToUtc(DateTime value, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
            throw new ArgumentException("The selected local date/time is invalid or ambiguous for this dairy's time zone.");
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}

public sealed class MilkRateChartDetailEditViewModel
{
    public decimal? FatValue { get; set; }
    public decimal? FatFrom { get; set; }
    public decimal? FatTo { get; set; }
    public bool FatUpperInclusive { get; set; }
    public decimal? SNFFrom { get; set; }
    public decimal? SNFTo { get; set; }
    public bool SNFUpperInclusive { get; set; }
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] public decimal RatePerLitre { get; set; }
}

public sealed class MilkRateChartDuplicateViewModel
{
    public Guid SourceChartId { get; set; }
    [Required, StringLength(40, MinimumLength = 2)] public string NewChartCode { get; set; } = "";
    [Required, StringLength(120, MinimumLength = 2)] public string NewChartName { get; set; } = "";
}

public sealed class MilkPricingPreviewViewModel
{
    [Required] public MilkType? MilkType { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal QuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal FatPercentage { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal SNFPercentage { get; set; }
    [Required] public DateTime PricingAtLocal { get; set; }
    public string TimeZoneName { get; set; } = "Asia/Kolkata";
    public MilkPricingResult? Result { get; set; }

    public MilkPricingPreviewRequest ToRequest(TimeZoneInfo timeZone)
    {
        var local = DateTime.SpecifyKind(PricingAtLocal, DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(local) || timeZone.IsAmbiguousTime(local))
            throw new ArgumentException("The selected local date/time is invalid or ambiguous for this dairy's time zone.");
        var timestamp = new DateTimeOffset(local, timeZone.GetUtcOffset(local)).ToUniversalTime();
        return new MilkPricingPreviewRequest(MilkType ?? 0, QuantityLitres, FatPercentage, SNFPercentage, timestamp);
    }
}
