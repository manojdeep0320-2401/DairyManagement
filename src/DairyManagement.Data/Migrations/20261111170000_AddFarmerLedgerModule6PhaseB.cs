using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFarmerLedgerModule6PhaseB : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LedgerGoLiveAtUtc",
                table: "Tenants",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.Sql("UPDATE [Tenants] SET [LedgerGoLiveAtUtc] = SYSUTCDATETIME() WHERE [LedgerGoLiveAtUtc] IS NULL;");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "LedgerGoLiveAtUtc",
                table: "Tenants",
                type: "datetimeoffset",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "datetimeoffset",
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "FarmerLedgerEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EntryType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DebitAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReversalOfEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerLedgerEntries", x => x.Id);
                    table.UniqueConstraint("AK_FarmerLedgerEntries_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_FarmerLedgerEntries_Amounts", "[DebitAmount] >= 0 AND [CreditAmount] >= 0 AND (([DebitAmount] = 0 AND [CreditAmount] > 0) OR ([DebitAmount] > 0 AND [CreditAmount] = 0) OR ([EntryType] = 'OpeningBalance' AND [DebitAmount] = 0 AND [CreditAmount] = 0))");
                    table.ForeignKey(
                        name: "FK_FarmerLedgerEntries_AspNetUsers_PostedBy_TenantId",
                        columns: x => new { x.PostedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerLedgerEntries_FarmerLedgerEntries_ReversalOfEntryId_TenantId",
                        columns: x => new { x.ReversalOfEntryId, x.TenantId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerLedgerEntries_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerLedgerEntries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerLedgerEntries_FarmerId_TenantId",
                table: "FarmerLedgerEntries",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerLedgerEntries_PostedBy_TenantId",
                table: "FarmerLedgerEntries",
                columns: new[] { "PostedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerLedgerEntries_ReversalOfEntryId_TenantId",
                table: "FarmerLedgerEntries",
                columns: new[] { "ReversalOfEntryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerLedgerEntries_Tenant_Farmer_Date",
                table: "FarmerLedgerEntries",
                columns: new[] { "TenantId", "FarmerId", "EntryDate", "PostedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerLedgerEntries_OpeningBalance",
                table: "FarmerLedgerEntries",
                columns: new[] { "TenantId", "FarmerId" },
                unique: true,
                filter: "[EntryType] = 'OpeningBalance'");

            migrationBuilder.CreateIndex(
                name: "UX_FarmerLedgerEntries_Reversal",
                table: "FarmerLedgerEntries",
                columns: new[] { "TenantId", "ReversalOfEntryId" },
                unique: true,
                filter: "[ReversalOfEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_FarmerLedgerEntries_Tenant_Source",
                table: "FarmerLedgerEntries",
                columns: new[] { "TenantId", "SourceType", "SourceId" },
                unique: true,
                filter: "[SourceId] IS NOT NULL");

            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_FarmerLedgerEntries_AppendOnly] ON [dbo].[FarmerLedgerEntries] AFTER UPDATE, DELETE AS BEGIN SET NOCOUNT ON; THROW 51000, 'Farmer ledger entries are append-only.', 1; END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_FarmerLedgerEntries_AppendOnly];");
            migrationBuilder.DropTable(
                name: "FarmerLedgerEntries");

            migrationBuilder.DropColumn(
                name: "LedgerGoLiveAtUtc",
                table: "Tenants");
        }
    }
}
