using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMilkRateChartsAndAutomaticPricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM dbo.MilkCollections WHERE RatePerLitre IS NOT NULL AND RatePerLitre <> ROUND(RatePerLitre, 2)) THROW 51000, 'A saved milk rate has more than two decimal places. Resolve it before applying the rate precision change.', 1;");

            migrationBuilder.AlterColumn<decimal>(
                name: "RatePerLitre",
                table: "MilkCollections",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MilkRateChartDetailId",
                table: "MilkCollections",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MilkRateChartId",
                table: "MilkCollections",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MilkRateCharts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChartCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ChartName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    MilkType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PricingMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    PreviousVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ActivatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ActivatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkRateCharts", x => x.Id);
                    table.UniqueConstraint("AK_MilkRateCharts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkRateCharts_EffectivePeriod", "[EffectiveToUtc] IS NULL OR [EffectiveFromUtc] < [EffectiveToUtc]");
                    table.CheckConstraint("CK_MilkRateCharts_Version", "[VersionNumber] >= 1");
                    table.ForeignKey(
                        name: "FK_MilkRateCharts_AspNetUsers_ActivatedBy_TenantId",
                        columns: x => new { x.ActivatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkRateCharts_AspNetUsers_ApprovedBy_TenantId",
                        columns: x => new { x.ApprovedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkRateCharts_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkRateCharts_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkRateCharts_MilkRateCharts_PreviousVersionId_TenantId",
                        columns: x => new { x.PreviousVersionId, x.TenantId },
                        principalTable: "MilkRateCharts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkRateCharts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantMilkPricingSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CowPricingMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    BuffaloPricingMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    AmountDecimalPlaces = table.Column<int>(type: "int", nullable: false),
                    RateDecimalPlaces = table.Column<int>(type: "int", nullable: false),
                    MidpointRoundingMode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantMilkPricingSettings", x => x.Id);
                    table.UniqueConstraint("AK_TenantMilkPricingSettings_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_TenantMilkPricingSettings_Precision", "[AmountDecimalPlaces] = 2 AND [RateDecimalPlaces] = 2");
                    table.ForeignKey(
                        name: "FK_TenantMilkPricingSettings_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantMilkPricingSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkRateChartDetails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkRateChartId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    FatValue = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    FatFrom = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    FatTo = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    FatUpperInclusive = table.Column<bool>(type: "bit", nullable: false),
                    SNFFrom = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SNFTo = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SNFUpperInclusive = table.Column<bool>(type: "bit", nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkRateChartDetails", x => x.Id);
                    table.UniqueConstraint("AK_MilkRateChartDetails_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkRateChartDetails_PositiveRate", "[RatePerLitre] > 0");
                    table.ForeignKey(
                        name: "FK_MilkRateChartDetails_MilkRateCharts_MilkRateChartId_TenantId",
                        columns: x => new { x.MilkRateChartId, x.TenantId },
                        principalTable: "MilkRateCharts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkRateChartDetails_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkPricingHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkRateChartId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MilkRateChartDetailId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousPricingHistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MilkType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PricingStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PricingAction = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PricingTimestampUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AppliedQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    AppliedFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AppliedSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AppliedRatePerLitre = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CalculatedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PricingReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CalculatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CalculatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkPricingHistories", x => x.Id);
                    table.UniqueConstraint("AK_MilkPricingHistories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkPricingHistories_AspNetUsers_CalculatedBy_TenantId",
                        columns: x => new { x.CalculatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkPricingHistories_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkPricingHistories_MilkPricingHistories_PreviousPricingHistoryId_TenantId",
                        columns: x => new { x.PreviousPricingHistoryId, x.TenantId },
                        principalTable: "MilkPricingHistories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkPricingHistories_MilkRateChartDetails_MilkRateChartDetailId_TenantId",
                        columns: x => new { x.MilkRateChartDetailId, x.TenantId },
                        principalTable: "MilkRateChartDetails",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkPricingHistories_MilkRateCharts_MilkRateChartId_TenantId",
                        columns: x => new { x.MilkRateChartId, x.TenantId },
                        principalTable: "MilkRateCharts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkPricingHistories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_MilkRateChartDetailId_TenantId",
                table: "MilkCollections",
                columns: new[] { "MilkRateChartDetailId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollections_MilkRateChartId_TenantId",
                table: "MilkCollections",
                columns: new[] { "MilkRateChartId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkPricingHistories_CalculatedBy_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "CalculatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkPricingHistories_MilkCollectionId_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkPricingHistories_MilkRateChartDetailId_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "MilkRateChartDetailId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkPricingHistories_MilkRateChartId_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "MilkRateChartId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkPricingHistories_PreviousPricingHistoryId_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "PreviousPricingHistoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkPricingHistories_Tenant_Collection_Calculated",
                table: "MilkPricingHistories",
                columns: new[] { "TenantId", "MilkCollectionId", "CalculatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateChartDetails_MilkRateChartId_TenantId",
                table: "MilkRateChartDetails",
                columns: new[] { "MilkRateChartId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateChartDetails_Tenant_Chart_Matrix",
                table: "MilkRateChartDetails",
                columns: new[] { "TenantId", "MilkRateChartId", "FatFrom", "SNFFrom" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkRateChartDetails_Tenant_Chart_Fat",
                table: "MilkRateChartDetails",
                columns: new[] { "TenantId", "MilkRateChartId", "FatValue" },
                unique: true,
                filter: "[FatValue] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_MilkRateChartDetails_Tenant_Chart_Order",
                table: "MilkRateChartDetails",
                columns: new[] { "TenantId", "MilkRateChartId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_ActivatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "ActivatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_ApprovedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "ApprovedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_CreatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_PreviousVersionId_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "PreviousVersionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_Tenant_Previous_Version",
                table: "MilkRateCharts",
                columns: new[] { "TenantId", "PreviousVersionId", "VersionNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_Tenant_Type_Status_Effective",
                table: "MilkRateCharts",
                columns: new[] { "TenantId", "MilkType", "Status", "EffectiveFromUtc", "EffectiveToUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkRateCharts_UpdatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkRateCharts_Tenant_ChartCode",
                table: "MilkRateCharts",
                columns: new[] { "TenantId", "ChartCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantMilkPricingSettings_UpdatedBy_TenantId",
                table: "TenantMilkPricingSettings",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_TenantMilkPricingSettings_Tenant",
                table: "TenantMilkPricingSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollections_MilkRateChartDetails_MilkRateChartDetailId_TenantId",
                table: "MilkCollections",
                columns: new[] { "MilkRateChartDetailId", "TenantId" },
                principalTable: "MilkRateChartDetails",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollections_MilkRateCharts_MilkRateChartId_TenantId",
                table: "MilkCollections",
                columns: new[] { "MilkRateChartId", "TenantId" },
                principalTable: "MilkRateCharts",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkRateCharts_ValidateEffectivePeriod
                ON dbo.MilkRateCharts AFTER INSERT, UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @MaxUtc datetimeoffset = '9999-12-31T23:59:59.9999999+00:00';
                    IF EXISTS (
                        SELECT 1
                        FROM inserted i
                        JOIN dbo.MilkRateCharts c WITH (UPDLOCK, HOLDLOCK) ON c.TenantId = i.TenantId AND c.MilkType = i.MilkType AND c.Id <> i.Id
                        WHERE i.Status IN ('Active', 'Retired') AND c.Status IN ('Active', 'Retired')
                          AND i.EffectiveFromUtc < ISNULL(c.EffectiveToUtc, @MaxUtc)
                          AND c.EffectiveFromUtc < ISNULL(i.EffectiveToUtc, @MaxUtc)
                    )
                        THROW 51001, 'Active milk rate charts cannot have overlapping effective periods for the same tenant and milk type.', 1;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkRateCharts_Immutable
                ON dbo.MilkRateCharts AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @MaxUtc datetimeoffset = '9999-12-31T23:59:59.9999999+00:00';
                    IF EXISTS (
                        SELECT 1 FROM inserted i
                        WHERE i.Status <> 'Draft'
                          AND NOT EXISTS (SELECT 1 FROM deleted d WHERE d.Id = i.Id AND d.TenantId = i.TenantId)
                    )
                        THROW 51014, 'Rate charts must be created as drafts.', 1;
                    IF EXISTS (
                        SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id = d.Id AND i.TenantId = d.TenantId
                        WHERE d.Status <> 'Draft' AND (
                            i.Id IS NULL OR i.ChartCode <> d.ChartCode OR i.ChartName <> d.ChartName
                            OR i.MilkType <> d.MilkType OR i.PricingMethod <> d.PricingMethod
                            OR i.EffectiveFromUtc <> d.EffectiveFromUtc OR i.VersionNumber <> d.VersionNumber
                            OR ISNULL(i.PreviousVersionId, '00000000-0000-0000-0000-000000000000') <> ISNULL(d.PreviousVersionId, '00000000-0000-0000-0000-000000000000')
                            OR (d.Status = 'Retired' AND ISNULL(i.EffectiveToUtc, @MaxUtc) <> ISNULL(d.EffectiveToUtc, @MaxUtc))
                            OR (d.Status IN ('Approved', 'Active') AND i.Status NOT IN (d.Status, CASE d.Status WHEN 'Approved' THEN 'Active' ELSE 'Retired' END))
                            OR (d.Status = 'Retired' AND i.Status <> 'Retired')
                            OR (d.Status = 'Active' AND ISNULL(i.EffectiveToUtc, @MaxUtc) <> ISNULL(d.EffectiveToUtc, @MaxUtc) AND i.Status <> 'Retired')
                            OR (d.Status = 'Approved' AND ISNULL(i.EffectiveToUtc, @MaxUtc) <> ISNULL(d.EffectiveToUtc, @MaxUtc))
                        )
                    )
                        THROW 51002, 'Approved rate chart versions and their financial terms are immutable.', 1;

                    IF EXISTS (
                        SELECT 1 FROM inserted i
                        JOIN deleted d ON d.Id = i.Id AND d.TenantId = i.TenantId
                        WHERE d.Status = 'Draft' AND i.Status = 'Approved'
                          AND (
                              (i.PricingMethod = 'FixedRate' AND (SELECT COUNT(*) FROM dbo.MilkRateChartDetails x WHERE x.MilkRateChartId = i.Id AND x.TenantId = i.TenantId) <> 1)
                              OR (i.PricingMethod = 'FatBased' AND NOT EXISTS (SELECT 1 FROM dbo.MilkRateChartDetails x WHERE x.MilkRateChartId = i.Id AND x.TenantId = i.TenantId))
                              OR (i.PricingMethod = 'FatSnfMatrix' AND (
                                  (SELECT COUNT(*) FROM dbo.MilkRateChartDetails x WHERE x.MilkRateChartId = i.Id AND x.TenantId = i.TenantId)
                                    <> (SELECT COUNT(*) FROM (SELECT x.FatFrom, x.FatTo FROM dbo.MilkRateChartDetails x WHERE x.MilkRateChartId = i.Id AND x.TenantId = i.TenantId GROUP BY x.FatFrom, x.FatTo) f)
                                     * (SELECT COUNT(*) FROM (SELECT x.SNFFrom, x.SNFTo FROM dbo.MilkRateChartDetails x WHERE x.MilkRateChartId = i.Id AND x.TenantId = i.TenantId GROUP BY x.SNFFrom, x.SNFTo) s)
                                  OR EXISTS (SELECT 1 FROM dbo.MilkRateChartDetails x WHERE x.MilkRateChartId = i.Id AND x.TenantId = i.TenantId
                                      AND (x.FatUpperInclusive <> CASE WHEN x.FatTo = (SELECT MAX(y.FatTo) FROM dbo.MilkRateChartDetails y WHERE y.MilkRateChartId = i.Id AND y.TenantId = i.TenantId) THEN 1 ELSE 0 END
                                        OR x.SNFUpperInclusive <> CASE WHEN x.SNFTo = (SELECT MAX(y.SNFTo) FROM dbo.MilkRateChartDetails y WHERE y.MilkRateChartId = i.Id AND y.TenantId = i.TenantId) THEN 1 ELSE 0 END))
                              ))
                    ))
                        THROW 51013, 'A chart cannot be approved until every rate row is valid and matrix cells are complete with the approved final-edge rule.', 1;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkRateChartDetails_Validate
                ON dbo.MilkRateChartDetails AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (
                        SELECT 1 FROM deleted d JOIN dbo.MilkRateCharts c ON c.Id = d.MilkRateChartId AND c.TenantId = d.TenantId
                        WHERE c.Status <> 'Draft'
                    )
                        THROW 51003, 'Rate details can only be changed while their chart is a draft.', 1;

                    IF EXISTS (
                        SELECT 1 FROM inserted i JOIN dbo.MilkRateCharts c ON c.Id = i.MilkRateChartId AND c.TenantId = i.TenantId
                        WHERE NOT (
                            (c.PricingMethod = 'FixedRate' AND i.FatValue IS NULL AND i.FatFrom IS NULL AND i.FatTo IS NULL AND i.SNFFrom IS NULL AND i.SNFTo IS NULL AND i.FatUpperInclusive = 0 AND i.SNFUpperInclusive = 0)
                            OR (c.PricingMethod = 'FatBased' AND i.FatValue IS NOT NULL AND i.FatValue BETWEEN 0 AND 100 AND i.FatFrom IS NULL AND i.FatTo IS NULL AND i.SNFFrom IS NULL AND i.SNFTo IS NULL AND i.FatUpperInclusive = 0 AND i.SNFUpperInclusive = 0)
                            OR (c.PricingMethod = 'FatSnfMatrix' AND i.FatValue IS NULL AND i.FatFrom IS NOT NULL AND i.FatTo IS NOT NULL AND i.SNFFrom IS NOT NULL AND i.SNFTo IS NOT NULL AND i.FatFrom >= 0 AND i.FatFrom < i.FatTo AND i.FatTo <= 100 AND i.SNFFrom >= 0 AND i.SNFFrom < i.SNFTo AND i.SNFTo <= 100)
                        )
                    )
                        THROW 51004, 'Rate details do not match their chart pricing method or valid Fat/SNF ranges.', 1;

                    IF EXISTS (
                        SELECT 1 FROM inserted i JOIN dbo.MilkRateChartDetails d
                          ON d.TenantId = i.TenantId AND d.MilkRateChartId = i.MilkRateChartId AND d.Id <> i.Id
                        JOIN dbo.MilkRateCharts c ON c.Id = i.MilkRateChartId AND c.TenantId = i.TenantId AND c.PricingMethod = 'FatSnfMatrix'
                        WHERE ((i.FatFrom < d.FatTo AND d.FatFrom < i.FatTo)
                              OR (i.FatTo = d.FatFrom AND i.FatUpperInclusive = 1)
                              OR (d.FatTo = i.FatFrom AND d.FatUpperInclusive = 1))
                          AND ((i.SNFFrom < d.SNFTo AND d.SNFFrom < i.SNFTo)
                              OR (i.SNFTo = d.SNFFrom AND i.SNFUpperInclusive = 1)
                              OR (d.SNFTo = i.SNFFrom AND d.SNFUpperInclusive = 1))
                    )
                        THROW 51005, 'Fat/SNF rate cells cannot overlap.', 1;

                    IF EXISTS (
                        SELECT c.Id FROM dbo.MilkRateCharts c JOIN dbo.MilkRateChartDetails d ON d.MilkRateChartId = c.Id AND d.TenantId = c.TenantId
                        WHERE c.PricingMethod = 'FixedRate' AND c.Status = 'Draft'
                        GROUP BY c.Id HAVING COUNT(*) > 1
                    )
                        THROW 51006, 'A fixed rate chart must contain exactly one rate row.', 1;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkCollections_PricingReference
                ON dbo.MilkCollections AFTER INSERT, UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (
                        SELECT 1 FROM inserted i
                        WHERE (i.PricingStatus = 'PendingPricing' AND (i.RatePerLitre IS NOT NULL OR i.TotalAmount IS NOT NULL OR i.MilkRateChartId IS NOT NULL OR i.MilkRateChartDetailId IS NOT NULL))
                           OR (i.PricingStatus = 'Priced' AND (i.RatePerLitre IS NULL OR i.TotalAmount IS NULL OR i.MilkRateChartId IS NULL OR i.MilkRateChartDetailId IS NULL))
                    )
                        THROW 51007, 'Pending collections must have null prices; priced collections must reference a chart and detail.', 1;
                    IF EXISTS (
                        SELECT 1 FROM inserted i WHERE i.MilkRateChartDetailId IS NOT NULL
                          AND NOT EXISTS (SELECT 1 FROM dbo.MilkRateChartDetails d WHERE d.Id = i.MilkRateChartDetailId AND d.MilkRateChartId = i.MilkRateChartId AND d.TenantId = i.TenantId)
                    )
                        THROW 51008, 'The selected rate detail does not belong to the collection rate chart.', 1;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkPricingHistories_AppendOnly
                ON dbo.MilkPricingHistories AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51009, 'Milk pricing history is append-only.', 1;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkPricingHistories_ValidateReference
                ON dbo.MilkPricingHistories AFTER INSERT AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (
                        SELECT 1 FROM inserted i WHERE i.PricingStatus = 'PendingPricing'
                          AND (i.AppliedRatePerLitre IS NOT NULL OR i.CalculatedAmount IS NOT NULL OR i.MilkRateChartId IS NOT NULL OR i.MilkRateChartDetailId IS NOT NULL)
                    )
                        THROW 51010, 'Pending pricing history must not contain a rate, amount or chart reference.', 1;
                    IF EXISTS (
                        SELECT 1 FROM inserted i WHERE i.PricingStatus = 'Priced'
                          AND (i.AppliedRatePerLitre IS NULL OR i.CalculatedAmount IS NULL OR i.MilkRateChartId IS NULL OR i.MilkRateChartDetailId IS NULL)
                    )
                        THROW 51011, 'Priced history must contain a rate, amount, chart and rate detail.', 1;
                    IF EXISTS (
                        SELECT 1 FROM inserted i WHERE i.MilkRateChartDetailId IS NOT NULL
                          AND NOT EXISTS (SELECT 1 FROM dbo.MilkRateChartDetails d WHERE d.Id = i.MilkRateChartDetailId AND d.MilkRateChartId = i.MilkRateChartId AND d.TenantId = i.TenantId)
                    )
                        THROW 51012, 'The history rate detail does not belong to its recorded chart.', 1;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_MilkPricingHistories_ValidateReference; DROP TRIGGER IF EXISTS dbo.TR_MilkPricingHistories_AppendOnly; DROP TRIGGER IF EXISTS dbo.TR_MilkCollections_PricingReference; DROP TRIGGER IF EXISTS dbo.TR_MilkRateChartDetails_Validate; DROP TRIGGER IF EXISTS dbo.TR_MilkRateCharts_Immutable; DROP TRIGGER IF EXISTS dbo.TR_MilkRateCharts_ValidateEffectivePeriod;");
            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollections_MilkRateChartDetails_MilkRateChartDetailId_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollections_MilkRateCharts_MilkRateChartId_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropTable(
                name: "MilkPricingHistories");

            migrationBuilder.DropTable(
                name: "TenantMilkPricingSettings");

            migrationBuilder.DropTable(
                name: "MilkRateChartDetails");

            migrationBuilder.DropTable(
                name: "MilkRateCharts");

            migrationBuilder.DropIndex(
                name: "IX_MilkCollections_MilkRateChartDetailId_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropIndex(
                name: "IX_MilkCollections_MilkRateChartId_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropColumn(
                name: "MilkRateChartDetailId",
                table: "MilkCollections");

            migrationBuilder.DropColumn(
                name: "MilkRateChartId",
                table: "MilkCollections");

            migrationBuilder.AlterColumn<decimal>(
                name: "RatePerLitre",
                table: "MilkCollections",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldPrecision: 18,
                oldScale: 2,
                oldNullable: true);
        }
    }
}
