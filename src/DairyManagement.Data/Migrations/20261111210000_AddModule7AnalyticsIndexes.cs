using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261111210000_AddModule7AnalyticsIndexes")]
public sealed class AddModule7AnalyticsIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_MilkCollections_Tenant_Date_MilkType",
            table: "MilkCollections",
            columns: new[] { "TenantId", "CollectionDate", "MilkType" });

        migrationBuilder.CreateIndex(
            name: "IX_MilkCollections_Tenant_PricingStatus_Date",
            table: "MilkCollections",
            columns: new[] { "TenantId", "PricingStatus", "CollectionDate" });

        migrationBuilder.CreateIndex(
            name: "IX_MilkCollections_Tenant_SyncStatus_Date",
            table: "MilkCollections",
            columns: new[] { "TenantId", "SyncStatus", "CollectionDate" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_MilkCollections_Tenant_Date_MilkType", "MilkCollections");
        migrationBuilder.DropIndex("IX_MilkCollections_Tenant_PricingStatus_Date", "MilkCollections");
        migrationBuilder.DropIndex("IX_MilkCollections_Tenant_SyncStatus_Date", "MilkCollections");
    }
}
