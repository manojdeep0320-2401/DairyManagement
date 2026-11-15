using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSaasUsageMeteringModule18 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReviewReason",
                table: "TenantProvisioningRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAtUtc",
                table: "TenantProvisioningRequests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByUserId",
                table: "TenantProvisioningRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantStorageUsageArtifacts",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    ByteCount = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantStorageUsageArtifacts", x => new { x.TenantId, x.ProviderCode, x.StorageKey });
                    table.ForeignKey(
                        name: "FK_TenantStorageUsageArtifacts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantStorageUsageBaselines",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReconciledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantStorageUsageBaselines", x => new { x.TenantId, x.ProviderCode });
                    table.ForeignKey(
                        name: "FK_TenantStorageUsageBaselines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantStorageUsageArtifacts_TenantId_ProviderCode",
                table: "TenantStorageUsageArtifacts",
                columns: new[] { "TenantId", "ProviderCode" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantStorageUsageArtifacts");

            migrationBuilder.DropTable(
                name: "TenantStorageUsageBaselines");

            migrationBuilder.DropColumn(
                name: "ReviewReason",
                table: "TenantProvisioningRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedAtUtc",
                table: "TenantProvisioningRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "TenantProvisioningRequests");
        }
    }
}
