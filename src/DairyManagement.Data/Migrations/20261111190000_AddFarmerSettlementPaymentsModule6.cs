using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFarmerSettlementPaymentsModule6 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_FarmerLedgerEntries_Reversal",
                table: "FarmerLedgerEntries");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_MilkCollections_Id_TenantId_FarmerId",
                table: "MilkCollections",
                columns: new[] { "Id", "TenantId", "FarmerId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_FarmerLedgerEntries_Id_TenantId_FarmerId",
                table: "FarmerLedgerEntries",
                columns: new[] { "Id", "TenantId", "FarmerId" });

            migrationBuilder.CreateTable(
                name: "FarmerSettlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CycleStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CycleEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TotalMilkAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    FinalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerSettlements", x => x.Id);
                    table.UniqueConstraint("AK_FarmerSettlements_Id_TenantId_FarmerId", x => new { x.Id, x.TenantId, x.FarmerId });
                    table.CheckConstraint("CK_FarmerSettlements_Cycle", "[CycleStartDate] <= [CycleEndDate]");
                    table.CheckConstraint("CK_FarmerSettlements_Total", "[TotalMilkAmount] >= 0");
                    table.ForeignKey(
                        name: "FK_FarmerSettlements_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlements_AspNetUsers_FinalizedBy_TenantId",
                        columns: x => new { x.FinalizedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlements_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlements_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlements_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerLedgerEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReversedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerPayments", x => x.Id);
                    table.UniqueConstraint("AK_FarmerPayments_Id_TenantId_FarmerId", x => new { x.Id, x.TenantId, x.FarmerId });
                    table.CheckConstraint("CK_FarmerPayments_Amounts", "[Amount] > 0 AND [ReversedAmount] >= 0 AND [ReversedAmount] <= [Amount]");
                    table.ForeignKey(
                        name: "FK_FarmerPayments_AspNetUsers_RecordedBy_TenantId",
                        columns: x => new { x.RecordedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPayments_FarmerLedgerEntries_FarmerLedgerEntryId_TenantId_FarmerId",
                        columns: x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPayments_FarmerSettlements_SettlementId_TenantId_FarmerId",
                        columns: x => new { x.SettlementId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerSettlements",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPayments_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPayments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerSettlementLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerLedgerEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CollectionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MilkType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    FatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerSettlementLines", x => x.Id);
                    table.UniqueConstraint("AK_FarmerSettlementLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_FarmerSettlementLines_Amounts", "[QuantityLitres] > 0 AND [RatePerLitre] >= 0 AND [Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_FarmerSettlementLines_FarmerLedgerEntries_FarmerLedgerEntryId_TenantId_FarmerId",
                        columns: x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementLines_FarmerSettlements_SettlementId_TenantId_FarmerId",
                        columns: x => new { x.SettlementId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerSettlements",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementLines_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementLines_MilkCollections_MilkCollectionId_TenantId_FarmerId",
                        columns: x => new { x.MilkCollectionId, x.TenantId, x.FarmerId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerPaymentAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReversalLedgerEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerPaymentAdjustments", x => x.Id);
                    table.UniqueConstraint("AK_FarmerPaymentAdjustments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_FarmerPaymentAdjustments_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_FarmerPaymentAdjustments_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPaymentAdjustments_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPaymentAdjustments_FarmerLedgerEntries_ReversalLedgerEntryId_TenantId_FarmerId",
                        columns: x => new { x.ReversalLedgerEntryId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPaymentAdjustments_FarmerPayments_FarmerPaymentId_TenantId_FarmerId",
                        columns: x => new { x.FarmerPaymentId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerPayments",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPaymentAdjustments_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerPaymentAdjustments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerLedgerEntries_ReversalOfEntry",
                table: "FarmerLedgerEntries",
                columns: new[] { "TenantId", "ReversalOfEntryId" },
                filter: "[ReversalOfEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPaymentAdjustments_FarmerId_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPaymentAdjustments_FarmerPaymentId_TenantId_FarmerId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "FarmerPaymentId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPaymentAdjustments_RequestedBy_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPaymentAdjustments_ReversalLedgerEntryId_TenantId_FarmerId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "ReversalLedgerEntryId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPaymentAdjustments_ReviewedBy_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPaymentAdjustments_Tenant_Payment_Status",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "TenantId", "FarmerPaymentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerPaymentAdjustments_Tenant_IdempotencyKey",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FarmerPaymentAdjustments_Tenant_ReversalLedgerEntry",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "TenantId", "ReversalLedgerEntryId" },
                unique: true,
                filter: "[ReversalLedgerEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPayments_FarmerId_TenantId",
                table: "FarmerPayments",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPayments_FarmerLedgerEntryId_TenantId_FarmerId",
                table: "FarmerPayments",
                columns: new[] { "FarmerLedgerEntryId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPayments_RecordedBy_TenantId",
                table: "FarmerPayments",
                columns: new[] { "RecordedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPayments_SettlementId_TenantId_FarmerId",
                table: "FarmerPayments",
                columns: new[] { "SettlementId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPayments_Tenant_Farmer_Date",
                table: "FarmerPayments",
                columns: new[] { "TenantId", "FarmerId", "PaymentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerPayments_Tenant_Settlement_Status",
                table: "FarmerPayments",
                columns: new[] { "TenantId", "SettlementId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerPayments_Tenant_IdempotencyKey",
                table: "FarmerPayments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FarmerPayments_Tenant_LedgerEntry",
                table: "FarmerPayments",
                columns: new[] { "TenantId", "FarmerLedgerEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementLines_FarmerId_TenantId",
                table: "FarmerSettlementLines",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementLines_FarmerLedgerEntryId_TenantId_FarmerId",
                table: "FarmerSettlementLines",
                columns: new[] { "FarmerLedgerEntryId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementLines_MilkCollectionId_TenantId_FarmerId",
                table: "FarmerSettlementLines",
                columns: new[] { "MilkCollectionId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementLines_SettlementId_TenantId_FarmerId",
                table: "FarmerSettlementLines",
                columns: new[] { "SettlementId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementLines_Tenant_Collection",
                table: "FarmerSettlementLines",
                columns: new[] { "TenantId", "MilkCollectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementLines_Tenant_LedgerEntry",
                table: "FarmerSettlementLines",
                columns: new[] { "TenantId", "FarmerLedgerEntryId" },
                unique: true,
                filter: "[FarmerLedgerEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlements_CreatedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlements_FarmerId_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlements_FinalizedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "FinalizedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlements_UpdatedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlements_Tenant_Farmer_Cycle",
                table: "FarmerSettlements",
                columns: new[] { "TenantId", "FarmerId", "CycleStartDate", "CycleEndDate" },
                unique: true);

            migrationBuilder.Sql("ALTER TABLE [dbo].[FarmerSettlements] ADD CONSTRAINT [CK_FarmerSettlements_Fixed10DayCycle] CHECK ((DATEPART(day, [CycleStartDate]) = 1 AND [CycleEndDate] = DATEADD(day, 9, [CycleStartDate])) OR (DATEPART(day, [CycleStartDate]) = 11 AND [CycleEndDate] = DATEADD(day, 9, [CycleStartDate])) OR (DATEPART(day, [CycleStartDate]) = 21 AND [CycleEndDate] = EOMONTH([CycleStartDate])));");

            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_FarmerSettlements_Immutable] ON [dbo].[FarmerSettlements] AFTER UPDATE, DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM deleted WHERE [Status] = N'Finalized') BEGIN; THROW 51000, 'Finalized farmer settlements cannot be changed or deleted.', 1; END; END;");
            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_FarmerSettlementLines_Immutable] ON [dbo].[FarmerSettlementLines] AFTER INSERT, UPDATE, DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM inserted i INNER JOIN [dbo].[FarmerSettlements] s ON s.[Id] = i.[SettlementId] AND s.[TenantId] = i.[TenantId] WHERE s.[Status] = N'Finalized') OR EXISTS (SELECT 1 FROM deleted d INNER JOIN [dbo].[FarmerSettlements] s ON s.[Id] = d.[SettlementId] AND s.[TenantId] = d.[TenantId] WHERE s.[Status] = N'Finalized') BEGIN; THROW 51000, 'Lines of a finalized farmer settlement cannot be inserted, changed or deleted.', 1; END; END;");
            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_MilkCollections_SettledImmutable] ON [dbo].[MilkCollections] AFTER UPDATE, DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id] WHERE d.[CollectionStatus] = N'Settled' AND i.[Id] IS NULL) BEGIN; THROW 51000, 'Settled milk collections cannot be deleted.', 1; END; IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.[Id] = d.[Id] WHERE d.[CollectionStatus] = N'Settled' AND (i.[TenantId] <> d.[TenantId] OR i.[FarmerId] <> d.[FarmerId] OR ISNULL(i.[CollectorId], '00000000-0000-0000-0000-000000000000') <> ISNULL(d.[CollectorId], '00000000-0000-0000-0000-000000000000') OR ISNULL(i.[RouteId], '00000000-0000-0000-0000-000000000000') <> ISNULL(d.[RouteId], '00000000-0000-0000-0000-000000000000') OR i.[CollectionDate] <> d.[CollectionDate] OR i.[CollectionTimeUtc] <> d.[CollectionTimeUtc] OR i.[ShiftType] <> d.[ShiftType] OR i.[MilkType] <> d.[MilkType] OR i.[QuantityLitres] <> d.[QuantityLitres] OR i.[FatPercentage] <> d.[FatPercentage] OR i.[SNFPercentage] <> d.[SNFPercentage] OR ISNULL(i.[RatePerLitre], -1) <> ISNULL(d.[RatePerLitre], -1) OR ISNULL(i.[TotalAmount], -1) <> ISNULL(d.[TotalAmount], -1) OR ISNULL(i.[MilkRateChartId], '00000000-0000-0000-0000-000000000000') <> ISNULL(d.[MilkRateChartId], '00000000-0000-0000-0000-000000000000') OR ISNULL(i.[MilkRateChartDetailId], '00000000-0000-0000-0000-000000000000') <> ISNULL(d.[MilkRateChartDetailId], '00000000-0000-0000-0000-000000000000') OR i.[PricingStatus] <> d.[PricingStatus] OR i.[CollectionStatus] <> d.[CollectionStatus] OR i.[SyncStatus] <> d.[SyncStatus] OR i.[GpsPolicyRevision] <> d.[GpsPolicyRevision] OR i.[ClientEntryId] <> d.[ClientEntryId] OR ISNULL(i.[DeviceId], N'') <> ISNULL(d.[DeviceId], N'') OR ISNULL(i.[ClientCreatedAtUtc], '0001-01-01T00:00:00+00:00') <> ISNULL(d.[ClientCreatedAtUtc], '0001-01-01T00:00:00+00:00') OR i.[ServerReceivedAtUtc] <> d.[ServerReceivedAtUtc] OR i.[CreatedAtUtc] <> d.[CreatedAtUtc] OR i.[CreatedBy] <> d.[CreatedBy] OR ISNULL(i.[ReviewReasons], N'') <> ISNULL(d.[ReviewReasons], N''))) BEGIN; THROW 51000, 'Financial and collection details of a settled milk collection are immutable.', 1; END; END;");
            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_FarmerPayments_ImmutableHistory] ON [dbo].[FarmerPayments] AFTER UPDATE, DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id] WHERE i.[Id] IS NULL) BEGIN; THROW 51000, 'Farmer payment records cannot be deleted.', 1; END; IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.[Id] = d.[Id] WHERE i.[TenantId] <> d.[TenantId] OR i.[FarmerId] <> d.[FarmerId] OR i.[SettlementId] <> d.[SettlementId] OR i.[FarmerLedgerEntryId] <> d.[FarmerLedgerEntryId] OR i.[IdempotencyKey] <> d.[IdempotencyKey] OR i.[PaymentDate] <> d.[PaymentDate] OR i.[Amount] <> d.[Amount] OR i.[PaymentMethod] <> d.[PaymentMethod] OR ISNULL(i.[ReferenceNumber], N'') <> ISNULL(d.[ReferenceNumber], N'') OR ISNULL(i.[Remarks], N'') <> ISNULL(d.[Remarks], N'') OR i.[RecordedBy] <> d.[RecordedBy] OR i.[CreatedAtUtc] <> d.[CreatedAtUtc]) BEGIN; THROW 51000, 'Original farmer payment details are immutable.', 1; END; END;");
            migrationBuilder.Sql("CREATE TRIGGER [dbo].[TR_FarmerPaymentAdjustments_ImmutableHistory] ON [dbo].[FarmerPaymentAdjustments] AFTER UPDATE, DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id] WHERE i.[Id] IS NULL) BEGIN; THROW 51000, 'Farmer payment reversal requests cannot be deleted.', 1; END; IF EXISTS (SELECT 1 FROM deleted WHERE [Status] <> N'PendingApproval') BEGIN; THROW 51000, 'Reviewed farmer payment reversal requests cannot be changed.', 1; END; IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.[Id] = d.[Id] WHERE i.[TenantId] <> d.[TenantId] OR i.[FarmerId] <> d.[FarmerId] OR i.[FarmerPaymentId] <> d.[FarmerPaymentId] OR i.[IdempotencyKey] <> d.[IdempotencyKey] OR i.[Amount] <> d.[Amount] OR i.[Reason] <> d.[Reason] OR i.[RequestedBy] <> d.[RequestedBy] OR i.[RequestedAtUtc] <> d.[RequestedAtUtc]) BEGIN; THROW 51000, 'Original farmer payment reversal request details are immutable.', 1; END; END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_FarmerPaymentAdjustments_ImmutableHistory];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_FarmerPayments_ImmutableHistory];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_FarmerSettlementLines_Immutable];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_MilkCollections_SettledImmutable];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_FarmerSettlements_Immutable];");
            migrationBuilder.DropTable(
                name: "FarmerPaymentAdjustments");

            migrationBuilder.DropTable(
                name: "FarmerSettlementLines");

            migrationBuilder.DropTable(
                name: "FarmerPayments");

            migrationBuilder.DropTable(
                name: "FarmerSettlements");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_MilkCollections_Id_TenantId_FarmerId",
                table: "MilkCollections");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_FarmerLedgerEntries_Id_TenantId_FarmerId",
                table: "FarmerLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_FarmerLedgerEntries_ReversalOfEntry",
                table: "FarmerLedgerEntries");

            migrationBuilder.CreateIndex(
                name: "UX_FarmerLedgerEntries_Reversal",
                table: "FarmerLedgerEntries",
                columns: new[] { "TenantId", "ReversalOfEntryId" },
                unique: true,
                filter: "[ReversalOfEntryId] IS NOT NULL");
        }
    }
}
