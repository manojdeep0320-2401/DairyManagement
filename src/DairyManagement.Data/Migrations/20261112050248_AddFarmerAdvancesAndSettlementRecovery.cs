using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFarmerAdvancesAndSettlementRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_FarmerSettlements_Tenant_Farmer_Cycle",
                table: "FarmerSettlements");

            migrationBuilder.DropIndex(
                name: "UX_FarmerSettlementLines_Tenant_Collection",
                table: "FarmerSettlementLines");

            migrationBuilder.DropIndex(
                name: "UX_FarmerSettlementLines_Tenant_LedgerEntry",
                table: "FarmerSettlementLines");

            migrationBuilder.AddColumn<decimal>(
                name: "AdvanceRecoveryAmount",
                table: "FarmerSettlements",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "AdvanceRecoveryPreviewFingerprint",
                table: "FarmerSettlements",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCurrent",
                table: "FarmerSettlements",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Preserve every existing settlement as the active cycle before enabling replacements.
            migrationBuilder.Sql("UPDATE [FarmerSettlements] SET [IsCurrent] = 1;");

            migrationBuilder.AddColumn<string>(
                name: "OriginalCollectionStatus",
                table: "FarmerSettlementLines",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Recorded");

            // Old finalized collections are currently Settled. They were Recorded before finalization;
            // drafts keep the source collection's current status as their restore state.
            migrationBuilder.Sql("UPDATE line SET [OriginalCollectionStatus] = CASE WHEN settlement.[Status] = 'Finalized' THEN 'Recorded' ELSE collection.[CollectionStatus] END FROM [FarmerSettlementLines] AS line INNER JOIN [FarmerSettlements] AS settlement ON settlement.[Id] = line.[SettlementId] AND settlement.[TenantId] = line.[TenantId] INNER JOIN [MilkCollections] AS collection ON collection.[Id] = line.[MilkCollectionId] AND collection.[TenantId] = line.[TenantId];");

            migrationBuilder.CreateTable(
                name: "FarmerAdvances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdvanceNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AdvanceTypeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AdvanceTypeName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    RequestedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Purpose = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ApprovalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RejectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedBy = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancelledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelledBy = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerAdvances", x => x.Id);
                    table.UniqueConstraint("AK_FarmerAdvances_Id_TenantId_FarmerId", x => new { x.Id, x.TenantId, x.FarmerId });
                    table.CheckConstraint("CK_FarmerAdvances_Amounts", "[RequestedAmount] > 0 AND ([ApprovedAmount] IS NULL OR ([ApprovedAmount] > 0 AND [ApprovedAmount] <= [RequestedAmount]))");
                    table.CheckConstraint("CK_FarmerAdvances_InterestFree", "1 = 1");
                    table.ForeignKey(
                        name: "FK_FarmerAdvances_AspNetUsers_ApprovedBy_TenantId",
                        columns: x => new { x.ApprovedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvances_AspNetUsers_CancelledBy_TenantId",
                        columns: x => new { x.CancelledBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvances_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvances_AspNetUsers_RejectedBy_TenantId",
                        columns: x => new { x.RejectedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvances_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvances_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerSettlementReversals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_FarmerSettlementReversals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementReversals_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementReversals_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementReversals_FarmerSettlements_SettlementId_TenantId_FarmerId",
                        columns: x => new { x.SettlementId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerSettlements",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerSettlementReversals_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerAdvanceDisbursements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerAdvanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TransactionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    DisbursementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerLedgerEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerAdvanceDisbursements", x => x.Id);
                    table.UniqueConstraint("AK_FarmerAdvanceDisbursements_Id_TenantId_FarmerAdvanceId_FarmerId", x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId });
                    table.CheckConstraint("CK_FarmerAdvanceDisbursements_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceDisbursements_AspNetUsers_ConfirmedBy_TenantId",
                        columns: x => new { x.ConfirmedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceDisbursements_FarmerAdvances_FarmerAdvanceId_TenantId_FarmerId",
                        columns: x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerAdvances",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceDisbursements_FarmerLedgerEntries_FarmerLedgerEntryId_TenantId_FarmerId",
                        columns: x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceDisbursements_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerAdvanceRecoveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerAdvanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerSettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecoveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReversalOfRecoveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    TransactionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    FarmerLedgerEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerAdvanceRecoveries", x => x.Id);
                    table.UniqueConstraint("AK_FarmerAdvanceRecoveries_Id_TenantId_FarmerAdvanceId_FarmerId", x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId });
                    table.CheckConstraint("CK_FarmerAdvanceRecoveries_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_FarmerAdvanceRecoveries_Source", "([Source] = 'SettlementDeduction' AND [FarmerSettlementId] IS NOT NULL AND [ReversalOfRecoveryId] IS NULL) OR ([Source] = 'ManualRepayment' AND [FarmerSettlementId] IS NULL AND [ReversalOfRecoveryId] IS NULL) OR ([Source] = 'Reversal' AND [ReversalOfRecoveryId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveries_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveries_FarmerAdvanceRecoveries_ReversalOfRecoveryId_TenantId_FarmerAdvanceId_FarmerId",
                        columns: x => new { x.ReversalOfRecoveryId, x.TenantId, x.FarmerAdvanceId, x.FarmerId },
                        principalTable: "FarmerAdvanceRecoveries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerAdvanceId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveries_FarmerAdvances_FarmerAdvanceId_TenantId_FarmerId",
                        columns: x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerAdvances",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveries_FarmerLedgerEntries_FarmerLedgerEntryId_TenantId_FarmerId",
                        columns: x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerLedgerEntries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveries_FarmerSettlements_FarmerSettlementId_TenantId_FarmerId",
                        columns: x => new { x.FarmerSettlementId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerSettlements",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerAdvanceRecoveryPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerAdvanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FixedRecoveryAmountPerCycle = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveCycleStart = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerAdvanceRecoveryPlans", x => x.Id);
                    table.UniqueConstraint("AK_FarmerAdvanceRecoveryPlans_Id_TenantId_FarmerAdvanceId_FarmerId", x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId });
                    table.CheckConstraint("CK_AdvanceRecoveryPlans_Amount", "[FixedRecoveryAmountPerCycle] > 0");
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveryPlans_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveryPlans_FarmerAdvances_FarmerAdvanceId_TenantId_FarmerId",
                        columns: x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerAdvances",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceRecoveryPlans_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerAdvanceReversalRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerAdvanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalRecoveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReversalRecoveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerAdvanceReversalRequests", x => x.Id);
                    table.CheckConstraint("CK_AdvanceReversalRequests_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceReversalRequests_FarmerAdvanceRecoveries_OriginalRecoveryId_TenantId_FarmerAdvanceId_FarmerId",
                        columns: x => new { x.OriginalRecoveryId, x.TenantId, x.FarmerAdvanceId, x.FarmerId },
                        principalTable: "FarmerAdvanceRecoveries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerAdvanceId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceReversalRequests_FarmerAdvanceRecoveries_ReversalRecoveryId_TenantId_FarmerAdvanceId_FarmerId",
                        columns: x => new { x.ReversalRecoveryId, x.TenantId, x.FarmerAdvanceId, x.FarmerId },
                        principalTable: "FarmerAdvanceRecoveries",
                        principalColumns: new[] { "Id", "TenantId", "FarmerAdvanceId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceReversalRequests_FarmerAdvances_FarmerAdvanceId_TenantId_FarmerId",
                        columns: x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerAdvances",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerAdvanceReversalRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlements_Tenant_Farmer_Cycle_Current",
                table: "FarmerSettlements",
                columns: new[] { "TenantId", "FarmerId", "CycleStartDate", "CycleEndDate" },
                unique: true,
                filter: "[IsCurrent] = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FarmerSettlements_AdvanceRecovery",
                table: "FarmerSettlements",
                sql: "[AdvanceRecoveryAmount] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementLines_Tenant_LedgerEntry",
                table: "FarmerSettlementLines",
                columns: new[] { "TenantId", "FarmerLedgerEntryId" },
                filter: "[FarmerLedgerEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementLines_Tenant_Settlement_Collection",
                table: "FarmerSettlementLines",
                columns: new[] { "TenantId", "SettlementId", "MilkCollectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceDisbursements_Tenant_Advance_Confirmed",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "TenantId", "FarmerAdvanceId", "ConfirmedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceDisbursements_ConfirmedBy_TenantId",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "ConfirmedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceDisbursements_FarmerAdvanceId_TenantId_FarmerId",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "FarmerAdvanceId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceDisbursements_FarmerLedgerEntryId_TenantId_FarmerId",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "FarmerLedgerEntryId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceDisbursements_Tenant_Idempotency",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceDisbursements_Tenant_LedgerEntry",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "TenantId", "FarmerLedgerEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceRecoveries_Tenant_Advance_Date",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "TenantId", "FarmerAdvanceId", "RecoveryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceRecoveries_Tenant_ReversalOf",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "TenantId", "ReversalOfRecoveryId" },
                filter: "[ReversalOfRecoveryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveries_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveries_FarmerAdvanceId_TenantId_FarmerId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "FarmerAdvanceId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveries_FarmerLedgerEntryId_TenantId_FarmerId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "FarmerLedgerEntryId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveries_FarmerSettlementId_TenantId_FarmerId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "FarmerSettlementId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveries_ReversalOfRecoveryId_TenantId_FarmerAdvanceId_FarmerId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "ReversalOfRecoveryId", "TenantId", "FarmerAdvanceId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceRecoveries_Tenant_Idempotency",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceRecoveries_Tenant_LedgerEntry",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "TenantId", "FarmerLedgerEntryId" },
                unique: true,
                filter: "[FarmerLedgerEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceRecoveries_Tenant_Settlement_Advance",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "TenantId", "FarmerSettlementId", "FarmerAdvanceId" },
                unique: true,
                filter: "[Source] = 'SettlementDeduction'");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceRecoveryPlans_Tenant_EffectiveCycle",
                table: "FarmerAdvanceRecoveryPlans",
                columns: new[] { "TenantId", "EffectiveCycleStart" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveryPlans_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveryPlans",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceRecoveryPlans_FarmerAdvanceId_TenantId_FarmerId",
                table: "FarmerAdvanceRecoveryPlans",
                columns: new[] { "FarmerAdvanceId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceRecoveryPlans_Tenant_Advance_EffectiveCycle",
                table: "FarmerAdvanceRecoveryPlans",
                columns: new[] { "TenantId", "FarmerAdvanceId", "EffectiveCycleStart" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceReversals_Tenant_Recovery_Status",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "TenantId", "FarmerAdvanceId", "OriginalRecoveryId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceReversalRequests_FarmerAdvanceId_TenantId_FarmerId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "FarmerAdvanceId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceReversalRequests_OriginalRecoveryId_TenantId_FarmerAdvanceId_FarmerId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "OriginalRecoveryId", "TenantId", "FarmerAdvanceId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceReversalRequests_RequestedBy_TenantId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceReversalRequests_ReversalRecoveryId_TenantId_FarmerAdvanceId_FarmerId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "ReversalRecoveryId", "TenantId", "FarmerAdvanceId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvanceReversalRequests_ReviewedBy_TenantId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_AdvanceReversals_Tenant_Idempotency",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvances_ApprovedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "ApprovedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvances_CancelledBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "CancelledBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvances_CreatedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvances_FarmerId_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvances_RejectedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "RejectedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerAdvances_Tenant_Farmer_Status_Date",
                table: "FarmerAdvances",
                columns: new[] { "TenantId", "FarmerId", "Status", "RequestDate" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerAdvances_Tenant_Number",
                table: "FarmerAdvances",
                columns: new[] { "TenantId", "AdvanceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementReversals_RequestedBy_TenantId",
                table: "FarmerSettlementReversals",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementReversals_ReviewedBy_TenantId",
                table: "FarmerSettlementReversals",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementReversals_SettlementId_TenantId_FarmerId",
                table: "FarmerSettlementReversals",
                columns: new[] { "SettlementId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementReversals_Tenant_Settlement_Status",
                table: "FarmerSettlementReversals",
                columns: new[] { "TenantId", "SettlementId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlementReversals_Tenant_Idempotency",
                table: "FarmerSettlementReversals",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FarmerAdvanceDisbursements");

            migrationBuilder.DropTable(
                name: "FarmerAdvanceRecoveryPlans");

            migrationBuilder.DropTable(
                name: "FarmerAdvanceReversalRequests");

            migrationBuilder.DropTable(
                name: "FarmerSettlementReversals");

            migrationBuilder.DropTable(
                name: "FarmerAdvanceRecoveries");

            migrationBuilder.DropTable(
                name: "FarmerAdvances");

            migrationBuilder.DropIndex(
                name: "UX_FarmerSettlements_Tenant_Farmer_Cycle_Current",
                table: "FarmerSettlements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FarmerSettlements_AdvanceRecovery",
                table: "FarmerSettlements");

            migrationBuilder.DropIndex(
                name: "IX_FarmerSettlementLines_Tenant_LedgerEntry",
                table: "FarmerSettlementLines");

            migrationBuilder.DropIndex(
                name: "UX_FarmerSettlementLines_Tenant_Settlement_Collection",
                table: "FarmerSettlementLines");

            migrationBuilder.DropColumn(
                name: "AdvanceRecoveryAmount",
                table: "FarmerSettlements");

            migrationBuilder.DropColumn(
                name: "AdvanceRecoveryPreviewFingerprint",
                table: "FarmerSettlements");

            migrationBuilder.DropColumn(
                name: "IsCurrent",
                table: "FarmerSettlements");

            migrationBuilder.DropColumn(
                name: "OriginalCollectionStatus",
                table: "FarmerSettlementLines");

            migrationBuilder.CreateIndex(
                name: "UX_FarmerSettlements_Tenant_Farmer_Cycle",
                table: "FarmerSettlements",
                columns: new[] { "TenantId", "FarmerId", "CycleStartDate", "CycleEndDate" },
                unique: true);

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
        }
    }
}
