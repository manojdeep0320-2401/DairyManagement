using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class HardenMilkCollectionGpsPermissionsAndAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GpsPolicy",
                table: "TenantMilkCollectionSettings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Optional");

            migrationBuilder.AddColumn<int>(
                name: "GpsPolicyRevision",
                table: "TenantMilkCollectionSettings",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "GpsRetentionDays",
                table: "TenantMilkCollectionSettings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaximumGpsAccuracyMeters",
                table: "TenantMilkCollectionSettings",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GpsPolicyRevision",
                table: "MilkCollections",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "LocationCaptureStatus",
                table: "MilkCollections",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "NotProvided");

            migrationBuilder.AddColumn<int>(
                name: "LocationRetentionDays",
                table: "MilkCollections",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LocationScrubbedAtUtc",
                table: "MilkCollections",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.Sql("UPDATE [MilkCollections] SET [LocationCaptureStatus] = N'Captured' WHERE [Latitude] IS NOT NULL AND [Longitude] IS NOT NULL;");

            migrationBuilder.CreateTable(
                name: "MilkCollectionAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    OriginalValuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: false),
                    ProposedValuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: false),
                    ExpectedCollectionRowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkCollectionAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MilkCollectionAdjustments_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionAdjustments_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionAdjustments_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionAdjustments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkCollectionLocationScrubAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScrubbedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RetentionDays = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkCollectionLocationScrubAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MilkCollectionLocationScrubAudits_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionLocationScrubAudits_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantUserPermissionGrants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    GrantedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GrantedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantUserPermissionGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantUserPermissionGrants_AspNetUsers_GrantedBy_TenantId",
                        columns: x => new { x.GrantedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantUserPermissionGrants_AspNetUsers_RevokedBy_TenantId",
                        columns: x => new { x.RevokedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantUserPermissionGrants_AspNetUsers_UserId_TenantId",
                        columns: x => new { x.UserId, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantUserPermissionGrants_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionAdjustments_MilkCollectionId_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionAdjustments_RequestedBy_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionAdjustments_ReviewedBy_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionAdjustments_TenantId_MilkCollectionId_RequestedAtUtc",
                table: "MilkCollectionAdjustments",
                columns: new[] { "TenantId", "MilkCollectionId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionAdjustments_TenantId_Status_RequestedAtUtc",
                table: "MilkCollectionAdjustments",
                columns: new[] { "TenantId", "Status", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionLocationScrubAudits_MilkCollectionId_TenantId",
                table: "MilkCollectionLocationScrubAudits",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionLocationScrubAudits_TenantId_MilkCollectionId_ScrubbedAtUtc",
                table: "MilkCollectionLocationScrubAudits",
                columns: new[] { "TenantId", "MilkCollectionId", "ScrubbedAtUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantUserPermissionGrants_GrantedBy_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "GrantedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantUserPermissionGrants_RevokedBy_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "RevokedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantUserPermissionGrants_UserId_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "UserId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_TenantPermissionGrant_Active",
                table: "TenantUserPermissionGrants",
                columns: new[] { "TenantId", "UserId", "Permission" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MilkCollectionAdjustments");

            migrationBuilder.DropTable(
                name: "MilkCollectionLocationScrubAudits");

            migrationBuilder.DropTable(
                name: "TenantUserPermissionGrants");

            migrationBuilder.DropColumn(
                name: "GpsPolicy",
                table: "TenantMilkCollectionSettings");

            migrationBuilder.DropColumn(
                name: "GpsPolicyRevision",
                table: "TenantMilkCollectionSettings");

            migrationBuilder.DropColumn(
                name: "GpsRetentionDays",
                table: "TenantMilkCollectionSettings");

            migrationBuilder.DropColumn(
                name: "MaximumGpsAccuracyMeters",
                table: "TenantMilkCollectionSettings");

            migrationBuilder.DropColumn(
                name: "GpsPolicyRevision",
                table: "MilkCollections");

            migrationBuilder.DropColumn(
                name: "LocationCaptureStatus",
                table: "MilkCollections");

            migrationBuilder.DropColumn(
                name: "LocationRetentionDays",
                table: "MilkCollections");

            migrationBuilder.DropColumn(
                name: "LocationScrubbedAtUtc",
                table: "MilkCollections");
        }
    }
}
