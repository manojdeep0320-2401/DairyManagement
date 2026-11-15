using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

/// <summary>Deterministic tenant-scoped pricing lookup. Unknown/missing rates always remain null.</summary>
public sealed class MilkRateCalculator(ApplicationDbContext db) : IMilkRateCalculator
{
    public async Task<MilkPricingResult> CalculateAsync(Guid tenantId, DateTimeOffset pricingTimestampUtc,
        MilkType milkType, decimal quantityLitres, decimal fatPercentage, decimal snfPercentage,
        CancellationToken cancellationToken)
    {
        var timestamp = pricingTimestampUtc.ToUniversalTime();
        var settings = await db.TenantMilkPricingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken);
        var configuredMethod = milkType switch
        {
            MilkType.Cow => settings?.CowPricingMethod,
            MilkType.Buffalo => settings?.BuffaloPricingMethod,
            _ => null
        };
        if (!configuredMethod.HasValue)
            return Pending(timestamp, "This dairy has not configured a pricing method for this milk type.");

        var chart = await db.MilkRateCharts.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.MilkType == milkType && x.PricingMethod == configuredMethod
                && (x.Status == MilkRateChartStatus.Active || x.Status == MilkRateChartStatus.Retired)
                && x.EffectiveFromUtc <= timestamp && (!x.EffectiveToUtc.HasValue || timestamp < x.EffectiveToUtc.Value))
            .SingleOrDefaultAsync(cancellationToken);
        if (chart is null)
            return Pending(timestamp, "No approved and active rate chart applies at the collection timestamp.");

        var details = await db.MilkRateChartDetails.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.MilkRateChartId == chart.Id)
            .ToListAsync(cancellationToken);
        var match = chart.PricingMethod switch
        {
            MilkPricingMethod.FixedRate => details.Count == 1 ? details[0] : null,
            MilkPricingMethod.FatBased => details.SingleOrDefault(x => x.FatValue == fatPercentage),
            MilkPricingMethod.FatSnfMatrix => details.SingleOrDefault(x => Matches(x, fatPercentage, snfPercentage)),
            _ => null
        };
        if (match is null)
            return Pending(timestamp, "The collection Fat/SNF values do not match a rate in the active chart.");

        var rate = decimal.Round(match.RatePerLitre, 2, MidpointRounding.AwayFromZero);
        var amount = decimal.Round(quantityLitres * rate, 2, MidpointRounding.AwayFromZero);
        return new MilkPricingResult(MilkPricingStatus.Priced, rate, amount, chart.Id, match.Id,
            chart.PricingMethod, timestamp, null);
    }

    private static bool Matches(MilkRateChartDetail detail, decimal fat, decimal snf) =>
        detail.FatFrom.HasValue && detail.FatTo.HasValue && detail.SNFFrom.HasValue && detail.SNFTo.HasValue
        && IsInside(fat, detail.FatFrom.Value, detail.FatTo.Value, detail.FatUpperInclusive)
        && IsInside(snf, detail.SNFFrom.Value, detail.SNFTo.Value, detail.SNFUpperInclusive);

    private static bool IsInside(decimal value, decimal from, decimal to, bool includeUpper) =>
        value >= from && (value < to || includeUpper && value == to);

    private static MilkPricingResult Pending(DateTimeOffset timestamp, string reason) =>
        new(MilkPricingStatus.PendingPricing, null, null, null, null, null, timestamp, reason);
}
