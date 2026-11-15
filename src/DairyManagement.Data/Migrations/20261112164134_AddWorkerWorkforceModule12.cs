using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkerWorkforceModule12 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantWorkforceSettings",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GpsPolicy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AllowManualFallbackWhenGpsUnavailable = table.Column<bool>(type: "bit", nullable: false),
                    MaximumGpsAccuracyMeters = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    MaximumGpsAgeMinutes = table.Column<int>(type: "int", nullable: false),
                    WorksiteGeofenceRadiusMeters = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    AbsenceCutoffAfterShiftEndMinutes = table.Column<int>(type: "int", nullable: false),
                    GpsRetentionDays = table.Column<int>(type: "int", nullable: false),
                    HalfDayMinimumWorkedRatio = table.Column<decimal>(type: "decimal(5,3)", precision: 5, scale: 3, nullable: false),
                    OvertimeHourlyRateMultiplier = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    OvertimeRoundingMinutes = table.Column<int>(type: "int", nullable: false),
                    WorkingDaysMask = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    PaidHolidaysCountAsPayableDay = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantWorkforceSettings", x => x.TenantId);
                    table.CheckConstraint("CK_TenantWorkforceSettings_Ranges", "[MaximumGpsAccuracyMeters] > 0 AND [MaximumGpsAgeMinutes] > 0 AND [AbsenceCutoffAfterShiftEndMinutes] >= 0 AND [GpsRetentionDays] > 0 AND [HalfDayMinimumWorkedRatio] > 0 AND [HalfDayMinimumWorkedRatio] <= 1 AND [OvertimeHourlyRateMultiplier] >= 0 AND [OvertimeRoundingMinutes] > 0");
                    table.ForeignKey(
                        name: "FK_TenantWorkforceSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerCollectionIncentiveExclusions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerCollectionIncentiveExclusions", x => x.Id);
                    table.UniqueConstraint("AK_WorkerCollectionIncentiveExclusions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_WorkerCollectionIncentiveExclusions_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerCollectionIncentiveExclusions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerHolidays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsPaid = table.Column<bool>(type: "bit", nullable: false),
                    CentreScopeJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerHolidays", x => x.Id);
                    table.UniqueConstraint("AK_WorkerHolidays_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_WorkerHolidays_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerIncentiveRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    RatePerAcceptedLitre = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    IncludeUntestedCollections = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerIncentiveRules", x => x.Id);
                    table.UniqueConstraint("AK_WorkerIncentiveRules_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerIncentiveRules_Range", "[RatePerAcceptedLitre] >= 0 AND ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom])");
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveRules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerLeaveTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsPaid = table.Column<bool>(type: "bit", nullable: false),
                    AnnualEntitlementDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    AllowHalfDay = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerLeaveTypes", x => x.Id);
                    table.UniqueConstraint("AK_WorkerLeaveTypes_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_WorkerLeaveTypes_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerPayrollPeriods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TotalGross = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalDeductions = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalNet = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalPaid = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerPayrollPeriods", x => x.Id);
                    table.UniqueConstraint("AK_WorkerPayrollPeriods_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerPayrollPeriods_Period", "[Month] BETWEEN 1 AND 12 AND [Year] BETWEEN 2000 AND 9999 AND [PeriodEnd] >= [PeriodStart] AND [TotalNet] >= 0 AND [TotalPaid] >= 0 AND [TotalPaid] <= [TotalNet]");
                    table.ForeignKey(
                        name: "FK_WorkerPayrollPeriods_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Workers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    MobileNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    WorkerType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ApplicationUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrimaryCentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JoiningDate = table.Column<DateOnly>(type: "date", nullable: false),
                    LeavingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EmploymentStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workers", x => x.Id);
                    table.UniqueConstraint("AK_Workers_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_Workers_Dates", "[LeavingDate] IS NULL OR [LeavingDate] >= [JoiningDate]");
                    table.ForeignKey(
                        name: "FK_Workers_AspNetUsers_ApplicationUserId_TenantId",
                        columns: x => new { x.ApplicationUserId, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Workers_ChillingCentres_PrimaryCentreId_TenantId",
                        columns: x => new { x.PrimaryCentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Workers_Collectors_CollectorId_TenantId",
                        columns: x => new { x.CollectorId, x.TenantId },
                        principalTable: "Collectors",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Workers_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkShifts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ShiftName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartLocalTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndLocalTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    IsOvernight = table.Column<bool>(type: "bit", nullable: false),
                    GracePeriodMinutes = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkShifts", x => x.Id);
                    table.UniqueConstraint("AK_WorkShifts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_WorkShifts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerPayrollApprovals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SnapshotHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerPayrollApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollApprovals_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollApprovals_WorkerPayrollPeriods_PayrollPeriodId_TenantId",
                        columns: x => new { x.PayrollPeriodId, x.TenantId },
                        principalTable: "WorkerPayrollPeriods",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerCompensationRateHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RateAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerCompensationRateHistory", x => x.Id);
                    table.UniqueConstraint("AK_WorkerCompensationRateHistory_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerCompensationRates_Range", "[RateAmount] > 0 AND ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom])");
                    table.ForeignKey(
                        name: "FK_WorkerCompensationRateHistory_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerCompensationRateHistory_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerIncentiveCalculations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AcceptedLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerIncentiveCalculations", x => x.Id);
                    table.UniqueConstraint("AK_WorkerIncentiveCalculations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerIncentiveCalculations_Period", "[PeriodEnd] >= [PeriodStart] AND [AcceptedLitres] >= 0 AND [Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveCalculations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveCalculations_WorkerIncentiveRules_RuleId_TenantId",
                        columns: x => new { x.RuleId, x.TenantId },
                        principalTable: "WorkerIncentiveRules",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveCalculations_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerLeaveBalanceEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeaveTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DaysDelta = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerLeaveBalanceEntries", x => x.Id);
                    table.CheckConstraint("CK_WorkerLeaveBalanceEntries_Days", "[DaysDelta] <> 0");
                    table.ForeignKey(
                        name: "FK_WorkerLeaveBalanceEntries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerLeaveBalanceEntries_WorkerLeaveTypes_LeaveTypeId_TenantId",
                        columns: x => new { x.LeaveTypeId, x.TenantId },
                        principalTable: "WorkerLeaveTypes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerLeaveBalanceEntries_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerLeaveRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeaveTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Duration = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RequestedDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerLeaveRequests", x => x.Id);
                    table.UniqueConstraint("AK_WorkerLeaveRequests_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerLeaveRequests_Dates", "[EndDate] >= [StartDate] AND [RequestedDays] > 0");
                    table.ForeignKey(
                        name: "FK_WorkerLeaveRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerLeaveRequests_WorkerLeaveTypes_LeaveTypeId_TenantId",
                        columns: x => new { x.LeaveTypeId, x.TenantId },
                        principalTable: "WorkerLeaveTypes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerLeaveRequests_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerPayrollAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceCorrectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AmountDelta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerPayrollAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollAdjustments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollAdjustments_WorkerPayrollPeriods_PayrollPeriodId_TenantId",
                        columns: x => new { x.PayrollPeriodId, x.TenantId },
                        principalTable: "WorkerPayrollPeriods",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollAdjustments_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerPayrollPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PaymentReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReversalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerPayrollPayments", x => x.Id);
                    table.UniqueConstraint("AK_WorkerPayrollPayments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerPayrollPayments_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_WorkerPayrollPayments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollPayments_WorkerPayrollPeriods_PayrollPeriodId_TenantId",
                        columns: x => new { x.PayrollPeriodId, x.TenantId },
                        principalTable: "WorkerPayrollPeriods",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollPayments_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerWorksiteAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    AssignedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerWorksiteAssignments", x => x.Id);
                    table.UniqueConstraint("AK_WorkerWorksiteAssignments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerWorksiteAssignments_Scope", "([Kind] = 'Centre' AND [CentreId] IS NOT NULL AND [RouteId] IS NULL) OR ([Kind] = 'Route' AND [RouteId] IS NOT NULL AND [CentreId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_WorkerWorksiteAssignments_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerWorksiteAssignments_CollectionRoutes_RouteId_TenantId",
                        columns: x => new { x.RouteId, x.TenantId },
                        principalTable: "CollectionRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerWorksiteAssignments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerWorksiteAssignments_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerShiftAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    AllowMultipleShifts = table.Column<bool>(type: "bit", nullable: false),
                    AssignedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerShiftAssignments", x => x.Id);
                    table.UniqueConstraint("AK_WorkerShiftAssignments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerShiftAssignments_Dates", "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]");
                    table.ForeignKey(
                        name: "FK_WorkerShiftAssignments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerShiftAssignments_WorkShifts_ShiftId_TenantId",
                        columns: x => new { x.ShiftId, x.TenantId },
                        principalTable: "WorkShifts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerShiftAssignments_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerPayrollLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompensationRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompensationType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    BaseRate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ScheduledDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    PayableDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    PaidLeaveDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    UnpaidLeaveDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    ApprovedOvertimeMinutes = table.Column<int>(type: "int", nullable: false),
                    OvertimeAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IncentiveAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Allowances = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Deductions = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CalculationSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerPayrollLines", x => x.Id);
                    table.UniqueConstraint("AK_WorkerPayrollLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerPayrollLines_Amounts", "[BaseRate] > 0 AND [PayableDays] >= 0 AND [GrossAmount] >= 0 AND [Deductions] >= 0 AND [NetAmount] >= 0");
                    table.ForeignKey(
                        name: "FK_WorkerPayrollLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollLines_WorkerCompensationRateHistory_CompensationRateId_TenantId",
                        columns: x => new { x.CompensationRateId, x.TenantId },
                        principalTable: "WorkerCompensationRateHistory",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollLines_WorkerPayrollPeriods_PayrollPeriodId_TenantId",
                        columns: x => new { x.PayrollPeriodId, x.TenantId },
                        principalTable: "WorkerPayrollPeriods",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerPayrollLines_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerIncentiveAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalculationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountDelta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerIncentiveAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveAdjustments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveAdjustments_WorkerIncentiveCalculations_CalculationId_TenantId",
                        columns: x => new { x.CalculationId, x.TenantId },
                        principalTable: "WorkerIncentiveCalculations",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerIncentiveCalculationLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalculationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QualityDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EligibleLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerIncentiveCalculationLines", x => x.Id);
                    table.CheckConstraint("CK_WorkerIncentiveCalculationLines_Amounts", "[EligibleLitres] > 0 AND [RatePerLitre] >= 0 AND [Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveCalculationLines_MilkCollections_MilkCollectionId_TenantId",
                        columns: x => new { x.MilkCollectionId, x.TenantId },
                        principalTable: "MilkCollections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveCalculationLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerIncentiveCalculationLines_WorkerIncentiveCalculations_CalculationId_TenantId",
                        columns: x => new { x.CalculationId, x.TenantId },
                        principalTable: "WorkerIncentiveCalculations",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerShiftOccurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartsAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsAbsenceFinalized = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerShiftOccurrences", x => x.Id);
                    table.UniqueConstraint("AK_WorkerShiftOccurrences_Id_WorkerId_TenantId", x => new { x.Id, x.WorkerId, x.TenantId });
                    table.CheckConstraint("CK_WorkerShiftOccurrences_Window", "[EndsAtUtc] > [StartsAtUtc]");
                    table.ForeignKey(
                        name: "FK_WorkerShiftOccurrences_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerShiftOccurrences_WorkerShiftAssignments_ShiftAssignmentId_TenantId",
                        columns: x => new { x.ShiftAssignmentId, x.TenantId },
                        principalTable: "WorkerShiftAssignments",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerShiftOccurrences_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerAttendances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftOccurrenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CheckInMethod = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    CheckOutMethod = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    CheckInAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CheckOutAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    WorkedMinutes = table.Column<int>(type: "int", nullable: true),
                    LateMinutes = table.Column<int>(type: "int", nullable: false),
                    EarlyDepartureMinutes = table.Column<int>(type: "int", nullable: false),
                    OvertimeMinutes = table.Column<int>(type: "int", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerAttendances", x => x.Id);
                    table.UniqueConstraint("AK_WorkerAttendances_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerAttendances_Window", "[CheckOutAtUtc] IS NULL OR [CheckInAtUtc] IS NULL OR [CheckOutAtUtc] >= [CheckInAtUtc]");
                    table.ForeignKey(
                        name: "FK_WorkerAttendances_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerAttendances_WorkerShiftOccurrences_ShiftOccurrenceId_WorkerId_TenantId",
                        columns: x => new { x.ShiftOccurrenceId, x.WorkerId, x.TenantId },
                        principalTable: "WorkerShiftOccurrences",
                        principalColumns: new[] { "Id", "WorkerId", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerAttendances_Workers_WorkerId_TenantId",
                        columns: x => new { x.WorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerAttendanceCorrectionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProposedSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequiresPayrollAdjustment = table.Column<bool>(type: "bit", nullable: false),
                    ExpectedAttendanceRowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerAttendanceCorrectionRequests", x => x.Id);
                    table.UniqueConstraint("AK_WorkerAttendanceCorrectionRequests_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_WorkerAttendanceCorrectionRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerAttendanceCorrectionRequests_WorkerAttendances_AttendanceId_TenantId",
                        columns: x => new { x.AttendanceId, x.TenantId },
                        principalTable: "WorkerAttendances",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerAttendanceEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClientReportedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    AccuracyMeters = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    LocationCapturedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LocationPermissionStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PerformedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerAttendanceEvents", x => x.Id);
                    table.UniqueConstraint("AK_WorkerAttendanceEvents_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_WorkerAttendanceEvents_Gps", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
                    table.ForeignKey(
                        name: "FK_WorkerAttendanceEvents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerAttendanceEvents_WorkerAttendances_AttendanceId_TenantId",
                        columns: x => new { x.AttendanceId, x.TenantId },
                        principalTable: "WorkerAttendances",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerOvertimeRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedMinutes = table.Column<int>(type: "int", nullable: false),
                    ApprovedMinutes = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerOvertimeRequests", x => x.Id);
                    table.UniqueConstraint("AK_WorkerOvertimeRequests_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_WorkerOvertimeRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerOvertimeRequests_WorkerAttendances_AttendanceId_TenantId",
                        columns: x => new { x.AttendanceId, x.TenantId },
                        principalTable: "WorkerAttendances",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerAttendanceLocationScrubAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RetentionDays = table.Column<int>(type: "int", nullable: false),
                    ScrubbedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ScrubbedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerAttendanceLocationScrubAudits", x => x.Id);
                    table.CheckConstraint("CK_WorkerAttendanceLocationScrubAudits_RetentionDays", "[RetentionDays] > 0");
                    table.ForeignKey(
                        name: "FK_WorkerAttendanceLocationScrubAudits_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerAttendanceLocationScrubAudits_WorkerAttendanceEvents_AttendanceEventId_TenantId",
                        columns: x => new { x.AttendanceEventId, x.TenantId },
                        principalTable: "WorkerAttendanceEvents",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceCorrectionRequests_AttendanceId_TenantId",
                table: "WorkerAttendanceCorrectionRequests",
                columns: new[] { "AttendanceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceCorrectionRequests_TenantId_AttendanceId_Status",
                table: "WorkerAttendanceCorrectionRequests",
                columns: new[] { "TenantId", "AttendanceId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceEvents_AttendanceId_TenantId",
                table: "WorkerAttendanceEvents",
                columns: new[] { "AttendanceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceEvents_TenantId_AttendanceId_ReceivedAtUtc",
                table: "WorkerAttendanceEvents",
                columns: new[] { "TenantId", "AttendanceId", "ReceivedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceEvents_TenantId_IdempotencyKey",
                table: "WorkerAttendanceEvents",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceLocationScrubAudits_AttendanceEventId_TenantId",
                table: "WorkerAttendanceLocationScrubAudits",
                columns: new[] { "AttendanceEventId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendanceLocationScrubAudits_TenantId_AttendanceEventId",
                table: "WorkerAttendanceLocationScrubAudits",
                columns: new[] { "TenantId", "AttendanceEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendances_ShiftOccurrenceId_WorkerId_TenantId",
                table: "WorkerAttendances",
                columns: new[] { "ShiftOccurrenceId", "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendances_TenantId_ShiftOccurrenceId",
                table: "WorkerAttendances",
                columns: new[] { "TenantId", "ShiftOccurrenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendances_TenantId_WorkerId_CreatedAtUtc",
                table: "WorkerAttendances",
                columns: new[] { "TenantId", "WorkerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerAttendances_WorkerId_TenantId",
                table: "WorkerAttendances",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerCollectionIncentiveExclusions_MilkCollectionId_TenantId",
                table: "WorkerCollectionIncentiveExclusions",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerCollectionIncentiveExclusions_TenantId_MilkCollectionId",
                table: "WorkerCollectionIncentiveExclusions",
                columns: new[] { "TenantId", "MilkCollectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerCompensationRateHistory_TenantId_WorkerId_EffectiveFrom",
                table: "WorkerCompensationRateHistory",
                columns: new[] { "TenantId", "WorkerId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerCompensationRateHistory_WorkerId_TenantId",
                table: "WorkerCompensationRateHistory",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerHolidays_TenantId_BusinessDate",
                table: "WorkerHolidays",
                columns: new[] { "TenantId", "BusinessDate" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveAdjustments_CalculationId_TenantId",
                table: "WorkerIncentiveAdjustments",
                columns: new[] { "CalculationId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveAdjustments_TenantId",
                table: "WorkerIncentiveAdjustments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculationLines_CalculationId_TenantId",
                table: "WorkerIncentiveCalculationLines",
                columns: new[] { "CalculationId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculationLines_MilkCollectionId_TenantId",
                table: "WorkerIncentiveCalculationLines",
                columns: new[] { "MilkCollectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculationLines_TenantId_MilkCollectionId",
                table: "WorkerIncentiveCalculationLines",
                columns: new[] { "TenantId", "MilkCollectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculations_RuleId_TenantId",
                table: "WorkerIncentiveCalculations",
                columns: new[] { "RuleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculations_TenantId_IdempotencyKey",
                table: "WorkerIncentiveCalculations",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculations_TenantId_WorkerId_PeriodStart_PeriodEnd_RuleId",
                table: "WorkerIncentiveCalculations",
                columns: new[] { "TenantId", "WorkerId", "PeriodStart", "PeriodEnd", "RuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveCalculations_WorkerId_TenantId",
                table: "WorkerIncentiveCalculations",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveRules_TenantId_RuleCode_EffectiveFrom",
                table: "WorkerIncentiveRules",
                columns: new[] { "TenantId", "RuleCode", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerIncentiveRules_TenantId_Status_EffectiveFrom_EffectiveTo",
                table: "WorkerIncentiveRules",
                columns: new[] { "TenantId", "Status", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveBalanceEntries_LeaveTypeId_TenantId",
                table: "WorkerLeaveBalanceEntries",
                columns: new[] { "LeaveTypeId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveBalanceEntries_TenantId_SourceType_SourceId",
                table: "WorkerLeaveBalanceEntries",
                columns: new[] { "TenantId", "SourceType", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveBalanceEntries_TenantId_WorkerId_LeaveTypeId_BusinessDate",
                table: "WorkerLeaveBalanceEntries",
                columns: new[] { "TenantId", "WorkerId", "LeaveTypeId", "BusinessDate" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveBalanceEntries_WorkerId_TenantId",
                table: "WorkerLeaveBalanceEntries",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveRequests_LeaveTypeId_TenantId",
                table: "WorkerLeaveRequests",
                columns: new[] { "LeaveTypeId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveRequests_TenantId_WorkerId_StartDate_EndDate_Status",
                table: "WorkerLeaveRequests",
                columns: new[] { "TenantId", "WorkerId", "StartDate", "EndDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveRequests_WorkerId_TenantId",
                table: "WorkerLeaveRequests",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeaveTypes_TenantId_Code",
                table: "WorkerLeaveTypes",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerOvertimeRequests_AttendanceId_TenantId",
                table: "WorkerOvertimeRequests",
                columns: new[] { "AttendanceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerOvertimeRequests_TenantId_AttendanceId",
                table: "WorkerOvertimeRequests",
                columns: new[] { "TenantId", "AttendanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollAdjustments_PayrollPeriodId_TenantId",
                table: "WorkerPayrollAdjustments",
                columns: new[] { "PayrollPeriodId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollAdjustments_TenantId",
                table: "WorkerPayrollAdjustments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollAdjustments_WorkerId_TenantId",
                table: "WorkerPayrollAdjustments",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollApprovals_PayrollPeriodId_TenantId",
                table: "WorkerPayrollApprovals",
                columns: new[] { "PayrollPeriodId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollApprovals_TenantId_PayrollPeriodId",
                table: "WorkerPayrollApprovals",
                columns: new[] { "TenantId", "PayrollPeriodId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollLines_CompensationRateId_TenantId",
                table: "WorkerPayrollLines",
                columns: new[] { "CompensationRateId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollLines_PayrollPeriodId_TenantId",
                table: "WorkerPayrollLines",
                columns: new[] { "PayrollPeriodId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollLines_TenantId_PayrollPeriodId_WorkerId",
                table: "WorkerPayrollLines",
                columns: new[] { "TenantId", "PayrollPeriodId", "WorkerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollLines_WorkerId_TenantId",
                table: "WorkerPayrollLines",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollPayments_PayrollPeriodId_TenantId",
                table: "WorkerPayrollPayments",
                columns: new[] { "PayrollPeriodId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollPayments_TenantId_IdempotencyKey",
                table: "WorkerPayrollPayments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollPayments_TenantId_PayrollPeriodId_WorkerId_Status",
                table: "WorkerPayrollPayments",
                columns: new[] { "TenantId", "PayrollPeriodId", "WorkerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollPayments_WorkerId_TenantId",
                table: "WorkerPayrollPayments",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollPeriods_TenantId_IdempotencyKey",
                table: "WorkerPayrollPeriods",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerPayrollPeriods_TenantId_Year_Month",
                table: "WorkerPayrollPeriods",
                columns: new[] { "TenantId", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Workers_ApplicationUserId_TenantId",
                table: "Workers",
                columns: new[] { "ApplicationUserId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Workers_CollectorId_TenantId",
                table: "Workers",
                columns: new[] { "CollectorId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Workers_PrimaryCentreId_TenantId",
                table: "Workers",
                columns: new[] { "PrimaryCentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Workers_TenantId_ApplicationUserId",
                table: "Workers",
                columns: new[] { "TenantId", "ApplicationUserId" },
                unique: true,
                filter: "[ApplicationUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Workers_TenantId_CollectorId",
                table: "Workers",
                columns: new[] { "TenantId", "CollectorId" },
                unique: true,
                filter: "[CollectorId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Workers_TenantId_EmploymentStatus_FullName",
                table: "Workers",
                columns: new[] { "TenantId", "EmploymentStatus", "FullName" });

            migrationBuilder.CreateIndex(
                name: "UX_Workers_Tenant_Code",
                table: "Workers",
                columns: new[] { "TenantId", "WorkerCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftAssignments_ShiftId_TenantId",
                table: "WorkerShiftAssignments",
                columns: new[] { "ShiftId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftAssignments_TenantId_WorkerId_EffectiveFrom_EffectiveTo",
                table: "WorkerShiftAssignments",
                columns: new[] { "TenantId", "WorkerId", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftAssignments_WorkerId_TenantId",
                table: "WorkerShiftAssignments",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftOccurrences_ShiftAssignmentId_TenantId",
                table: "WorkerShiftOccurrences",
                columns: new[] { "ShiftAssignmentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftOccurrences_TenantId_BusinessDate_StartsAtUtc",
                table: "WorkerShiftOccurrences",
                columns: new[] { "TenantId", "BusinessDate", "StartsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftOccurrences_TenantId_WorkerId_ShiftAssignmentId_BusinessDate",
                table: "WorkerShiftOccurrences",
                columns: new[] { "TenantId", "WorkerId", "ShiftAssignmentId", "BusinessDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkerShiftOccurrences_WorkerId_TenantId",
                table: "WorkerShiftOccurrences",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerWorksiteAssignments_CentreId_TenantId",
                table: "WorkerWorksiteAssignments",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerWorksiteAssignments_RouteId_TenantId",
                table: "WorkerWorksiteAssignments",
                columns: new[] { "RouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerWorksiteAssignments_TenantId_WorkerId_EffectiveFrom_EffectiveTo",
                table: "WorkerWorksiteAssignments",
                columns: new[] { "TenantId", "WorkerId", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerWorksiteAssignments_WorkerId_TenantId",
                table: "WorkerWorksiteAssignments",
                columns: new[] { "WorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkShifts_TenantId_IsActive_StartLocalTime",
                table: "WorkShifts",
                columns: new[] { "TenantId", "IsActive", "StartLocalTime" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkShifts_TenantId_ShiftCode",
                table: "WorkShifts",
                columns: new[] { "TenantId", "ShiftCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantWorkforceSettings");

            migrationBuilder.DropTable(
                name: "WorkerAttendanceCorrectionRequests");

            migrationBuilder.DropTable(
                name: "WorkerAttendanceLocationScrubAudits");

            migrationBuilder.DropTable(
                name: "WorkerCollectionIncentiveExclusions");

            migrationBuilder.DropTable(
                name: "WorkerHolidays");

            migrationBuilder.DropTable(
                name: "WorkerIncentiveAdjustments");

            migrationBuilder.DropTable(
                name: "WorkerIncentiveCalculationLines");

            migrationBuilder.DropTable(
                name: "WorkerLeaveBalanceEntries");

            migrationBuilder.DropTable(
                name: "WorkerLeaveRequests");

            migrationBuilder.DropTable(
                name: "WorkerOvertimeRequests");

            migrationBuilder.DropTable(
                name: "WorkerPayrollAdjustments");

            migrationBuilder.DropTable(
                name: "WorkerPayrollApprovals");

            migrationBuilder.DropTable(
                name: "WorkerPayrollLines");

            migrationBuilder.DropTable(
                name: "WorkerPayrollPayments");

            migrationBuilder.DropTable(
                name: "WorkerWorksiteAssignments");

            migrationBuilder.DropTable(
                name: "WorkerAttendanceEvents");

            migrationBuilder.DropTable(
                name: "WorkerIncentiveCalculations");

            migrationBuilder.DropTable(
                name: "WorkerLeaveTypes");

            migrationBuilder.DropTable(
                name: "WorkerCompensationRateHistory");

            migrationBuilder.DropTable(
                name: "WorkerPayrollPeriods");

            migrationBuilder.DropTable(
                name: "WorkerAttendances");

            migrationBuilder.DropTable(
                name: "WorkerIncentiveRules");

            migrationBuilder.DropTable(
                name: "WorkerShiftOccurrences");

            migrationBuilder.DropTable(
                name: "WorkerShiftAssignments");

            migrationBuilder.DropTable(
                name: "WorkShifts");

            migrationBuilder.DropTable(
                name: "Workers");
        }
    }
}
