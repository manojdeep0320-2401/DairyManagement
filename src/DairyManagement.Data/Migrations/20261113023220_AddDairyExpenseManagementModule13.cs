using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDairyExpenseManagementModule13 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExpenseBudgets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseBudgets", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseBudgets_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ExpenseBudgets_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ParentCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseCategories", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseCategories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ExpenseCategories_ExpenseCategories_ParentCategoryId_TenantId",
                        columns: x => new { x.ParentCategoryId, x.TenantId },
                        principalTable: "ExpenseCategories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseCategories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseReportFinalizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedExpenseAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PendingApprovalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EligibleMilkLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ExpensePerLitre = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ReportSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FinalizedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    FinalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseReportFinalizations", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseReportFinalizations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ExpenseReportFinalizations_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseReportFinalizations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseVehicles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RegistrationNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseVehicles", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseVehicles_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ExpenseVehicles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantExpenseSettings",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ManagerApprovalLimit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    AllowSelfApproval = table.Column<bool>(type: "bit", nullable: false),
                    RequirePaymentReference = table.Column<bool>(type: "bit", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantExpenseSettings", x => x.TenantId);
                    table.ForeignKey(
                        name: "FK_TenantExpenseSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseBudgetRevisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BudgetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseBudgetRevisions", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseBudgetRevisions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ExpenseBudgetRevisions_ExpenseBudgets_BudgetId_TenantId",
                        columns: x => new { x.BudgetId, x.TenantId },
                        principalTable: "ExpenseBudgets",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseBudgetRevisions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseBudgetLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BudgetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BudgetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseBudgetLines", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseBudgetLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpenseBudgetLines_Amount", "CAST([BudgetAmount] AS DECIMAL(18,2)) >= 0");
                    table.ForeignKey(
                        name: "FK_ExpenseBudgetLines_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseBudgetLines_ExpenseBudgets_BudgetId_TenantId",
                        columns: x => new { x.BudgetId, x.TenantId },
                        principalTable: "ExpenseBudgets",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExpenseBudgetLines_ExpenseCategories_CategoryId_TenantId",
                        columns: x => new { x.CategoryId, x.TenantId },
                        principalTable: "ExpenseCategories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseBudgetLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseReceiptPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceiptRequiredAtOrAboveAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    AlwaysRequireReceipt = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseReceiptPolicies", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseReceiptPolicies_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpenseReceiptPolicies_Dates", "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]");
                    table.ForeignKey(
                        name: "FK_ExpenseReceiptPolicies_ExpenseCategories_CategoryId_TenantId",
                        columns: x => new { x.CategoryId, x.TenantId },
                        principalTable: "ExpenseCategories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseReceiptPolicies_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringExpenseSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Interval = table.Column<int>(type: "int", nullable: false),
                    DayOfMonth = table.Column<int>(type: "int", nullable: true),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: true),
                    NextOccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AmountBeforeTaxEstimate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmountEstimate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsPaused = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringExpenseSchedules", x => x.Id);
                    table.UniqueConstraint("AK_RecurringExpenseSchedules_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_RecurringExpenseSchedules_Dates", "[EndsOn] IS NULL OR [EndsOn] >= [StartsOn]");
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_CollectionRoutes_RouteId_TenantId",
                        columns: x => new { x.RouteId, x.TenantId },
                        principalTable: "CollectionRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_ExpenseCategories_CategoryId_TenantId",
                        columns: x => new { x.CategoryId, x.TenantId },
                        principalTable: "ExpenseCategories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_ExpenseVehicles_VehicleId_TenantId",
                        columns: x => new { x.VehicleId, x.TenantId },
                        principalTable: "ExpenseVehicles",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_InventorySuppliers_VendorId_TenantId",
                        columns: x => new { x.VendorId, x.TenantId },
                        principalTable: "InventorySuppliers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DairyExpenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ExpenseDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AmountBeforeTax = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecurringScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecurringOccurrenceDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ApprovedBudgetSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DairyExpenses", x => x.Id);
                    table.UniqueConstraint("AK_DairyExpenses_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DairyExpenses_Amounts", "CAST([AmountBeforeTax] AS DECIMAL(18,2)) > 0 AND CAST([TaxAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TotalAmount] AS DECIMAL(18,2)) = CAST([AmountBeforeTax] AS DECIMAL(18,2)) + CAST([TaxAmount] AS DECIMAL(18,2))");
                    table.ForeignKey(
                        name: "FK_DairyExpenses_ExpenseCategories_CategoryId_TenantId",
                        columns: x => new { x.CategoryId, x.TenantId },
                        principalTable: "ExpenseCategories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DairyExpenses_InventorySuppliers_VendorId_TenantId",
                        columns: x => new { x.VendorId, x.TenantId },
                        principalTable: "InventorySuppliers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DairyExpenses_RecurringExpenseSchedules_RecurringScheduleId_TenantId",
                        columns: x => new { x.RecurringScheduleId, x.TenantId },
                        principalTable: "RecurringExpenseSchedules",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DairyExpenses_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseAdjustments", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseAdjustments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpenseAdjustments_Amount", "CAST([Amount] AS DECIMAL(18,2)) > 0");
                    table.ForeignKey(
                        name: "FK_ExpenseAdjustments_DairyExpenses_ExpenseId_TenantId",
                        columns: x => new { x.ExpenseId, x.TenantId },
                        principalTable: "DairyExpenses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseAdjustments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseAllocations", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseAllocations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpenseAllocations_Amount", "CAST([AllocatedAmount] AS DECIMAL(18,2)) > 0");
                    table.ForeignKey(
                        name: "FK_ExpenseAllocations_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseAllocations_CollectionRoutes_RouteId_TenantId",
                        columns: x => new { x.RouteId, x.TenantId },
                        principalTable: "CollectionRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseAllocations_DairyExpenses_ExpenseId_TenantId",
                        columns: x => new { x.ExpenseId, x.TenantId },
                        principalTable: "DairyExpenses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseAllocations_ExpenseVehicles_VehicleId_TenantId",
                        columns: x => new { x.VehicleId, x.TenantId },
                        principalTable: "ExpenseVehicles",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseAllocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseApprovalHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ToStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    WasOverBudget = table.Column<bool>(type: "bit", nullable: false),
                    BudgetSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PerformedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PerformedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseApprovalHistories", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseApprovalHistories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalHistories_DairyExpenses_ExpenseId_TenantId",
                        columns: x => new { x.ExpenseId, x.TenantId },
                        principalTable: "DairyExpenses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalHistories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LengthBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ScanStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    UploadedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseAttachments", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseAttachments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpenseAttachments_Length", "[LengthBytes] > 0");
                    table.ForeignKey(
                        name: "FK_ExpenseAttachments_DairyExpenses_ExpenseId_TenantId",
                        columns: x => new { x.ExpenseId, x.TenantId },
                        principalTable: "DairyExpenses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseAttachments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpensePayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaymentReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpensePayments", x => x.Id);
                    table.UniqueConstraint("AK_ExpensePayments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpensePayments_Amount", "CAST([Amount] AS DECIMAL(18,2)) > 0");
                    table.ForeignKey(
                        name: "FK_ExpensePayments_DairyExpenses_ExpenseId_TenantId",
                        columns: x => new { x.ExpenseId, x.TenantId },
                        principalTable: "DairyExpenses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpensePayments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringExpenseOccurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringExpenseOccurrences", x => x.Id);
                    table.UniqueConstraint("AK_RecurringExpenseOccurrences_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_RecurringExpenseOccurrences_DairyExpenses_ExpenseId_TenantId",
                        columns: x => new { x.ExpenseId, x.TenantId },
                        principalTable: "DairyExpenses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseOccurrences_RecurringExpenseSchedules_ScheduleId_TenantId",
                        columns: x => new { x.ScheduleId, x.TenantId },
                        principalTable: "RecurringExpenseSchedules",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseOccurrences_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpensePaymentReversals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ReversedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReversedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpensePaymentReversals", x => x.Id);
                    table.UniqueConstraint("AK_ExpensePaymentReversals_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ExpensePaymentReversals_Amount", "CAST([Amount] AS DECIMAL(18,2)) > 0");
                    table.ForeignKey(
                        name: "FK_ExpensePaymentReversals_ExpensePayments_PaymentId_TenantId",
                        columns: x => new { x.PaymentId, x.TenantId },
                        principalTable: "ExpensePayments",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpensePaymentReversals_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_CategoryId_TenantId",
                table: "DairyExpenses",
                columns: new[] { "CategoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_RecurringScheduleId_TenantId",
                table: "DairyExpenses",
                columns: new[] { "RecurringScheduleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_TenantId_CategoryId_ExpenseDate",
                table: "DairyExpenses",
                columns: new[] { "TenantId", "CategoryId", "ExpenseDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_TenantId_ExpenseDate_Status",
                table: "DairyExpenses",
                columns: new[] { "TenantId", "ExpenseDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_TenantId_ExpenseNumber",
                table: "DairyExpenses",
                columns: new[] { "TenantId", "ExpenseNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_TenantId_IdempotencyKey",
                table: "DairyExpenses",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_TenantId_RecurringScheduleId_RecurringOccurrenceDate",
                table: "DairyExpenses",
                columns: new[] { "TenantId", "RecurringScheduleId", "RecurringOccurrenceDate" },
                unique: true,
                filter: "[RecurringScheduleId] IS NOT NULL AND [RecurringOccurrenceDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DairyExpenses_VendorId_TenantId",
                table: "DairyExpenses",
                columns: new[] { "VendorId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAdjustments_ExpenseId_TenantId",
                table: "ExpenseAdjustments",
                columns: new[] { "ExpenseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAdjustments_TenantId_ExpenseId_Status",
                table: "ExpenseAdjustments",
                columns: new[] { "TenantId", "ExpenseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAllocations_CentreId_TenantId",
                table: "ExpenseAllocations",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAllocations_ExpenseId_TenantId",
                table: "ExpenseAllocations",
                columns: new[] { "ExpenseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAllocations_RouteId_TenantId",
                table: "ExpenseAllocations",
                columns: new[] { "RouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAllocations_TenantId_CentreId",
                table: "ExpenseAllocations",
                columns: new[] { "TenantId", "CentreId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAllocations_TenantId_ExpenseId",
                table: "ExpenseAllocations",
                columns: new[] { "TenantId", "ExpenseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAllocations_VehicleId_TenantId",
                table: "ExpenseAllocations",
                columns: new[] { "VehicleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalHistories_ExpenseId_TenantId",
                table: "ExpenseApprovalHistories",
                columns: new[] { "ExpenseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalHistories_TenantId_ExpenseId_PerformedAtUtc",
                table: "ExpenseApprovalHistories",
                columns: new[] { "TenantId", "ExpenseId", "PerformedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAttachments_ExpenseId_TenantId",
                table: "ExpenseAttachments",
                columns: new[] { "ExpenseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAttachments_TenantId_ExpenseId_UploadedAtUtc",
                table: "ExpenseAttachments",
                columns: new[] { "TenantId", "ExpenseId", "UploadedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseAttachments_TenantId_StorageKey",
                table: "ExpenseAttachments",
                columns: new[] { "TenantId", "StorageKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgetLines_BudgetId_TenantId",
                table: "ExpenseBudgetLines",
                columns: new[] { "BudgetId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgetLines_CategoryId_TenantId",
                table: "ExpenseBudgetLines",
                columns: new[] { "CategoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgetLines_CentreId_TenantId",
                table: "ExpenseBudgetLines",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgetLines_TenantId_BudgetId_CategoryId_CentreId",
                table: "ExpenseBudgetLines",
                columns: new[] { "TenantId", "BudgetId", "CategoryId", "CentreId" },
                unique: true,
                filter: "[CentreId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgetRevisions_BudgetId_TenantId",
                table: "ExpenseBudgetRevisions",
                columns: new[] { "BudgetId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgetRevisions_TenantId_BudgetId_RevisionNumber",
                table: "ExpenseBudgetRevisions",
                columns: new[] { "TenantId", "BudgetId", "RevisionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseBudgets_TenantId_Year_Month",
                table: "ExpenseBudgets",
                columns: new[] { "TenantId", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_ParentCategoryId_TenantId",
                table: "ExpenseCategories",
                columns: new[] { "ParentCategoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_TenantId_CategoryCode",
                table: "ExpenseCategories",
                columns: new[] { "TenantId", "CategoryCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePaymentReversals_PaymentId_TenantId",
                table: "ExpensePaymentReversals",
                columns: new[] { "PaymentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePaymentReversals_TenantId_IdempotencyKey",
                table: "ExpensePaymentReversals",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePaymentReversals_TenantId_PaymentId",
                table: "ExpensePaymentReversals",
                columns: new[] { "TenantId", "PaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePayments_ExpenseId_TenantId",
                table: "ExpensePayments",
                columns: new[] { "ExpenseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePayments_TenantId_ExpenseId_PaymentDate",
                table: "ExpensePayments",
                columns: new[] { "TenantId", "ExpenseId", "PaymentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePayments_TenantId_IdempotencyKey",
                table: "ExpensePayments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseReceiptPolicies_CategoryId_TenantId",
                table: "ExpenseReceiptPolicies",
                columns: new[] { "CategoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseReceiptPolicies_TenantId_CategoryId_EffectiveFrom",
                table: "ExpenseReceiptPolicies",
                columns: new[] { "TenantId", "CategoryId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseReportFinalizations_CentreId_TenantId",
                table: "ExpenseReportFinalizations",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseReportFinalizations_TenantId_FromDate_ToDate_CentreId",
                table: "ExpenseReportFinalizations",
                columns: new[] { "TenantId", "FromDate", "ToDate", "CentreId" },
                unique: true,
                filter: "[CentreId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseVehicles_TenantId_RegistrationNumber",
                table: "ExpenseVehicles",
                columns: new[] { "TenantId", "RegistrationNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseVehicles_TenantId_VehicleCode",
                table: "ExpenseVehicles",
                columns: new[] { "TenantId", "VehicleCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseOccurrences_ExpenseId_TenantId",
                table: "RecurringExpenseOccurrences",
                columns: new[] { "ExpenseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseOccurrences_ScheduleId_TenantId",
                table: "RecurringExpenseOccurrences",
                columns: new[] { "ScheduleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseOccurrences_TenantId_ScheduleId_OccurrenceDate",
                table: "RecurringExpenseOccurrences",
                columns: new[] { "TenantId", "ScheduleId", "OccurrenceDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_CategoryId_TenantId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "CategoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_CentreId_TenantId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_RouteId_TenantId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "RouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_IsPaused_NextOccurrenceDate",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "IsPaused", "NextOccurrenceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_VehicleId_TenantId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "VehicleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_VendorId_TenantId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "VendorId", "TenantId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpenseAdjustments");

            migrationBuilder.DropTable(
                name: "ExpenseAllocations");

            migrationBuilder.DropTable(
                name: "ExpenseApprovalHistories");

            migrationBuilder.DropTable(
                name: "ExpenseAttachments");

            migrationBuilder.DropTable(
                name: "ExpenseBudgetLines");

            migrationBuilder.DropTable(
                name: "ExpenseBudgetRevisions");

            migrationBuilder.DropTable(
                name: "ExpensePaymentReversals");

            migrationBuilder.DropTable(
                name: "ExpenseReceiptPolicies");

            migrationBuilder.DropTable(
                name: "ExpenseReportFinalizations");

            migrationBuilder.DropTable(
                name: "RecurringExpenseOccurrences");

            migrationBuilder.DropTable(
                name: "TenantExpenseSettings");

            migrationBuilder.DropTable(
                name: "ExpenseBudgets");

            migrationBuilder.DropTable(
                name: "ExpensePayments");

            migrationBuilder.DropTable(
                name: "DairyExpenses");

            migrationBuilder.DropTable(
                name: "RecurringExpenseSchedules");

            migrationBuilder.DropTable(
                name: "ExpenseCategories");

            migrationBuilder.DropTable(
                name: "ExpenseVehicles");
        }
    }
}
