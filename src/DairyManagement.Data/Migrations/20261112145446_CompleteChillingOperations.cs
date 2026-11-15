using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class CompleteChillingOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "StockRevision",
                table: "MilkStorageTanks",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "MilkBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkType = table.Column<int>(type: "int", nullable: false),
                    IsMixed = table.Column<bool>(type: "bit", nullable: false),
                    QualityStatus = table.Column<int>(type: "int", nullable: false),
                    OriginalQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkBatches", x => x.Id);
                    table.UniqueConstraint("AK_MilkBatches_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkBatches_Quantity", "[OriginalQuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkBatches_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatches_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkDispatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationType = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    DestinationReference = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    VehicleNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    DriverName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DispatchedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DispatchedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkDispatches", x => x.Id);
                    table.UniqueConstraint("AK_MilkDispatches_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkDispatches_Quantity", "[QuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkDispatches_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkDispatches_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkDispatches_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    QualityStatus = table.Column<int>(type: "int", nullable: false),
                    ReceivedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkReceipts", x => x.Id);
                    table.UniqueConstraint("AK_MilkReceipts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkReceipts_Quantity", "[ReceivedQuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkReceipts_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReceipts_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReceipts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkTransfers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransferNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SourceCentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceTankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationCentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationTankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DispatchedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ReceivedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DiscrepancyQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DiscrepancyReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovalReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DispatchedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DispatchedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReceivedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DiscrepancyResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DiscrepancyResolvedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkTransfers", x => x.Id);
                    table.UniqueConstraint("AK_MilkTransfers_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkTransfers_Quantity", "[RequestedQuantityLitres] > 0 AND [DispatchedQuantityLitres] >= 0 AND [ReceivedQuantityLitres] >= 0 AND [DiscrepancyQuantityLitres] >= 0");
                    table.ForeignKey(
                        name: "FK_MilkTransfers_ChillingCentres_DestinationCentreId_TenantId",
                        columns: x => new { x.DestinationCentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkTransfers_ChillingCentres_SourceCentreId_TenantId",
                        columns: x => new { x.SourceCentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkTransfers_MilkStorageTanks_DestinationTankId_TenantId",
                        columns: x => new { x.DestinationTankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkTransfers_MilkStorageTanks_SourceTankId_TenantId",
                        columns: x => new { x.SourceTankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkTransfers_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TankMaintenanceRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RequiredReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    NextScheduledCleaningDate = table.Column<DateOnly>(type: "date", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TankMaintenanceRecords", x => x.Id);
                    table.UniqueConstraint("AK_TankMaintenanceRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_TankMaintenanceRecords_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TankMaintenanceRecords_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TankTemperatureReadings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: false),
                    MeasuredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EnteredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EnteredBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrectsReadingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TankTemperatureReadings", x => x.Id);
                    table.UniqueConstraint("AK_TankTemperatureReadings_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_TankTemperatureReadings_Range", "[TemperatureCelsius] BETWEEN -100 AND 100");
                    table.ForeignKey(
                        name: "FK_TankTemperatureReadings_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TankTemperatureReadings_TankTemperatureReadings_CorrectsReadingId_TenantId",
                        columns: x => new { x.CorrectsReadingId, x.TenantId },
                        principalTable: "TankTemperatureReadings",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TankTemperatureReadings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantChillingSettings",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarningMinimumCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: true),
                    WarningMaximumCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: true),
                    CriticalMinimumCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: true),
                    CriticalMaximumCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: true),
                    StaleReadingAfterMinutes = table.Column<int>(type: "int", nullable: true),
                    MissingReadingAfterMinutes = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantChillingSettings", x => x.TenantId);
                    table.CheckConstraint("CK_TenantChillingSettings_TemperatureLimits", "([WarningMinimumCelsius] IS NULL OR [WarningMaximumCelsius] IS NULL OR [WarningMinimumCelsius] <= [WarningMaximumCelsius]) AND ([CriticalMinimumCelsius] IS NULL OR [CriticalMaximumCelsius] IS NULL OR [CriticalMinimumCelsius] <= [CriticalMaximumCelsius])");
                    table.ForeignKey(
                        name: "FK_TenantChillingSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkBatchMixingEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutputBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QualityStatus = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MixedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    MixedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkBatchMixingEvents", x => x.Id);
                    table.UniqueConstraint("AK_MilkBatchMixingEvents_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkBatchMixingEvents_Quantity", "[QuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingEvents_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingEvents_MilkBatches_OutputBatchId_TenantId",
                        columns: x => new { x.OutputBatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingEvents_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingEvents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkBatchSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkBatchSources", x => x.Id);
                    table.CheckConstraint("CK_MilkBatchSources_Quantity", "[OriginalQuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkBatchSources_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchSources_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchSources_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkStockAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    LossType = table.Column<int>(type: "int", nullable: true),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MilkType = table.Column<int>(type: "int", nullable: false),
                    ExpectedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    CountedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkStockAdjustments", x => x.Id);
                    table.CheckConstraint("CK_MilkStockAdjustments_Quantity", "[QuantityLitres] > 0 AND [ExpectedQuantityLitres] >= 0 AND ([CountedQuantityLitres] IS NULL OR [CountedQuantityLitres] >= 0)");
                    table.ForeignKey(
                        name: "FK_MilkStockAdjustments_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStockAdjustments_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStockAdjustments_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStockAdjustments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkStockMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MovementType = table.Column<int>(type: "int", nullable: false),
                    LocationType = table.Column<int>(type: "int", nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsQuarantined = table.Column<bool>(type: "bit", nullable: false),
                    QuantityInLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QuantityOutLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AuditReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkStockMovements", x => x.Id);
                    table.CheckConstraint("CK_MilkStockMovements_OneDirection", "(CAST([QuantityInLitres] AS DECIMAL(18,3)) > 0 AND CAST([QuantityOutLitres] AS DECIMAL(18,3)) = 0) OR (CAST([QuantityOutLitres] AS DECIMAL(18,3)) > 0 AND CAST([QuantityInLitres] AS DECIMAL(18,3)) = 0)");
                    table.ForeignKey(
                        name: "FK_MilkStockMovements_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStockMovements_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStockMovements_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStockMovements_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkDispatchLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkDispatchLines", x => x.Id);
                    table.CheckConstraint("CK_MilkDispatchLines_Quantity", "[QuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkDispatchLines_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkDispatchLines_MilkDispatches_DispatchId_TenantId",
                        columns: x => new { x.DispatchId, x.TenantId },
                        principalTable: "MilkDispatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkDispatchLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkReceiptSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkType = table.Column<int>(type: "int", nullable: false),
                    ReceivedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    AcceptedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    HeldQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    RejectedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QualityDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiscrepancyReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkReceiptSources", x => x.Id);
                    table.UniqueConstraint("AK_MilkReceiptSources_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkReceiptSources_Allocation", "[ReceivedQuantityLitres] > 0 AND [AcceptedQuantityLitres] >= 0 AND [HeldQuantityLitres] >= 0 AND [RejectedQuantityLitres] >= 0 AND [ReceivedQuantityLitres] = [AcceptedQuantityLitres] + [HeldQuantityLitres] + [RejectedQuantityLitres]");
                    table.ForeignKey(
                        name: "FK_MilkReceiptSources_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReceiptSources_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReceiptSources_MilkReceipts_ReceiptId_TenantId",
                        columns: x => new { x.ReceiptId, x.TenantId },
                        principalTable: "MilkReceipts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReceiptSources_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkTransferLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ReceivedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ReconciledLossQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkTransferLines", x => x.Id);
                    table.CheckConstraint("CK_MilkTransferLines_Quantity", "[DispatchedQuantityLitres] > 0 AND [ReceivedQuantityLitres] >= 0 AND [ReconciledLossQuantityLitres] >= 0 AND [ReceivedQuantityLitres] + [ReconciledLossQuantityLitres] <= [DispatchedQuantityLitres]");
                    table.ForeignKey(
                        name: "FK_MilkTransferLines_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkTransferLines_MilkTransfers_TransferId_TenantId",
                        columns: x => new { x.TransferId, x.TenantId },
                        principalTable: "MilkTransfers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkTransferLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TankCleaningRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaintenanceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CleaningType = table.Column<int>(type: "int", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    OperatorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    NextScheduledCleaningDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TankCleaningRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TankCleaningRecords_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TankCleaningRecords_TankMaintenanceRecords_MaintenanceRecordId_TenantId",
                        columns: x => new { x.MaintenanceRecordId, x.TenantId },
                        principalTable: "TankMaintenanceRecords",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TankCleaningRecords_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkBatchMixingInputs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MixingEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkBatchMixingInputs", x => x.Id);
                    table.CheckConstraint("CK_MilkBatchMixingInputs_Quantity", "[QuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingInputs_MilkBatchMixingEvents_MixingEventId_TenantId",
                        columns: x => new { x.MixingEventId, x.TenantId },
                        principalTable: "MilkBatchMixingEvents",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingInputs_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkBatchMixingInputs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatches_CentreId_TenantId",
                table: "MilkBatches",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatches_TenantId_CentreId_CreatedAtUtc",
                table: "MilkBatches",
                columns: new[] { "TenantId", "CentreId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkBatches_Tenant_Number",
                table: "MilkBatches",
                columns: new[] { "TenantId", "BatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingEvents_CentreId_TenantId",
                table: "MilkBatchMixingEvents",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingEvents_OutputBatchId_TenantId",
                table: "MilkBatchMixingEvents",
                columns: new[] { "OutputBatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingEvents_TankId_TenantId",
                table: "MilkBatchMixingEvents",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingEvents_TenantId_EventNumber",
                table: "MilkBatchMixingEvents",
                columns: new[] { "TenantId", "EventNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingEvents_TenantId_IdempotencyKey",
                table: "MilkBatchMixingEvents",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingInputs_BatchId_TenantId",
                table: "MilkBatchMixingInputs",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingInputs_MixingEventId_TenantId",
                table: "MilkBatchMixingInputs",
                columns: new[] { "MixingEventId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchMixingInputs_TenantId_MixingEventId_BatchId",
                table: "MilkBatchMixingInputs",
                columns: new[] { "TenantId", "MixingEventId", "BatchId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchSources_BatchId_TenantId",
                table: "MilkBatchSources",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchSources_MilkCollectionId_TenantId",
                table: "MilkBatchSources",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkBatchSources_TenantId_MilkCollectionId",
                table: "MilkBatchSources",
                columns: new[] { "TenantId", "MilkCollectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkDispatches_CentreId_TenantId",
                table: "MilkDispatches",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkDispatches_TankId_TenantId",
                table: "MilkDispatches",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkDispatches_TenantId_DispatchNumber",
                table: "MilkDispatches",
                columns: new[] { "TenantId", "DispatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkDispatchLines_BatchId_TenantId",
                table: "MilkDispatchLines",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkDispatchLines_DispatchId_TenantId",
                table: "MilkDispatchLines",
                columns: new[] { "DispatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkDispatchLines_TenantId",
                table: "MilkDispatchLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceipts_Centre_Date",
                table: "MilkReceipts",
                columns: new[] { "TenantId", "CentreId", "ReceivedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceipts_CentreId_TenantId",
                table: "MilkReceipts",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceipts_TankId_TenantId",
                table: "MilkReceipts",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkReceipts_Idempotency",
                table: "MilkReceipts",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkReceipts_Tenant_Number",
                table: "MilkReceipts",
                columns: new[] { "TenantId", "ReceiptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceiptSources_BatchId_TenantId",
                table: "MilkReceiptSources",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceiptSources_MilkCollectionId_TenantId",
                table: "MilkReceiptSources",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceiptSources_ReceiptId_TenantId",
                table: "MilkReceiptSources",
                columns: new[] { "ReceiptId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReceiptSources_TenantId_MilkCollectionId",
                table: "MilkReceiptSources",
                columns: new[] { "TenantId", "MilkCollectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockAdjustments_BatchId_TenantId",
                table: "MilkStockAdjustments",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockAdjustments_CentreId_TenantId",
                table: "MilkStockAdjustments",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockAdjustments_TankId_TenantId",
                table: "MilkStockAdjustments",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockAdjustments_TenantId_IdempotencyKey",
                table: "MilkStockAdjustments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockAdjustments_TenantId_Status_RequestedAtUtc",
                table: "MilkStockAdjustments",
                columns: new[] { "TenantId", "Status", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockMovements_BatchId_TenantId",
                table: "MilkStockMovements",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockMovements_CentreId_TenantId",
                table: "MilkStockMovements",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockMovements_TankBalance",
                table: "MilkStockMovements",
                columns: new[] { "TenantId", "TankId", "LocationType", "IsQuarantined", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockMovements_TankId_TenantId",
                table: "MilkStockMovements",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStockMovements_TransitBalance",
                table: "MilkStockMovements",
                columns: new[] { "TenantId", "TransferId", "LocationType" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkStockMovements_Idempotency",
                table: "MilkStockMovements",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkStockMovements_Source",
                table: "MilkStockMovements",
                columns: new[] { "TenantId", "SourceType", "SourceReferenceId", "SourceLineId", "MovementType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransferLines_BatchId_TenantId",
                table: "MilkTransferLines",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransferLines_TenantId",
                table: "MilkTransferLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransferLines_TransferId_TenantId",
                table: "MilkTransferLines",
                columns: new[] { "TransferId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransfers_DestinationCentreId_TenantId",
                table: "MilkTransfers",
                columns: new[] { "DestinationCentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransfers_DestinationTankId_TenantId",
                table: "MilkTransfers",
                columns: new[] { "DestinationTankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransfers_SourceCentreId_TenantId",
                table: "MilkTransfers",
                columns: new[] { "SourceCentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransfers_SourceTankId_TenantId",
                table: "MilkTransfers",
                columns: new[] { "SourceTankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransfers_TenantId_Status_RequestedAtUtc",
                table: "MilkTransfers",
                columns: new[] { "TenantId", "Status", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkTransfers_TenantId_TransferNumber",
                table: "MilkTransfers",
                columns: new[] { "TenantId", "TransferNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TankCleaningRecords_MaintenanceRecordId_TenantId",
                table: "TankCleaningRecords",
                columns: new[] { "MaintenanceRecordId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TankCleaningRecords_TankId_TenantId",
                table: "TankCleaningRecords",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TankCleaningRecords_TenantId_TankId_StartedAtUtc",
                table: "TankCleaningRecords",
                columns: new[] { "TenantId", "TankId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TankMaintenanceRecords_TankId_TenantId",
                table: "TankMaintenanceRecords",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TankMaintenanceRecords_TenantId_TankId",
                table: "TankMaintenanceRecords",
                columns: new[] { "TenantId", "TankId" },
                unique: true,
                filter: "[Status] IN (1, 3)");

            migrationBuilder.CreateIndex(
                name: "IX_TankTemperatureReadings_CorrectsReadingId_TenantId",
                table: "TankTemperatureReadings",
                columns: new[] { "CorrectsReadingId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TankTemperatureReadings_TankId_TenantId",
                table: "TankTemperatureReadings",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TankTemperatureReadings_TenantId_IdempotencyKey",
                table: "TankTemperatureReadings",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TankTemperatureReadings_TenantId_TankId_MeasuredAtUtc",
                table: "TankTemperatureReadings",
                columns: new[] { "TenantId", "TankId", "MeasuredAtUtc" });

            migrationBuilder.Sql("""
                CREATE TRIGGER [dbo].[TR_MilkStockMovements_Immutable]
                ON [dbo].[MilkStockMovements]
                AFTER UPDATE, DELETE
                AS
                BEGIN
                    THROW 51000, 'Milk stock movements are immutable. Post a compensating movement.', 1;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_MilkStockMovements_Immutable];");
            migrationBuilder.DropTable(
                name: "MilkBatchMixingInputs");

            migrationBuilder.DropTable(
                name: "MilkBatchSources");

            migrationBuilder.DropTable(
                name: "MilkDispatchLines");

            migrationBuilder.DropTable(
                name: "MilkReceiptSources");

            migrationBuilder.DropTable(
                name: "MilkStockAdjustments");

            migrationBuilder.DropTable(
                name: "MilkStockMovements");

            migrationBuilder.DropTable(
                name: "MilkTransferLines");

            migrationBuilder.DropTable(
                name: "TankCleaningRecords");

            migrationBuilder.DropTable(
                name: "TankTemperatureReadings");

            migrationBuilder.DropTable(
                name: "TenantChillingSettings");

            migrationBuilder.DropTable(
                name: "MilkBatchMixingEvents");

            migrationBuilder.DropTable(
                name: "MilkDispatches");

            migrationBuilder.DropTable(
                name: "MilkReceipts");

            migrationBuilder.DropTable(
                name: "MilkTransfers");

            migrationBuilder.DropTable(
                name: "TankMaintenanceRecords");

            migrationBuilder.DropTable(
                name: "MilkBatches");

            migrationBuilder.DropColumn(
                name: "StockRevision",
                table: "MilkStorageTanks");
        }
    }
}
