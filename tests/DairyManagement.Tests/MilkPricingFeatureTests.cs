using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class MilkPricingFeatureTests
{
    [Fact]
    public void Sql_server_output_clause_is_disabled_for_every_triggered_table()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var db = new ApplicationDbContext(options);

        foreach (var entityType in new[]
                 {
                     typeof(MilkCollection), typeof(MilkRateChart), typeof(MilkRateChartDetail), typeof(MilkPricingHistory)
                 })
        {
            var metadata = db.Model.FindEntityType(entityType);
            Assert.NotNull(metadata);
            Assert.Equal(false, metadata.FindAnnotation("SqlServer:UseSqlOutputClause")?.Value);
        }
    }

    [Fact]
    public async Task Fixed_chart_uses_exact_timestamp_and_rounds_amount_away_from_zero()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddSettingsAsync(fixture, owner.Id, MilkPricingMethod.FixedRate);
        var starts = new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);
        var ends = starts.AddHours(1);
        var earlier = await AddChartAsync(fixture, owner.Id, "COW-V1", MilkPricingMethod.FixedRate,
            starts.AddHours(-1), starts, 2.01m);
        var later = await AddChartAsync(fixture, owner.Id, "COW-V2", MilkPricingMethod.FixedRate,
            starts, null, 4.00m);

        var calculator = new MilkRateCalculator(fixture.Db);
        var atBoundary = await calculator.CalculateAsync(fixture.Tenant.Id, starts, MilkType.Cow,
            0.5m, 4m, 8.5m, TestContext.Current.CancellationToken);
        var beforeBoundary = await calculator.CalculateAsync(fixture.Tenant.Id, starts.AddTicks(-1), MilkType.Cow,
            0.5m, 4m, 8.5m, TestContext.Current.CancellationToken);

        Assert.Equal(MilkPricingStatus.Priced, atBoundary.Status);
        Assert.Equal(later.Id, atBoundary.MilkRateChartId);
        Assert.Equal(4.00m, atBoundary.RatePerLitre);
        Assert.Equal(2.00m, atBoundary.TotalAmount);
        Assert.Equal(earlier.Id, beforeBoundary.MilkRateChartId);
        Assert.Equal(1.01m, beforeBoundary.TotalAmount);
    }

    [Fact]
    public async Task Fat_chart_requires_an_exact_fat_value_and_preserves_pending_when_unmatched()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddSettingsAsync(fixture, owner.Id, MilkPricingMethod.FatBased);
        var start = new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero);
        var chart = new MilkRateChart
        {
            TenantId = fixture.Tenant.Id, ChartCode = "COW-FAT", ChartName = "Fat exact", MilkType = MilkType.Cow,
            PricingMethod = MilkPricingMethod.FatBased, EffectiveFromUtc = start, Status = MilkRateChartStatus.Active,
            CreatedBy = owner.Id, UpdatedBy = owner.Id, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        chart.Details.Add(new MilkRateChartDetail
        {
            TenantId = fixture.Tenant.Id, MilkRateChartId = chart.Id, SortOrder = 0, FatValue = 4.25m,
            RatePerLitre = 38.50m
        });
        fixture.Db.MilkRateCharts.Add(chart);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var calculator = new MilkRateCalculator(fixture.Db);
        var exact = await calculator.CalculateAsync(fixture.Tenant.Id, start.AddMinutes(1), MilkType.Cow,
            10m, 4.25m, 8.5m, TestContext.Current.CancellationToken);
        var unmatched = await calculator.CalculateAsync(fixture.Tenant.Id, start.AddMinutes(1), MilkType.Cow,
            10m, 4.26m, 8.5m, TestContext.Current.CancellationToken);

        Assert.Equal(385.00m, exact.TotalAmount);
        Assert.Equal(MilkPricingStatus.PendingPricing, unmatched.Status);
        Assert.Null(unmatched.RatePerLitre);
        Assert.Null(unmatched.TotalAmount);
    }

    [Fact]
    public async Task Matrix_uses_lower_inclusive_upper_exclusive_bands_and_includes_only_final_upper_edge()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddSettingsAsync(fixture, owner.Id, MilkPricingMethod.FatSnfMatrix);
        var start = new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero);
        var chart = new MilkRateChart
        {
            TenantId = fixture.Tenant.Id, ChartCode = "COW-MATRIX", ChartName = "Matrix", MilkType = MilkType.Cow,
            PricingMethod = MilkPricingMethod.FatSnfMatrix, EffectiveFromUtc = start, Status = MilkRateChartStatus.Active,
            CreatedBy = owner.Id, UpdatedBy = owner.Id, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        var fatBands = new[] { (From: 3.00m, To: 4.00m), (From: 4.00m, To: 5.00m) };
        var snfBands = new[] { (From: 8.00m, To: 8.50m), (From: 8.50m, To: 9.00m) };
        var rate = 10m;
        foreach (var fat in fatBands)
        foreach (var snf in snfBands)
        {
            var isLastFat = fat.To == 5.00m;
            var isLastSnf = snf.To == 9.00m;
            chart.Details.Add(new MilkRateChartDetail
            {
                TenantId = fixture.Tenant.Id, MilkRateChartId = chart.Id, SortOrder = chart.Details.Count,
                FatFrom = fat.From, FatTo = fat.To, FatUpperInclusive = isLastFat,
                SNFFrom = snf.From, SNFTo = snf.To, SNFUpperInclusive = isLastSnf, RatePerLitre = rate++
            });
        }
        fixture.Db.MilkRateCharts.Add(chart);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var calculator = new MilkRateCalculator(fixture.Db);
        var middle = await calculator.CalculateAsync(fixture.Tenant.Id, start.AddMinutes(1), MilkType.Cow,
            1m, 4.00m, 8.50m, TestContext.Current.CancellationToken);
        var finalEdge = await calculator.CalculateAsync(fixture.Tenant.Id, start.AddMinutes(1), MilkType.Cow,
            1m, 5.00m, 9.00m, TestContext.Current.CancellationToken);
        var outside = await calculator.CalculateAsync(fixture.Tenant.Id, start.AddMinutes(1), MilkType.Cow,
            1m, 5.01m, 9.00m, TestContext.Current.CancellationToken);

        Assert.Equal(13m, middle.RatePerLitre);
        Assert.Equal(13m, finalEdge.RatePerLitre);
        Assert.Equal(MilkPricingStatus.PendingPricing, outside.Status);
    }

    [Fact]
    public async Task Pending_processor_prices_only_pending_unsettled_rows_and_writes_history()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        await AddSettingsAsync(fixture, owner.Id, MilkPricingMethod.FixedRate);
        var start = DateTimeOffset.UtcNow.AddHours(-1);
        var chart = await AddChartAsync(fixture, owner.Id, "COW-PENDING", MilkPricingMethod.FixedRate, start, null, 40m);
        var farmer = new DairyManagement.Core.Entities.Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "F-PRICING", FullName = "Pricing Farmer",
            MobileNumber = "+919999000001", Village = "Village", District = "District", State = "State",
            Pincode = "123456", RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow), IsActive = true,
            CreatedBy = owner.Id, UpdatedBy = owner.Id
        };
        fixture.Db.Farmers.Add(farmer);
        var pending = NewCollection(fixture, farmer.Id, owner.Id, start.AddMinutes(5), MilkCollectionStatus.Recorded);
        var settled = NewCollection(fixture, farmer.Id, owner.Id, start.AddMinutes(6), MilkCollectionStatus.Settled);
        fixture.Db.MilkCollections.AddRange(pending, settled);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var processor = new PendingMilkPricingService(fixture.Db, fixture.TenantContext, new MilkRateCalculator(fixture.Db));
        var result = await processor.ProcessAsync(100, TestContext.Current.CancellationToken);
        var saved = await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.Id == pending.Id, TestContext.Current.CancellationToken);
        var savedSettled = await fixture.Db.MilkCollections.AsNoTracking().SingleAsync(x => x.Id == settled.Id, TestContext.Current.CancellationToken);

        Assert.Equal(chart.Id, saved.MilkRateChartId);
        Assert.Equal(40m, saved.RatePerLitre);
        Assert.Equal(400m, saved.TotalAmount);
        Assert.Equal(MilkPricingStatus.Priced, saved.PricingStatus);
        Assert.Equal(MilkPricingStatus.PendingPricing, savedSettled.PricingStatus);
        Assert.Equal(1, result.PricedRecords);
        Assert.Equal(0, result.SkippedConcurrentRecords);
        Assert.Single(await fixture.Db.MilkPricingHistories.Where(x => x.MilkCollectionId == pending.Id).ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Manager_needs_explicit_rate_chart_permission_for_approval_and_activation()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var ownerPermissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var ownerCharts = new MilkRateChartService(fixture.Db, fixture.TenantContext, ownerPermissions,
            new MilkRateCalculator(fixture.Db));
        await ownerCharts.SaveSettingsAsync(new TenantMilkPricingSettingsRequest(MilkPricingMethod.FixedRate,
            MilkPricingMethod.FixedRate), TestContext.Current.CancellationToken);
        var from = new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero);
        var draft = await ownerCharts.CreateDraftAsync(new SaveMilkRateChartRequest("AUTH-COW", "Owner chart",
            MilkType.Cow, MilkPricingMethod.FixedRate, from, null,
            [new MilkRateChartDetailRequest(0, null, null, null, false, null, null, false, 40m)]),
            TestContext.Current.CancellationToken);
        var manager = await fixture.CreateUserAsync("rate-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerPermissions = new TenantMilkCollectionPermissionService(fixture.Db, managerContext);
        var managerCharts = new MilkRateChartService(fixture.Db, managerContext, managerPermissions,
            new MilkRateCalculator(fixture.Db));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerCharts.ApproveAsync(draft.Id,
            draft.RowVersion, TestContext.Current.CancellationToken));
        await ownerPermissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id,
            TenantMilkCollectionPermission.RateChartApprove), TestContext.Current.CancellationToken);
        var approved = await managerCharts.ApproveAsync(draft.Id, draft.RowVersion, TestContext.Current.CancellationToken);
        var active = await managerCharts.ActivateAsync(draft.Id, approved.RowVersion, TestContext.Current.CancellationToken);
        var retired = await managerCharts.RetireAsync(draft.Id, from.AddDays(1), active.RowVersion,
            TestContext.Current.CancellationToken);

        Assert.Equal(MilkRateChartStatus.Approved, approved.Status);
        Assert.Equal(MilkRateChartStatus.Active, active.Status);
        Assert.Equal(MilkRateChartStatus.Retired, retired.Status);
        Assert.Equal(from.AddDays(1), retired.EffectiveToUtc);
    }

    [Fact]
    public async Task Duplicate_chart_versions_keep_unique_numbers_and_can_be_compared()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var service = new MilkRateChartService(fixture.Db, fixture.TenantContext,
            new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext),
            new MilkRateCalculator(fixture.Db));
        await service.SaveSettingsAsync(new TenantMilkPricingSettingsRequest(MilkPricingMethod.FixedRate,
            MilkPricingMethod.FixedRate), TestContext.Current.CancellationToken);
        var original = await service.CreateDraftAsync(new SaveMilkRateChartRequest("VERSION-COW", "Version chart",
            MilkType.Cow, MilkPricingMethod.FixedRate, DateTimeOffset.UtcNow.AddMinutes(1), null,
            [new MilkRateChartDetailRequest(0, null, null, null, false, null, null, false, 40m)]),
            TestContext.Current.CancellationToken);

        var second = await service.DuplicateAsync(original.Id, "VERSION-COW-V2", "Version chart 2",
            TestContext.Current.CancellationToken);
        var third = await service.DuplicateAsync(original.Id, "VERSION-COW-V3", "Version chart 3",
            TestContext.Current.CancellationToken);
        var comparison = await service.CompareVersionsAsync(original.Id, third.Id, TestContext.Current.CancellationToken);
        var history = await service.VersionHistoryAsync(original.Id, TestContext.Current.CancellationToken);

        Assert.Equal(2, second.VersionNumber);
        Assert.Equal(3, third.VersionNumber);
        Assert.Equal(original.Id, comparison.Earlier.Id);
        Assert.Equal(third.Id, comparison.Later.Id);
        Assert.Equal(new[] { 1, 2, 3 }, history.Select(x => x.VersionNumber).Order().ToArray());
    }

    private static async Task AddSettingsAsync(IdentityFixture fixture, string actor, MilkPricingMethod method)
    {
        fixture.Db.TenantMilkPricingSettings.Add(new TenantMilkPricingSettings
        {
            TenantId = fixture.Tenant.Id, CowPricingMethod = method, BuffaloPricingMethod = method,
            UpdatedBy = actor, RowVersion = RandomNumberGenerator.GetBytes(8)
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<MilkRateChart> AddChartAsync(IdentityFixture fixture, string actor, string code,
        MilkPricingMethod method, DateTimeOffset from, DateTimeOffset? to, decimal rate)
    {
        var chart = new MilkRateChart
        {
            TenantId = fixture.Tenant.Id, ChartCode = code, ChartName = code, MilkType = MilkType.Cow,
            PricingMethod = method, EffectiveFromUtc = from, EffectiveToUtc = to, Status = MilkRateChartStatus.Active,
            CreatedBy = actor, UpdatedBy = actor, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        chart.Details.Add(new MilkRateChartDetail
        {
            TenantId = fixture.Tenant.Id, MilkRateChartId = chart.Id, SortOrder = 0, RatePerLitre = rate
        });
        fixture.Db.MilkRateCharts.Add(chart);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return chart;
    }

    private static MilkCollection NewCollection(IdentityFixture fixture, Guid farmerId, string actor,
        DateTimeOffset timestamp, MilkCollectionStatus status) => new()
    {
        TenantId = fixture.Tenant.Id, FarmerId = farmerId, CollectionDate = DateOnly.FromDateTime(timestamp.UtcDateTime),
        CollectionTimeUtc = timestamp, ShiftType = ShiftType.Morning, MilkType = MilkType.Cow, QuantityLitres = 10m,
        FatPercentage = 4m, SNFPercentage = 8.5m, PricingStatus = MilkPricingStatus.PendingPricing,
        CollectionStatus = status, ClientEntryId = Guid.NewGuid(), ServerReceivedAtUtc = timestamp,
        CreatedAtUtc = timestamp, CreatedBy = actor, RowVersion = RandomNumberGenerator.GetBytes(8)
    };
}
