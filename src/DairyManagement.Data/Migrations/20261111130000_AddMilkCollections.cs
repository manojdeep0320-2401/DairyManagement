using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMilkCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Farmers_Id_TenantId",
                table: "Farmers",
                columns: new[] { "Id", "TenantId" });

            migrationBuilder.CreateTable(
                name: "MilkCollections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CollectionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CollectionTimeUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ShiftType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MilkType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    FatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PricingStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CollectionStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SyncStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    LocationAccuracyMeters = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    LocationCapturedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClientEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ClientCreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ServerReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewReasons = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkCollections", x => x.Id);
                    table.UniqueConstraint("AK_MilkCollections_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkCollections_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollections_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollections_CollectionRoutes_RouteId_TenantId",
                        columns: x => new { x.RouteId, x.TenantId },
                        principalTable: "CollectionRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollections_Collectors_CollectorId_TenantId",
                        columns: x => new { x.CollectorId, x.TenantId },
                        principalTable: "Collectors",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollections_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollections_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantMilkCollectionSettings",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AllowedPastEntryDays = table.Column<int>(type: "int", nullable: false),
                    AllowedFutureEntryDays = table.Column<int>(type: "int", nullable: false),
                    MinimumFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MaximumFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ReviewMinimumFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ReviewMaximumFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MinimumSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MaximumSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ReviewMinimumSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ReviewMaximumSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ReviewAboveQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantMilkCollectionSettings", x => x.TenantId);
                    table.ForeignKey(
                        name: "FK_TenantMilkCollectionSettings_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantMilkCollectionSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_CollectorId_TenantId",
                table: "MilkCollections",
                columns: new[] { "CollectorId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_CreatedBy_TenantId",
                table: "MilkCollections",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_FarmerId_TenantId",
                table: "MilkCollections",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_RouteId_TenantId",
                table: "MilkCollections",
                columns: new[] { "RouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_Tenant_Collector_Date",
                table: "MilkCollections",
                columns: new[] { "TenantId", "CollectorId", "CollectionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_Tenant_Date_Shift",
                table: "MilkCollections",
                columns: new[] { "TenantId", "CollectionDate", "ShiftType" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_Tenant_Farmer_Date",
                table: "MilkCollections",
                columns: new[] { "TenantId", "FarmerId", "CollectionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_Tenant_Route_Date",
                table: "MilkCollections",
                columns: new[] { "TenantId", "RouteId", "CollectionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_UpdatedBy_TenantId",
                table: "MilkCollections",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkCollections_Tenant_ClientEntryId",
                table: "MilkCollections",
                columns: new[] { "TenantId", "ClientEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantMilkCollectionSettings_UpdatedBy_TenantId",
                table: "TenantMilkCollectionSettings",
                columns: new[] { "UpdatedBy", "TenantId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MilkCollections");

            migrationBuilder.DropTable(
                name: "TenantMilkCollectionSettings");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Farmers_Id_TenantId",
                table: "Farmers");
        }
    }
}
