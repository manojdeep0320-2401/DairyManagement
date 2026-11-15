using DairyManagement.Core.Entities;
using Xunit;

namespace DairyManagement.Tests;

public sealed class FarmerSettlementCycleCalculatorTests
{
    [Theory]
    [InlineData(2026, 3, 1, 1, 10)]
    [InlineData(2026, 3, 10, 1, 10)]
    [InlineData(2026, 3, 11, 11, 20)]
    [InlineData(2026, 3, 20, 11, 20)]
    [InlineData(2026, 3, 21, 21, 31)]
    [InlineData(2026, 2, 28, 21, 28)]
    [InlineData(2024, 2, 29, 21, 29)]
    [InlineData(2026, 4, 30, 21, 30)]
    [InlineData(2026, 12, 31, 21, 31)]
    public void Uses_fixed_tenant_local_cycles(int year, int month, int day, int expectedStartDay, int expectedEndDay)
    {
        var cycle = FarmerSettlementCycleCalculator.Calculate(new DateOnly(year, month, day));

        Assert.Equal(new DateOnly(year, month, expectedStartDay), cycle.StartDate);
        Assert.Equal(new DateOnly(year, month, expectedEndDay), cycle.EndDate);
    }

    [Fact]
    public void Cycle_contains_both_inclusive_boundaries_and_excludes_neighboring_cycles()
    {
        var cycle = FarmerSettlementCycleCalculator.Calculate(new DateOnly(2026, 12, 20));

        Assert.True(cycle.Contains(cycle.StartDate));
        Assert.True(cycle.Contains(cycle.EndDate));
        Assert.False(cycle.Contains(cycle.StartDate.AddDays(-1)));
        Assert.False(cycle.Contains(cycle.EndDate.AddDays(1)));
    }
}
