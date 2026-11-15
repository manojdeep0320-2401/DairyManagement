namespace DairyManagement.Core.Entities;

/// <summary>A fixed tenant-local payment period: 1–10, 11–20, or 21–month-end.</summary>
public readonly record struct FarmerSettlementCycle(DateOnly StartDate, DateOnly EndDate)
{
    public bool Contains(DateOnly businessDate) => businessDate >= StartDate && businessDate <= EndDate;
}

public static class FarmerSettlementCycleCalculator
{
    public static FarmerSettlementCycle Calculate(DateOnly tenantLocalBusinessDate)
    {
        var lastDay = DateTime.DaysInMonth(tenantLocalBusinessDate.Year, tenantLocalBusinessDate.Month);
        var startDay = tenantLocalBusinessDate.Day switch
        {
            <= 10 => 1,
            <= 20 => 11,
            _ => 21
        };
        var endDay = startDay switch
        {
            1 => 10,
            11 => 20,
            _ => lastDay
        };

        return new FarmerSettlementCycle(
            new DateOnly(tenantLocalBusinessDate.Year, tenantLocalBusinessDate.Month, startDay),
            new DateOnly(tenantLocalBusinessDate.Year, tenantLocalBusinessDate.Month, endDay));
    }
}
