using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMilkCollectionCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MilkCollectionCorrections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    BeforeValuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: false),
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
                    table.PrimaryKey("PK_MilkCollectionCorrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MilkCollectionCorrections_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionCorrections_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionCorrections_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkCollectionCorrections_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionCorrections_MilkCollectionId_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionCorrections_RequestedBy_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionCorrections_ReviewedBy_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionCorrections_Tenant_Collection_Date",
                table: "MilkCollectionCorrections",
                columns: new[] { "TenantId", "MilkCollectionId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionCorrections_Tenant_Status_Date",
                table: "MilkCollectionCorrections",
                columns: new[] { "TenantId", "Status", "RequestedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MilkCollectionCorrections");
        }
    }
}
