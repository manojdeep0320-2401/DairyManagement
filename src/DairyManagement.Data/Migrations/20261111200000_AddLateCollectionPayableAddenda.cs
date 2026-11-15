using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLateCollectionPayableAddenda : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FarmerSettlementAddenda",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerLedgerEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MilkType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    FatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ExpectedCollectionRowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerSettlementAddenda", x => x.Id);
                    table.CheckConstraint("CK_FarmerSettlementAddenda_Amounts", "[QuantityLitres] > 0 AND [RatePerLitre] >= 0 AND [Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_FarmerLedgerEntries_FarmerLedgerEntryId_TenantId_FarmerId",
                        columns: x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_FarmerSettlements_SettlementId_TenantId_FarmerId",
                        columns: x => new { x.SettlementId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerSettlements",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_MilkCollections_MilkCollectionId_TenantId_FarmerId",
                        columns: x => new { x.MilkCollectionId, x.TenantId, x.FarmerId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementAddenda_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_FarmerId_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_FarmerLedgerEntryId_TenantId_FarmerId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "FarmerLedgerEntryId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_MilkCollectionId_TenantId_FarmerId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "MilkCollectionId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_RequestedBy_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_ReviewedBy_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_SettlementId_TenantId_FarmerId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "SettlementId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementAddenda_Tenant_Settlement_Status",
                table: "FarmerSettlementAddenda",
                columns: new[] { "TenantId", "SettlementId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementAddenda_Tenant_Collection",
                table: "FarmerSettlementAddenda",
                columns: new[] { "TenantId", "MilkCollectionId" },
                unique: true,
                filter: "[Status] <> 'Rejected'");

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementAddenda_Tenant_IdempotencyKey",
                table: "FarmerSettlementAddenda",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementAddenda_Tenant_LedgerEntry",
                table: "FarmerSettlementAddenda",
                columns: new[] { "TenantId", "FarmerLedgerEntryId" },
                unique: true,
                filter: "[FarmerLedgerEntryId] IS NOT NULL");

            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_FarmerSettlementAddenda_Immutable] ON [dbo].[FarmerSettlementAddenda] AFTER UPDATE, DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id] WHERE i.[Id] IS NULL) BEGIN; THROW 51000, 'Farmer settlement addenda cannot be deleted.', 1; END; IF EXISTS (SELECT 1 FROM deleted WHERE [Status] <> N'PendingApproval') BEGIN; THROW 51000, 'Reviewed farmer settlement addenda cannot be changed.', 1; END; IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.[Id] = d.[Id] WHERE i.[TenantId] <> d.[TenantId] OR i.[FarmerId] <> d.[FarmerId] OR i.[SettlementId] <> d.[SettlementId] OR i.[MilkCollectionId] <> d.[MilkCollectionId] OR i.[IdempotencyKey] <> d.[IdempotencyKey] OR i.[CollectionDate] <> d.[CollectionDate] OR i.[MilkType] <> d.[MilkType] OR i.[QuantityLitres] <> d.[QuantityLitres] OR i.[FatPercentage] <> d.[FatPercentage] OR i.[SNFPercentage] <> d.[SNFPercentage] OR i.[RatePerLitre] <> d.[RatePerLitre] OR i.[Amount] <> d.[Amount] OR i.[Reason] <> d.[Reason] OR i.[ExpectedCollectionRowVersion] <> d.[ExpectedCollectionRowVersion] OR i.[RequestedBy] <> d.[RequestedBy] OR i.[RequestedAtUtc] <> d.[RequestedAtUtc]) BEGIN; THROW 51000, 'Original farmer settlement addendum facts are immutable.', 1; END; END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_FarmerSettlementAddenda_Immutable];");
            migrationBuilder.DropTable(
                name: "FarmerSettlementAddenda");
        }
    }
}
