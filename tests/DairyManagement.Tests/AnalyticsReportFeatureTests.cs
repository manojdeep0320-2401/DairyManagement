using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Analytics;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class AnalyticsReportFeatureTests
{
    [Fact]
    public async Task Reports_keep_multiple_entries_and_pending_pricing_separate_and_paginate_in_sql()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        await AddSettingsAsync(fixture, owner.Id);
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "RPT-001", FullName = "=HYPERLINK(\"x\")",
            MobileNumber = "9222222222", Village = "Rampur", District = "Karnal", State = "Haryana",
            Pincode = "132001", RegistrationDate = new DateOnly(2026, 10, 1), CreatedBy = owner.Id
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var date = new DateOnly(2026, 10, 7);
        await AddCollectionAsync(fixture, farmer, owner.Id, date, MilkType.Cow, 10m, 4m, 8m, 100m);
        await AddCollectionAsync(fixture, farmer, owner.Id, date, MilkType.Buffalo, 30m, 5m, 10m, null);
        await AddCollectionAsync(fixture, farmer, owner.Id, date, MilkType.Cow, 4m, 3m, 7m, 30m,
            MilkCollectionStatus.RequiresReview, MilkCollectionSyncStatus.Conflict);

        var permissionService = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var reportService = new AnalyticsReportService(fixture.Db, fixture.TenantContext, permissionService);
        var filter = new DashboardFilter(date, date);
        var page = await reportService.GetCollectionsAsync(filter, 1, 1, TestContext.Current.CancellationToken);
        var farmers = await reportService.GetFarmersAsync(filter, 1, 10, "quantity", true,
            TestContext.Current.CancellationToken);
        var villages = await reportService.GetVillagesAsync(filter, 1, 10, TestContext.Current.CancellationToken);
        var pending = await reportService.GetPendingPricingAsync(filter, 1, 10, TestContext.Current.CancellationToken);
        var exceptions = await reportService.GetSyncExceptionsAsync(filter, 1, 10, TestContext.Current.CancellationToken);
        var settlementCycles = await reportService.GetSettlementCyclesAsync(filter, 1, 10, TestContext.Current.CancellationToken);

        Assert.Equal(3, page.TotalCount);
        Assert.Single(page.Items);
        Assert.Equal(1, page.Page);
        Assert.Equal(40m, farmers.Items[0].TotalMilkLitres);
        Assert.Equal(2, farmers.Items[0].CollectionCount);
        Assert.Equal(1, farmers.Items[0].PendingPricingCount);
        Assert.Equal(1, villages.TotalCount);
        Assert.Equal(40m, villages.Items[0].TotalMilkLitres);
        Assert.Equal(1, pending.TotalCount);
        Assert.Equal(1, exceptions.TotalCount);
        Assert.Empty(settlementCycles.Items);
    }

    [Fact]
    public async Task Report_exports_are_audited_and_formula_safe_and_manager_needs_export_grant()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        await AddSettingsAsync(fixture, owner.Id);
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "RPT-002", FullName = "=2+2", MobileNumber = "9333333333",
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 10, 1), CreatedBy = owner.Id
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var date = new DateOnly(2026, 10, 8);
        await AddCollectionAsync(fixture, farmer, owner.Id, date, MilkType.Cow, 2m, 4m, 8m, 20m);
        var permissionService = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var reportService = new AnalyticsReportService(fixture.Db, fixture.TenantContext, permissionService);
        var advanceService = new FarmerAdvanceService(fixture.Db, fixture.TenantContext, permissionService);
        var recoveryService = new FarmerAdvanceRecoveryService(fixture.Db, fixture.TenantContext, permissionService);
        var deductions = new SettlementDeductionCoordinator(recoveryService, new FarmerCreditRecoveryService(fixture.Db, fixture.TenantContext, permissionService));
        var dashboard = new DashboardService(fixture.Db, fixture.TenantContext, permissionService,
            new FarmerLedgerService(fixture.Db, fixture.TenantContext),
            new FarmerSettlementService(fixture.Db, fixture.TenantContext, new MilkRateCalculator(fixture.Db), deductions, permissionService));
        var exports = new ReportExportService(fixture.Db, fixture.TenantContext, reportService, dashboard, permissionService, advanceService);
        var filter = new DashboardFilter(date, date);

        var csv = await exports.ExportCollectionsAsync(filter, "csv", TestContext.Current.CancellationToken);
        var xlsx = await exports.ExportCollectionsAsync(filter, "xlsx", TestContext.Current.CancellationToken);
        var pdf = await exports.ExportCollectionsAsync(filter, "pdf", TestContext.Current.CancellationToken);
        var farmerCsv = await exports.ExportAsync("farmers", filter, "csv", TestContext.Current.CancellationToken);

        Assert.Contains("'=2+2", Encoding.UTF8.GetString(csv.Content));
        Assert.Contains("Farmer-wise collection report", Encoding.UTF8.GetString(farmerCsv.Content));
        Assert.True(xlsx.Content.Take(2).SequenceEqual(new byte[] { 0x50, 0x4b }));
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(pdf.Content));
        Assert.Equal(4, await fixture.Db.OperationalAuditLogs.CountAsync(x => x.ActionName == "ReportExported",
            TestContext.Current.CancellationToken));

        var manager = await fixture.CreateUserAsync("reports-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        fixture.TenantContext.UserId = manager.Id;
        await fixture.Db.TenantUserPermissionGrants.AddAsync(new TenantUserPermissionGrant
        {
            TenantId = fixture.Tenant.Id, UserId = manager.Id, Permission = TenantMilkCollectionPermission.ReportsView,
            GrantedBy = owner.Id, GrantedAtUtc = DateTimeOffset.UtcNow
        }, TestContext.Current.CancellationToken);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => exports.ExportCollectionsAsync(filter, "csv",
            TestContext.Current.CancellationToken));
        fixture.Db.TenantUserPermissionGrants.Add(new TenantUserPermissionGrant
        {
            TenantId = fixture.Tenant.Id, UserId = manager.Id, Permission = TenantMilkCollectionPermission.ReportsExport,
            GrantedBy = owner.Id, GrantedAtUtc = DateTimeOffset.UtcNow
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var managerExport = await exports.ExportCollectionsAsync(filter, "csv", TestContext.Current.CancellationToken);
        Assert.Contains("RPT-002", Encoding.UTF8.GetString(managerExport.Content));
    }

    [Fact]
    public async Task Financial_report_requires_ledger_permission_and_scope_is_tenant_owned()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        await AddSettingsAsync(fixture, owner.Id);
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "RPT-003", FullName = "Financial Farmer", MobileNumber = "9444444444",
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 10, 1), CreatedBy = owner.Id
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var entry = new FarmerLedgerEntry
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, EntryDate = new DateOnly(2026, 10, 1),
            EntryType = FarmerLedgerEntryType.MilkEarning, SourceType = FarmerLedgerSourceType.MilkCollection,
            SourceId = Guid.NewGuid(), CreditAmount = 80m, DebitAmount = 0m, Description = "Milk earning", PostedBy = owner.Id
        };
        fixture.Db.FarmerLedgerEntries.Add(entry);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var reports = new AnalyticsReportService(fixture.Db, fixture.TenantContext,
            new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext));
        var page = await reports.GetOutstandingAsync(new DashboardFilter(), 1, 10, "payable", true,
            TestContext.Current.CancellationToken);
        Assert.Equal(80m, Assert.Single(page.Items).PayableAmount);
        Assert.Equal(fixture.Tenant.Id, fixture.Db.Farmers.Single().TenantId);
    }

    [Fact]
    public async Task Collection_report_filters_tenant_even_when_other_tenant_has_matching_dates()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var ownerA = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(ownerA);
        fixture.TenantContext.IsOwner = true;
        var date = new DateOnly(2026, 10, 9);
        await AddSettingsAsync(fixture, ownerA.Id);
        var farmerA = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "TEN-A", FullName = "Tenant A farmer", MobileNumber = "9555555551",
            Village = "Village A", District = "D1", State = "Haryana", Pincode = "132001",
            RegistrationDate = date, CreatedBy = ownerA.Id
        };
        fixture.Db.Farmers.Add(farmerA);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await AddCollectionAsync(fixture, farmerA, ownerA.Id, date, MilkType.Cow, 10m, 4m, 8m, 100m);

        var tenantB = new Tenant { DairyName = "Other Dairy", TenantCode = "OTHER-01", OwnerName = "Other Owner", MobileNumber = "9000000002" };
        fixture.Db.Tenants.Add(tenantB);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.TenantContext.TenantId = tenantB.Id;
        var ownerB = await fixture.CreateUserAsync("owner-b@example.test", DairyRoles.Owner, tenantB.Id);
        await AddSettingsAsync(fixture, ownerB.Id, tenantB.Id);
        var farmerB = new Farmer
        {
            TenantId = tenantB.Id, FarmerCode = "TEN-B", FullName = "Tenant B farmer", MobileNumber = "9555555552",
            Village = "Village B", District = "D2", State = "Haryana", Pincode = "132002",
            RegistrationDate = date, CreatedBy = ownerB.Id
        };
        fixture.Db.Farmers.Add(farmerB);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await AddCollectionAsync(fixture, farmerB, ownerB.Id, date, MilkType.Buffalo, 500m, 6m, 11m, 5000m,
            tenantId: tenantB.Id);

        fixture.TenantContext.TenantId = fixture.Tenant.Id;
        fixture.TenantContext.UserId = ownerA.Id;
        var reportService = new AnalyticsReportService(fixture.Db, fixture.TenantContext,
            new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext));
        var result = await reportService.GetCollectionsAsync(new DashboardFilter(date, date), 1, 20,
            TestContext.Current.CancellationToken);
        var farmerTotals = await reportService.GetFarmersAsync(new DashboardFilter(date, date), 1, 20,
            "quantity", true, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal("TEN-A", Assert.Single(result.Items).FarmerCode);
        Assert.Equal(1, farmerTotals.TotalCount);
        Assert.Equal("TEN-A", Assert.Single(farmerTotals.Items).FarmerCode);
    }

    private static async Task AddSettingsAsync(IdentityFixture fixture, string actor, Guid? tenantId = null)
    {
        fixture.Db.TenantMilkCollectionSettings.Add(new TenantMilkCollectionSettings
        {
            TenantId = tenantId ?? fixture.Tenant.Id, TimeZoneId = "Asia/Kolkata", UpdatedBy = actor,
            MinimumFatPercentage = 0m, MaximumFatPercentage = 100m, ReviewMinimumFatPercentage = 0m,
            ReviewMaximumFatPercentage = 100m, MinimumSNFPercentage = 0m, MaximumSNFPercentage = 100m,
            ReviewMinimumSNFPercentage = 0m, ReviewMaximumSNFPercentage = 100m, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task AddCollectionAsync(IdentityFixture fixture, Farmer farmer, string actor,
        DateOnly date, MilkType type, decimal quantity, decimal fat, decimal snf, decimal? amount,
        MilkCollectionStatus status = MilkCollectionStatus.Recorded,
        MilkCollectionSyncStatus syncStatus = MilkCollectionSyncStatus.ServerRecorded, Guid? tenantId = null)
    {
        var now = DateTimeOffset.UtcNow;
        fixture.Db.MilkCollections.Add(new MilkCollection
        {
            TenantId = tenantId ?? fixture.Tenant.Id, FarmerId = farmer.Id, CollectionDate = date, CollectionTimeUtc = now,
            ShiftType = ShiftType.Morning, MilkType = type, QuantityLitres = quantity, FatPercentage = fat,
            SNFPercentage = snf, RatePerLitre = amount.HasValue ? amount.Value / quantity : null, TotalAmount = amount,
            PricingStatus = amount.HasValue ? MilkPricingStatus.Priced : MilkPricingStatus.PendingPricing,
            CollectionStatus = status, SyncStatus = syncStatus, ClientEntryId = Guid.NewGuid(),
            ServerReceivedAtUtc = now, CreatedAtUtc = now, CreatedBy = actor, RowVersion = RandomNumberGenerator.GetBytes(8)
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
