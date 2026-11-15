using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMilkQualityModule10 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "HeldQuantityLitres",
                table: "FarmerSettlementLines",
                type: "decimal(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "MilkQualityDecisionId",
                table: "FarmerSettlementLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalQuantityLitres",
                table: "FarmerSettlementLines",
                type: "decimal(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "QualityTestingRequired",
                table: "FarmerSettlementLines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "RejectedQuantityLitres",
                table: "FarmerSettlementLines",
                type: "decimal(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "MilkQualitySamples",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SampleNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SampleType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CollectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CollectedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualitySamples", x => x.Id);
                    table.UniqueConstraint("AK_MilkQualitySamples_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkQualitySamples_AspNetUsers_CollectedBy_TenantId",
                        columns: x => new { x.CollectedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualitySamples_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualitySamples_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualitySamples_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityStandards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MinimumFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaximumFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MinimumSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaximumSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MinimumTemperatureCelsius = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                    MaximumTemperatureCelsius = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                    MinimumDensity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    MaximumDensity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    DensityUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    MinimumAcidity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    MaximumAcidity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    AcidityUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    AcidityMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityStandards", x => x.Id);
                    table.UniqueConstraint("AK_MilkQualityStandards_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkQualityStandards_AcidityRange", "[MinimumAcidity] IS NULL OR [MaximumAcidity] IS NULL OR [MinimumAcidity] <= [MaximumAcidity]");
                    table.CheckConstraint("CK_MilkQualityStandards_AcidityUnit", "([MinimumAcidity] IS NULL AND [MaximumAcidity] IS NULL AND [AcidityUnit] IS NULL AND [AcidityMethod] IS NULL) OR ([MinimumAcidity] IS NOT NULL OR [MaximumAcidity] IS NOT NULL) AND [AcidityUnit] IS NOT NULL AND [AcidityMethod] IS NOT NULL");
                    table.CheckConstraint("CK_MilkQualityStandards_DensityRange", "[MinimumDensity] IS NULL OR [MaximumDensity] IS NULL OR [MinimumDensity] <= [MaximumDensity]");
                    table.CheckConstraint("CK_MilkQualityStandards_DensityUnit", "([MinimumDensity] IS NULL AND [MaximumDensity] IS NULL AND [DensityUnit] IS NULL) OR ([MinimumDensity] IS NOT NULL OR [MaximumDensity] IS NOT NULL) AND [DensityUnit] IS NOT NULL");
                    table.CheckConstraint("CK_MilkQualityStandards_EffectivePeriod", "[EffectiveTo] IS NULL OR [EffectiveFrom] < [EffectiveTo]");
                    table.CheckConstraint("CK_MilkQualityStandards_FatRange", "[MinimumFatPercentage] IS NULL OR [MaximumFatPercentage] IS NULL OR [MinimumFatPercentage] <= [MaximumFatPercentage]");
                    table.CheckConstraint("CK_MilkQualityStandards_SNFRange", "[MinimumSNFPercentage] IS NULL OR [MaximumSNFPercentage] IS NULL OR [MinimumSNFPercentage] <= [MaximumSNFPercentage]");
                    table.CheckConstraint("CK_MilkQualityStandards_TemperatureRange", "[MinimumTemperatureCelsius] IS NULL OR [MaximumTemperatureCelsius] IS NULL OR [MinimumTemperatureCelsius] <= [MaximumTemperatureCelsius]");
                    table.CheckConstraint("CK_MilkQualityStandards_Version", "[VersionNumber] >= 1");
                    table.ForeignKey(
                        name: "FK_MilkQualityStandards_AspNetUsers_ApprovedBy_TenantId",
                        columns: x => new { x.ApprovedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityStandards_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityStandards_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantQualityConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    QualityTestingRequired = table.Column<bool>(type: "bit", nullable: false),
                    IsSeededDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantQualityConfigurations", x => x.Id);
                    table.UniqueConstraint("AK_TenantQualityConfigurations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_TenantQualityConfigurations_Version", "[VersionNumber] >= 1");
                    table.ForeignKey(
                        name: "FK_TenantQualityConfigurations_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantQualityConfigurations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityTestAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualitySampleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    MilkQualityStandardId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssessmentStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    FatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    TemperatureCelsius = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                    Density = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    DensityUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Acidity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    AcidityUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    AcidityMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TestMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityTestAttempts", x => x.Id);
                    table.UniqueConstraint("AK_MilkQualityTestAttempts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkQualityTestAttempts_AttemptNumber", "[AttemptNumber] >= 1");
                    table.ForeignKey(
                        name: "FK_MilkQualityTestAttempts_AspNetUsers_TestedBy_TenantId",
                        columns: x => new { x.TestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityTestAttempts_MilkQualitySamples_MilkQualitySampleId_TenantId",
                        columns: x => new { x.MilkQualitySampleId, x.TenantId },
                        principalTable: "MilkQualitySamples",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityTestAttempts_MilkQualityStandards_MilkQualityStandardId_TenantId",
                        columns: x => new { x.MilkQualityStandardId, x.TenantId },
                        principalTable: "MilkQualityStandards",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityTestAttempts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkAdulterationTests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityTestAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Result = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkAdulterationTests", x => x.Id);
                    table.UniqueConstraint("AK_MilkAdulterationTests_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkAdulterationTests_AspNetUsers_TestedBy_TenantId",
                        columns: x => new { x.TestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkAdulterationTests_MilkQualityTestAttempts_MilkQualityTestAttemptId_TenantId",
                        columns: x => new { x.MilkQualityTestAttemptId, x.TenantId },
                        principalTable: "MilkQualityTestAttempts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkAdulterationTests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityRetestRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualitySampleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequiredReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ConsumedTestAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConsumedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityRetestRequests", x => x.Id);
                    table.UniqueConstraint("AK_MilkQualityRetestRequests_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestRequests_AspNetUsers_RequestedBy_TenantId",
                        columns: x => new { x.RequestedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestRequests_AspNetUsers_ReviewedBy_TenantId",
                        columns: x => new { x.ReviewedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestRequests_MilkQualitySamples_MilkQualitySampleId_TenantId",
                        columns: x => new { x.MilkQualitySampleId, x.TenantId },
                        principalTable: "MilkQualitySamples",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestRequests_MilkQualityTestAttempts_ConsumedTestAttemptId_TenantId",
                        columns: x => new { x.ConsumedTestAttemptId, x.TenantId },
                        principalTable: "MilkQualityTestAttempts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SequenceNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AcceptedQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    RejectedQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    HeldQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    RequiredReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RetestRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DecidedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityDecisions", x => x.Id);
                    table.UniqueConstraint("AK_MilkQualityDecisions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkQualityDecisions_Quantities", "[SequenceNumber] >= 1 AND [AcceptedQuantityLitres] >= 0 AND [RejectedQuantityLitres] >= 0 AND [HeldQuantityLitres] >= 0");
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisions_AspNetUsers_DecidedBy_TenantId",
                        columns: x => new { x.DecidedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisions_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisions_MilkQualityRetestRequests_RetestRequestId_TenantId",
                        columns: x => new { x.RetestRequestId, x.TenantId },
                        principalTable: "MilkQualityRetestRequests",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityRetestHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityRetestRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PerformedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PerformedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MilkQualityTestAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityRetestHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestHistories_AspNetUsers_PerformedBy_TenantId",
                        columns: x => new { x.PerformedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestHistories_MilkQualityRetestRequests_MilkQualityRetestRequestId_TenantId",
                        columns: x => new { x.MilkQualityRetestRequestId, x.TenantId },
                        principalTable: "MilkQualityRetestRequests",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestHistories_MilkQualityTestAttempts_MilkQualityTestAttemptId_TenantId",
                        columns: x => new { x.MilkQualityTestAttemptId, x.TenantId },
                        principalTable: "MilkQualityTestAttempts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityRetestHistories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityDecisionAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityTestAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcceptedQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityDecisionAllocations", x => x.Id);
                    table.UniqueConstraint("AK_MilkQualityDecisionAllocations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkQualityDecisionAllocations_Quantity", "[AcceptedQuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisionAllocations_MilkQualityDecisions_MilkQualityDecisionId_TenantId",
                        columns: x => new { x.MilkQualityDecisionId, x.TenantId },
                        principalTable: "MilkQualityDecisions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisionAllocations_MilkQualityTestAttempts_MilkQualityTestAttemptId_TenantId",
                        columns: x => new { x.MilkQualityTestAttemptId, x.TenantId },
                        principalTable: "MilkQualityTestAttempts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityDecisionAllocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkQualityPriceSegments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityDecisionAllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkRateChartId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MilkRateChartDetailId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PricingTimestampUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AppliedQuantityLitres = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    AppliedFatPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AppliedSNFPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PricingReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CalculatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CalculatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkQualityPriceSegments", x => x.Id);
                    table.CheckConstraint("CK_MilkQualityPriceSegments_Price", "([Status] = 'Priced' AND [RatePerLitre] IS NOT NULL AND [Amount] IS NOT NULL) OR ([Status] <> 'Priced' AND [RatePerLitre] IS NULL AND [Amount] IS NULL)");
                    table.CheckConstraint("CK_MilkQualityPriceSegments_Quantity", "[AppliedQuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_AspNetUsers_CalculatedBy_TenantId",
                        columns: x => new { x.CalculatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_MilkQualityDecisionAllocations_MilkQualityDecisionAllocationId_TenantId",
                        columns: x => new { x.MilkQualityDecisionAllocationId, x.TenantId },
                        principalTable: "MilkQualityDecisionAllocations",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_MilkQualityDecisions_MilkQualityDecisionId_TenantId",
                        columns: x => new { x.MilkQualityDecisionId, x.TenantId },
                        principalTable: "MilkQualityDecisions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_MilkRateChartDetails_MilkRateChartDetailId_TenantId",
                        columns: x => new { x.MilkRateChartDetailId, x.TenantId },
                        principalTable: "MilkRateChartDetails",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_MilkRateCharts_MilkRateChartId_TenantId",
                        columns: x => new { x.MilkRateChartId, x.TenantId },
                        principalTable: "MilkRateCharts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkQualityPriceSegments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerSettlementLines_MilkQualityDecisionId_TenantId",
                table: "FarmerSettlementLines",
                columns: new[] { "MilkQualityDecisionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkAdulterationTests_MilkQualityTestAttemptId_TenantId",
                table: "MilkAdulterationTests",
                columns: new[] { "MilkQualityTestAttemptId", "TenantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkAdulterationTests_TestedBy_TenantId",
                table: "MilkAdulterationTests",
                columns: new[] { "TestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkAdulterationTests_Tenant_TestAttempt",
                table: "MilkAdulterationTests",
                columns: new[] { "TenantId", "MilkQualityTestAttemptId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityDecisionAllocations_MilkQualityDecisionId_TenantId",
                table: "MilkQualityDecisionAllocations",
                columns: new[] { "MilkQualityDecisionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityDecisionAllocations_MilkQualityTestAttemptId_TenantId",
                table: "MilkQualityDecisionAllocations",
                columns: new[] { "MilkQualityTestAttemptId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityDecisionAllocations_Tenant_Decision_Test",
                table: "MilkQualityDecisionAllocations",
                columns: new[] { "TenantId", "MilkQualityDecisionId", "MilkQualityTestAttemptId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityDecisions_DecidedBy_TenantId",
                table: "MilkQualityDecisions",
                columns: new[] { "DecidedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityDecisions_MilkCollectionId_TenantId",
                table: "MilkQualityDecisions",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityDecisions_RetestRequestId_TenantId",
                table: "MilkQualityDecisions",
                columns: new[] { "RetestRequestId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityDecisions_Tenant_Collection_Decided",
                table: "MilkQualityDecisions",
                columns: new[] { "TenantId", "MilkCollectionId", "DecidedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityDecisions_Tenant_Collection_Sequence",
                table: "MilkQualityDecisions",
                columns: new[] { "TenantId", "MilkCollectionId", "SequenceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityDecisions_Tenant_Idempotency",
                table: "MilkQualityDecisions",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_CalculatedBy_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "CalculatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_MilkCollectionId_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_MilkQualityDecisionAllocationId_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "MilkQualityDecisionAllocationId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_MilkQualityDecisionId_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "MilkQualityDecisionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_MilkRateChartDetailId_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "MilkRateChartDetailId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_MilkRateChartId_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "MilkRateChartId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityPriceSegments_Tenant_Allocation_Calculated",
                table: "MilkQualityPriceSegments",
                columns: new[] { "TenantId", "MilkQualityDecisionAllocationId", "CalculatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestHistories_MilkQualityRetestRequestId_TenantId",
                table: "MilkQualityRetestHistories",
                columns: new[] { "MilkQualityRetestRequestId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestHistories_MilkQualityTestAttemptId_TenantId",
                table: "MilkQualityRetestHistories",
                columns: new[] { "MilkQualityTestAttemptId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestHistories_PerformedBy_TenantId",
                table: "MilkQualityRetestHistories",
                columns: new[] { "PerformedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestHistories_Tenant_Request_Performed",
                table: "MilkQualityRetestHistories",
                columns: new[] { "TenantId", "MilkQualityRetestRequestId", "PerformedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestRequests_ConsumedTestAttemptId_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "ConsumedTestAttemptId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestRequests_MilkQualitySampleId_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "MilkQualitySampleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestRequests_RequestedBy_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "RequestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityRetestRequests_ReviewedBy_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "ReviewedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityRetestRequests_Tenant_Idempotency",
                table: "MilkQualityRetestRequests",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityRetestRequests_Tenant_Sample_Active",
                table: "MilkQualityRetestRequests",
                columns: new[] { "TenantId", "MilkQualitySampleId" },
                unique: true,
                filter: "[Status] IN ('PendingApproval', 'Approved')");

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualitySamples_CollectedBy_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "CollectedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualitySamples_CreatedBy_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualitySamples_MilkCollectionId_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualitySamples_Tenant_Collection_Created",
                table: "MilkQualitySamples",
                columns: new[] { "TenantId", "MilkCollectionId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualitySamples_Tenant_Idempotency",
                table: "MilkQualitySamples",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualitySamples_Tenant_SampleNumber",
                table: "MilkQualitySamples",
                columns: new[] { "TenantId", "SampleNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityStandards_ApprovedBy_TenantId",
                table: "MilkQualityStandards",
                columns: new[] { "ApprovedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityStandards_CreatedBy_TenantId",
                table: "MilkQualityStandards",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityStandards_Tenant_Type_Status_Effective",
                table: "MilkQualityStandards",
                columns: new[] { "TenantId", "MilkType", "Status", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityStandards_Tenant_Type_Version",
                table: "MilkQualityStandards",
                columns: new[] { "TenantId", "MilkType", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityTestAttempts_MilkQualitySampleId_TenantId",
                table: "MilkQualityTestAttempts",
                columns: new[] { "MilkQualitySampleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityTestAttempts_MilkQualityStandardId_TenantId",
                table: "MilkQualityTestAttempts",
                columns: new[] { "MilkQualityStandardId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkQualityTestAttempts_TestedBy_TenantId",
                table: "MilkQualityTestAttempts",
                columns: new[] { "TestedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityTestAttempts_Tenant_Idempotency",
                table: "MilkQualityTestAttempts",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkQualityTestAttempts_Tenant_Sample_Attempt",
                table: "MilkQualityTestAttempts",
                columns: new[] { "TenantId", "MilkQualitySampleId", "AttemptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantQualityConfigurations_CreatedBy_TenantId",
                table: "TenantQualityConfigurations",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_TenantQualityConfigurations_Tenant_EffectiveFrom",
                table: "TenantQualityConfigurations",
                columns: new[] { "TenantId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TenantQualityConfigurations_Tenant_Version",
                table: "TenantQualityConfigurations",
                columns: new[] { "TenantId", "VersionNumber" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementLines_MilkQualityDecisions_MilkQualityDecisionId_TenantId",
                table: "FarmerSettlementLines",
                columns: new[] { "MilkQualityDecisionId", "TenantId" },
                principalTable: "MilkQualityDecisions",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("UPDATE [FarmerSettlementLines] SET [OriginalQuantityLitres] = [QuantityLitres] WHERE [OriginalQuantityLitres] = 0;");
            migrationBuilder.Sql("""
                INSERT INTO [TenantQualityConfigurations]
                    ([Id], [TenantId], [VersionNumber], [EffectiveFrom], [QualityTestingRequired], [IsSeededDefault], [CreatedAtUtc], [CreatedBy])
                SELECT NEWID(), [t].[Id], 1, CONVERT(date, '0001-01-01'), 0, 1,
                    TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'), NULL
                FROM [Tenants] AS [t]
                WHERE NOT EXISTS (SELECT 1 FROM [TenantQualityConfigurations] AS [q] WHERE [q].[TenantId] = [t].[Id]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementLines_MilkQualityDecisions_MilkQualityDecisionId_TenantId",
                table: "FarmerSettlementLines");

            migrationBuilder.DropTable(
                name: "MilkAdulterationTests");

            migrationBuilder.DropTable(
                name: "MilkQualityPriceSegments");

            migrationBuilder.DropTable(
                name: "MilkQualityRetestHistories");

            migrationBuilder.DropTable(
                name: "TenantQualityConfigurations");

            migrationBuilder.DropTable(
                name: "MilkQualityDecisionAllocations");

            migrationBuilder.DropTable(
                name: "MilkQualityDecisions");

            migrationBuilder.DropTable(
                name: "MilkQualityRetestRequests");

            migrationBuilder.DropTable(
                name: "MilkQualityTestAttempts");

            migrationBuilder.DropTable(
                name: "MilkQualitySamples");

            migrationBuilder.DropTable(
                name: "MilkQualityStandards");

            migrationBuilder.DropIndex(
                name: "IX_FarmerSettlementLines_MilkQualityDecisionId_TenantId",
                table: "FarmerSettlementLines");

            migrationBuilder.DropColumn(
                name: "HeldQuantityLitres",
                table: "FarmerSettlementLines");

            migrationBuilder.DropColumn(
                name: "MilkQualityDecisionId",
                table: "FarmerSettlementLines");

            migrationBuilder.DropColumn(
                name: "OriginalQuantityLitres",
                table: "FarmerSettlementLines");

            migrationBuilder.DropColumn(
                name: "QualityTestingRequired",
                table: "FarmerSettlementLines");

            migrationBuilder.DropColumn(
                name: "RejectedQuantityLitres",
                table: "FarmerSettlementLines");
        }
    }
}
