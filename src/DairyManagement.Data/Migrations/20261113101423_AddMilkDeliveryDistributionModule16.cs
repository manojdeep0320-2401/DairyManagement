using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMilkDeliveryDistributionModule16 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsQuarantineOnly",
                table: "MilkStorageTanks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "DeliveryRoutes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RouteCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RouteName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ShiftType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryRoutes", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryRoutes_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DeliveryRoutes_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRoutes_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionCustomers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    CustomerType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MobileNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    NormalizedMobileNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    BillingAddress = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: true),
                    TaxRegistrationNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    CreditLimit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentTermsDays = table.Column<int>(type: "int", nullable: false),
                    IsCreditSuspended = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionCustomers", x => x.Id);
                    table.UniqueConstraint("AK_DistributionCustomers_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DistributionCustomers_Limits", "[CreditLimit] >= 0 AND [PaymentTermsDays] >= 0");
                    table.ForeignKey(
                        name: "FK_DistributionCustomers_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionVehicleProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenseVehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapacityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SupportsCowMilk = table.Column<bool>(type: "bit", nullable: false),
                    SupportsBuffaloMilk = table.Column<bool>(type: "bit", nullable: false),
                    SupportsMixedMilk = table.Column<bool>(type: "bit", nullable: false),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionVehicleProfiles", x => x.Id);
                    table.UniqueConstraint("AK_DistributionVehicleProfiles_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DistributionVehicleProfiles_Capacity", "[CapacityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_DistributionVehicleProfiles_ExpenseVehicles_ExpenseVehicleId_TenantId",
                        columns: x => new { x.ExpenseVehicleId, x.TenantId },
                        principalTable: "ExpenseVehicles",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionVehicleProfiles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkProducts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProductName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    MilkType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequiresMixedBatch = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkProducts", x => x.Id);
                    table.UniqueConstraint("AK_MilkProducts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkProducts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantDistributionSettings",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReservationExpiryHours = table.Column<int>(type: "int", nullable: false),
                    ProofRetentionDays = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantDistributionSettings", x => x.TenantId);
                    table.CheckConstraint("CK_TenantDistributionSettings_Retention", "[ReservationExpiryHours] BETWEEN 1 AND 168 AND [ProofRetentionDays] BETWEEN 1 AND 3650");
                    table.ForeignKey(
                        name: "FK_TenantDistributionSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerInvoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CustomerNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    CustomerTaxRegistrationSnapshot = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    BillingAddressSnapshot = table.Column<string>(type: "nvarchar(900)", maxLength: 900, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerInvoices", x => x.Id);
                    table.UniqueConstraint("AK_CustomerInvoices_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_CustomerInvoices_Amounts", "[Subtotal] >= 0 AND [DiscountAmount] >= 0 AND [TaxAmount] >= 0 AND [TotalAmount] >= 0 AND [PaidAmount] >= 0 AND [PaidAmount] <= [TotalAmount]");
                    table.ForeignKey(
                        name: "FK_CustomerInvoices_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerInvoices_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPayments", x => x.Id);
                    table.UniqueConstraint("AK_CustomerPayments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerPayments_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPayments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionCustomerAddresses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AddressLine = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: false),
                    City = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    District = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PostalCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionCustomerAddresses", x => x.Id);
                    table.UniqueConstraint("AK_DistributionCustomerAddresses_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DistributionCustomerAddresses_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionCustomerAddresses_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryRouteAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryRouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DriverWorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryRouteAssignments", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryRouteAssignments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DeliveryRouteAssignments_DeliveryRoutes_DeliveryRouteId_TenantId",
                        columns: x => new { x.DeliveryRouteId, x.TenantId },
                        principalTable: "DeliveryRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRouteAssignments_DistributionVehicleProfiles_VehicleProfileId_TenantId",
                        columns: x => new { x.VehicleProfileId, x.TenantId },
                        principalTable: "DistributionVehicleProfiles",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRouteAssignments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRouteAssignments_Workers_DriverWorkerId_TenantId",
                        columns: x => new { x.DriverWorkerId, x.TenantId },
                        principalTable: "Workers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerSellingRates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RatePerLitre = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ApprovalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerSellingRates", x => x.Id);
                    table.UniqueConstraint("AK_CustomerSellingRates_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_CustomerSellingRates_Period", "[RatePerLitre] > 0 AND ([EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom])");
                    table.ForeignKey(
                        name: "FK_CustomerSellingRates_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerSellingRates_MilkProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "MilkProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerSellingRates_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionTaxRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaxCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsTaxExempt = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionTaxRules", x => x.Id);
                    table.UniqueConstraint("AK_DistributionTaxRules_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DistributionTaxRules_Period", "([EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom])");
                    table.ForeignKey(
                        name: "FK_DistributionTaxRules_MilkProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "MilkProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionTaxRules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerCreditNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreditNoteNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerCreditNotes", x => x.Id);
                    table.UniqueConstraint("AK_CustomerCreditNotes_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerCreditNotes_CustomerInvoices_CustomerInvoiceId_TenantId",
                        columns: x => new { x.CustomerInvoiceId, x.TenantId },
                        principalTable: "CustomerInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerCreditNotes_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerReceivableLedger",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DebitAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerReceivableLedger", x => x.Id);
                    table.UniqueConstraint("AK_CustomerReceivableLedger_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_CustomerReceivableLedger_Direction", "[DebitAmount] >= 0 AND [CreditAmount] >= 0 AND (([DebitAmount] > 0 AND [CreditAmount] = 0) OR ([CreditAmount] > 0 AND [DebitAmount] = 0))");
                    table.ForeignKey(
                        name: "FK_CustomerReceivableLedger_CustomerInvoices_CustomerInvoiceId_TenantId",
                        columns: x => new { x.CustomerInvoiceId, x.TenantId },
                        principalTable: "CustomerInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerReceivableLedger_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerReceivableLedger_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerPaymentAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AllocatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AllocatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPaymentAllocations", x => x.Id);
                    table.UniqueConstraint("AK_CustomerPaymentAllocations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerPaymentAllocations_CustomerInvoices_CustomerInvoiceId_TenantId",
                        columns: x => new { x.CustomerInvoiceId, x.TenantId },
                        principalTable: "CustomerInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentAllocations_CustomerPayments_CustomerPaymentId_TenantId",
                        columns: x => new { x.CustomerPaymentId, x.TenantId },
                        principalTable: "CustomerPayments",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentAllocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerPaymentReversals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPaymentReversals", x => x.Id);
                    table.UniqueConstraint("AK_CustomerPaymentReversals_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerPaymentReversals_CustomerPayments_CustomerPaymentId_TenantId",
                        columns: x => new { x.CustomerPaymentId, x.TenantId },
                        principalTable: "CustomerPayments",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentReversals_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryAddressId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(28)", maxLength: 28, nullable: false),
                    CustomerNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    AddressSnapshot = table.Column<string>(type: "nvarchar(900)", maxLength: 900, nullable: false),
                    RecurringCustomerOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrders", x => x.Id);
                    table.UniqueConstraint("AK_CustomerOrders_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerOrders_DistributionCustomerAddresses_DeliveryAddressId_TenantId",
                        columns: x => new { x.DeliveryAddressId, x.TenantId },
                        principalTable: "DistributionCustomerAddresses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerOrders_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerOrders_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryRouteStops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryRouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddressId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    PlannedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryRouteStops", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryRouteStops_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DeliveryRouteStops_DeliveryRoutes_DeliveryRouteId_TenantId",
                        columns: x => new { x.DeliveryRouteId, x.TenantId },
                        principalTable: "DeliveryRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRouteStops_DistributionCustomerAddresses_AddressId_TenantId",
                        columns: x => new { x.AddressId, x.TenantId },
                        principalTable: "DistributionCustomerAddresses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRouteStops_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryRouteStops_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringCustomerOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryAddressId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DaysOfWeekMask = table.Column<int>(type: "int", nullable: false),
                    ShiftType = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringCustomerOrders", x => x.Id);
                    table.UniqueConstraint("AK_RecurringCustomerOrders_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_RecurringCustomerOrders_DistributionCustomerAddresses_DeliveryAddressId_TenantId",
                        columns: x => new { x.DeliveryAddressId, x.TenantId },
                        principalTable: "DistributionCustomerAddresses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringCustomerOrders_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringCustomerOrders_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionDispatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryRouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RouteAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DispatchDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(28)", maxLength: 28, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionDispatches", x => x.Id);
                    table.UniqueConstraint("AK_DistributionDispatches_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DistributionDispatches_ChillingCentres_CentreId_TenantId",
                        columns: x => new { x.CentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatches_DeliveryRouteAssignments_RouteAssignmentId_TenantId",
                        columns: x => new { x.RouteAssignmentId, x.TenantId },
                        principalTable: "DeliveryRouteAssignments",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatches_DeliveryRoutes_DeliveryRouteId_TenantId",
                        columns: x => new { x.DeliveryRouteId, x.TenantId },
                        principalTable: "DeliveryRoutes",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatches_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SellingRateApprovalHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerSellingRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellingRateApprovalHistories", x => x.Id);
                    table.UniqueConstraint("AK_SellingRateApprovalHistories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SellingRateApprovalHistories_CustomerSellingRates_CustomerSellingRateId_TenantId",
                        columns: x => new { x.CustomerSellingRateId, x.TenantId },
                        principalTable: "CustomerSellingRates",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SellingRateApprovalHistories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionTaxRuleComponents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistributionTaxRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ComponentCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RatePercent = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionTaxRuleComponents", x => x.Id);
                    table.UniqueConstraint("AK_DistributionTaxRuleComponents_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DistributionTaxRuleComponents_DistributionTaxRules_DistributionTaxRuleId_TenantId",
                        columns: x => new { x.DistributionTaxRuleId, x.TenantId },
                        principalTable: "DistributionTaxRules",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionTaxRuleComponents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerPaymentReversalAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerPaymentReversalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPaymentReversalAllocations", x => x.Id);
                    table.UniqueConstraint("AK_CustomerPaymentReversalAllocations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerPaymentReversalAllocations_CustomerInvoices_CustomerInvoiceId_TenantId",
                        columns: x => new { x.CustomerInvoiceId, x.TenantId },
                        principalTable: "CustomerInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentReversalAllocations_CustomerPaymentReversals_CustomerPaymentReversalId_TenantId",
                        columns: x => new { x.CustomerPaymentReversalId, x.TenantId },
                        principalTable: "CustomerPaymentReversals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentReversalAllocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerCreditOverrides",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreditLimitSnapshot = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrentExposureSnapshot = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RequestedExposureSnapshot = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerCreditOverrides", x => x.Id);
                    table.UniqueConstraint("AK_CustomerCreditOverrides_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerCreditOverrides_CustomerOrders_CustomerOrderId_TenantId",
                        columns: x => new { x.CustomerOrderId, x.TenantId },
                        principalTable: "CustomerOrders",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerCreditOverrides_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerCreditOverrides_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrderItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DispatchedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DeliveredQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ReturnedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    RateSnapshot = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    SellingRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderItems", x => x.Id);
                    table.UniqueConstraint("AK_CustomerOrderItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_CustomerOrderItems_Quantities", "[OrderedQuantityLitres] > 0 AND [DispatchedQuantityLitres] >= 0 AND [DeliveredQuantityLitres] >= 0 AND [ReturnedQuantityLitres] >= 0 AND [DeliveredQuantityLitres] + [ReturnedQuantityLitres] <= [DispatchedQuantityLitres] AND [RateSnapshot] >= 0");
                    table.ForeignKey(
                        name: "FK_CustomerOrderItems_CustomerOrders_CustomerOrderId_TenantId",
                        columns: x => new { x.CustomerOrderId, x.TenantId },
                        principalTable: "CustomerOrders",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerOrderItems_CustomerSellingRates_SellingRateId_TenantId",
                        columns: x => new { x.SellingRateId, x.TenantId },
                        principalTable: "CustomerSellingRates",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerOrderItems_MilkProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "MilkProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerOrderItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringCustomerOrderItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecurringCustomerOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringCustomerOrderItems", x => x.Id);
                    table.UniqueConstraint("AK_RecurringCustomerOrderItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_RecurringCustomerOrderItems_MilkProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "MilkProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringCustomerOrderItems_RecurringCustomerOrders_RecurringCustomerOrderId_TenantId",
                        columns: x => new { x.RecurringCustomerOrderId, x.TenantId },
                        principalTable: "RecurringCustomerOrders",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringCustomerOrderItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringOrderGenerations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecurringCustomerOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CustomerOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringOrderGenerations", x => x.Id);
                    table.UniqueConstraint("AK_RecurringOrderGenerations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_RecurringOrderGenerations_CustomerOrders_CustomerOrderId_TenantId",
                        columns: x => new { x.CustomerOrderId, x.TenantId },
                        principalTable: "CustomerOrders",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringOrderGenerations_RecurringCustomerOrders_RecurringCustomerOrderId_TenantId",
                        columns: x => new { x.RecurringCustomerOrderId, x.TenantId },
                        principalTable: "RecurringCustomerOrders",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringOrderGenerations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryConfirmations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistributionDispatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddressId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiverName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    ReceiverPhone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    FailureReason = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    GpsAccuracyMeters = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    GpsCapturedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryConfirmations", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryConfirmations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DeliveryConfirmations_Gps", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmations_DistributionCustomerAddresses_AddressId_TenantId",
                        columns: x => new { x.AddressId, x.TenantId },
                        principalTable: "DistributionCustomerAddresses",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmations_DistributionCustomers_CustomerId_TenantId",
                        columns: x => new { x.CustomerId, x.TenantId },
                        principalTable: "DistributionCustomers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmations_DistributionDispatches_DistributionDispatchId_TenantId",
                        columns: x => new { x.DistributionDispatchId, x.TenantId },
                        principalTable: "DistributionDispatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryStatusHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistributionDispatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryStatusHistories", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryStatusHistories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DeliveryStatusHistories_DistributionDispatches_DistributionDispatchId_TenantId",
                        columns: x => new { x.DistributionDispatchId, x.TenantId },
                        principalTable: "DistributionDispatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryStatusHistories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionDispatchItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistributionDispatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerOrderItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionDispatchItems", x => x.Id);
                    table.UniqueConstraint("AK_DistributionDispatchItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DistributionDispatchItems_Quantity", "[QuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_DistributionDispatchItems_CustomerOrderItems_CustomerOrderItemId_TenantId",
                        columns: x => new { x.CustomerOrderItemId, x.TenantId },
                        principalTable: "CustomerOrderItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatchItems_DistributionDispatches_DistributionDispatchId_TenantId",
                        columns: x => new { x.DistributionDispatchId, x.TenantId },
                        principalTable: "DistributionDispatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatchItems_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatchItems_MilkProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "MilkProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatchItems_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionDispatchItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryProofs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryConfirmationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LengthBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UploadedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RetainUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryProofs", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryProofs_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_DeliveryProofs_DeliveryConfirmations_DeliveryConfirmationId_TenantId",
                        columns: x => new { x.DeliveryConfirmationId, x.TenantId },
                        principalTable: "DeliveryConfirmations",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryProofs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReturnNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    DistributionDispatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryConfirmationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuarantineTankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkReturns", x => x.Id);
                    table.UniqueConstraint("AK_MilkReturns_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkReturns_DeliveryConfirmations_DeliveryConfirmationId_TenantId",
                        columns: x => new { x.DeliveryConfirmationId, x.TenantId },
                        principalTable: "DeliveryConfirmations",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReturns_DistributionDispatches_DistributionDispatchId_TenantId",
                        columns: x => new { x.DistributionDispatchId, x.TenantId },
                        principalTable: "DistributionDispatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReturns_MilkStorageTanks_QuarantineTankId_TenantId",
                        columns: x => new { x.QuarantineTankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReturns_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryConfirmationItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryConfirmationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveredQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ReturnedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryConfirmationItems", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryConfirmationItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DeliveryConfirmationItems_Quantities", "[DeliveredQuantityLitres] >= 0 AND [ReturnedQuantityLitres] >= 0 AND ([DeliveredQuantityLitres] + [ReturnedQuantityLitres]) > 0");
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmationItems_DeliveryConfirmations_DeliveryConfirmationId_TenantId",
                        columns: x => new { x.DeliveryConfirmationId, x.TenantId },
                        principalTable: "DeliveryConfirmations",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmationItems_DistributionDispatchItems_DispatchItemId_TenantId",
                        columns: x => new { x.DispatchItemId, x.TenantId },
                        principalTable: "DistributionDispatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryConfirmationItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionStockReservations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistributionDispatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReleasedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReleasedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReleaseReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionStockReservations", x => x.Id);
                    table.UniqueConstraint("AK_DistributionStockReservations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DistributionStockReservations_Quantity", "[QuantityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_DistributionStockReservations_DistributionDispatchItems_DispatchItemId_TenantId",
                        columns: x => new { x.DispatchItemId, x.TenantId },
                        principalTable: "DistributionDispatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionStockReservations_DistributionDispatches_DistributionDispatchId_TenantId",
                        columns: x => new { x.DistributionDispatchId, x.TenantId },
                        principalTable: "DistributionDispatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionStockReservations_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionStockReservations_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionStockReservations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkReturnItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QualityStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReleasedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    WastedQuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ApprovedDisposition = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DispositionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DispositionApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DispositionApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkReturnItems", x => x.Id);
                    table.UniqueConstraint("AK_MilkReturnItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkReturnItems_Quantity", "[QuantityLitres] > 0 AND [ReleasedQuantityLitres] >= 0 AND [WastedQuantityLitres] >= 0 AND [ReleasedQuantityLitres] + [WastedQuantityLitres] <= [QuantityLitres]");
                    table.ForeignKey(
                        name: "FK_MilkReturnItems_DistributionDispatchItems_DispatchItemId_TenantId",
                        columns: x => new { x.DispatchItemId, x.TenantId },
                        principalTable: "DistributionDispatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReturnItems_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReturnItems_MilkReturns_MilkReturnId_TenantId",
                        columns: x => new { x.MilkReturnId, x.TenantId },
                        principalTable: "MilkReturns",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkReturnItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerInvoiceItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryConfirmationItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitRate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxCodeSnapshot = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    TaxRatePercentSnapshot = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerInvoiceItems", x => x.Id);
                    table.UniqueConstraint("AK_CustomerInvoiceItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_CustomerInvoiceItems_Amounts", "[QuantityLitres] > 0 AND [UnitRate] >= 0 AND [DiscountAmount] >= 0 AND [TaxAmount] >= 0 AND [LineTotal] >= 0");
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceItems_CustomerInvoices_CustomerInvoiceId_TenantId",
                        columns: x => new { x.CustomerInvoiceId, x.TenantId },
                        principalTable: "CustomerInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceItems_DeliveryConfirmationItems_DeliveryConfirmationItemId_TenantId",
                        columns: x => new { x.DeliveryConfirmationItemId, x.TenantId },
                        principalTable: "DeliveryConfirmationItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceItems_MilkProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "MilkProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionWastages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WastageNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MilkReturnItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DispatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionWastages", x => x.Id);
                    table.UniqueConstraint("AK_DistributionWastages_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_DistributionWastages_Source", "([MilkReturnItemId] IS NULL AND [DispatchItemId] IS NOT NULL) OR ([MilkReturnItemId] IS NOT NULL AND [DispatchItemId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_DistributionWastages_DistributionDispatchItems_DispatchItemId_TenantId",
                        columns: x => new { x.DispatchItemId, x.TenantId },
                        principalTable: "DistributionDispatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionWastages_MilkBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "MilkBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionWastages_MilkReturnItems_MilkReturnItemId_TenantId",
                        columns: x => new { x.MilkReturnItemId, x.TenantId },
                        principalTable: "MilkReturnItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionWastages_MilkStorageTanks_TankId_TenantId",
                        columns: x => new { x.TankId, x.TenantId },
                        principalTable: "MilkStorageTanks",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionWastages_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnQualityInspections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkReturnItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkQualityStandardId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FatPercentage = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: true),
                    SNFPercentage = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: true),
                    TemperatureCelsius = table.Column<decimal>(type: "decimal(8,3)", precision: 8, scale: 3, nullable: true),
                    Density = table.Column<decimal>(type: "decimal(12,6)", precision: 12, scale: 6, nullable: true),
                    DensityUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Acidity = table.Column<decimal>(type: "decimal(12,6)", precision: 12, scale: 6, nullable: true),
                    AcidityUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    AcidityMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AssessmentStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TestMethod = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DecidedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnQualityInspections", x => x.Id);
                    table.UniqueConstraint("AK_ReturnQualityInspections_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ReturnQualityInspections_MilkQualityStandards_MilkQualityStandardId_TenantId",
                        columns: x => new { x.MilkQualityStandardId, x.TenantId },
                        principalTable: "MilkQualityStandards",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnQualityInspections_MilkReturnItems_MilkReturnItemId_TenantId",
                        columns: x => new { x.MilkReturnItemId, x.TenantId },
                        principalTable: "MilkReturnItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnQualityInspections_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerInvoiceItemTaxComponents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerInvoiceItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ComponentCodeSnapshot = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RatePercentSnapshot = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerInvoiceItemTaxComponents", x => x.Id);
                    table.UniqueConstraint("AK_CustomerInvoiceItemTaxComponents_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceItemTaxComponents_CustomerInvoiceItems_CustomerInvoiceItemId_TenantId",
                        columns: x => new { x.CustomerInvoiceItemId, x.TenantId },
                        principalTable: "CustomerInvoiceItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceItemTaxComponents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnQualityInspectionAssays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReturnQualityInspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Result = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnQualityInspectionAssays", x => x.Id);
                    table.UniqueConstraint("AK_ReturnQualityInspectionAssays_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ReturnQualityInspectionAssays_ReturnQualityInspections_ReturnQualityInspectionId_TenantId",
                        columns: x => new { x.ReturnQualityInspectionId, x.TenantId },
                        principalTable: "ReturnQualityInspections",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnQualityInspectionAssays_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditNotes_CustomerInvoiceId_TenantId",
                table: "CustomerCreditNotes",
                columns: new[] { "CustomerInvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditNotes_TenantId_CreditNoteNumber",
                table: "CustomerCreditNotes",
                columns: new[] { "TenantId", "CreditNoteNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditNotes_TenantId_IdempotencyKey",
                table: "CustomerCreditNotes",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditOverrides_CustomerId_TenantId",
                table: "CustomerCreditOverrides",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditOverrides_CustomerOrderId_TenantId",
                table: "CustomerCreditOverrides",
                columns: new[] { "CustomerOrderId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditOverrides_TenantId_CustomerOrderId",
                table: "CustomerCreditOverrides",
                columns: new[] { "TenantId", "CustomerOrderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceItems_CustomerInvoiceId_TenantId",
                table: "CustomerInvoiceItems",
                columns: new[] { "CustomerInvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceItems_DeliveryConfirmationItemId_TenantId",
                table: "CustomerInvoiceItems",
                columns: new[] { "DeliveryConfirmationItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceItems_ProductId_TenantId",
                table: "CustomerInvoiceItems",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceItems_TenantId_DeliveryConfirmationItemId",
                table: "CustomerInvoiceItems",
                columns: new[] { "TenantId", "DeliveryConfirmationItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceItemTaxComponents_CustomerInvoiceItemId_TenantId",
                table: "CustomerInvoiceItemTaxComponents",
                columns: new[] { "CustomerInvoiceItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceItemTaxComponents_TenantId_CustomerInvoiceItemId_ComponentCodeSnapshot",
                table: "CustomerInvoiceItemTaxComponents",
                columns: new[] { "TenantId", "CustomerInvoiceItemId", "ComponentCodeSnapshot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_CustomerId_TenantId",
                table: "CustomerInvoices",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_CustomerId_DueDate_Status",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "CustomerId", "DueDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_IdempotencyKey",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_InvoiceNumber",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderItems_CustomerOrderId_TenantId",
                table: "CustomerOrderItems",
                columns: new[] { "CustomerOrderId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderItems_ProductId_TenantId",
                table: "CustomerOrderItems",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderItems_SellingRateId_TenantId",
                table: "CustomerOrderItems",
                columns: new[] { "SellingRateId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderItems_TenantId",
                table: "CustomerOrderItems",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_CustomerId_TenantId",
                table: "CustomerOrders",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_DeliveryAddressId_TenantId",
                table: "CustomerOrders",
                columns: new[] { "DeliveryAddressId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_TenantId_DeliveryDate_Status",
                table: "CustomerOrders",
                columns: new[] { "TenantId", "DeliveryDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_TenantId_IdempotencyKey",
                table: "CustomerOrders",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_TenantId_OrderNumber",
                table: "CustomerOrders",
                columns: new[] { "TenantId", "OrderNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentAllocations_CustomerInvoiceId_TenantId",
                table: "CustomerPaymentAllocations",
                columns: new[] { "CustomerInvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentAllocations_CustomerPaymentId_TenantId",
                table: "CustomerPaymentAllocations",
                columns: new[] { "CustomerPaymentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentAllocations_TenantId",
                table: "CustomerPaymentAllocations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentReversalAllocations_CustomerInvoiceId_TenantId",
                table: "CustomerPaymentReversalAllocations",
                columns: new[] { "CustomerInvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentReversalAllocations_CustomerPaymentReversalId_TenantId",
                table: "CustomerPaymentReversalAllocations",
                columns: new[] { "CustomerPaymentReversalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentReversalAllocations_TenantId",
                table: "CustomerPaymentReversalAllocations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentReversals_CustomerPaymentId_TenantId",
                table: "CustomerPaymentReversals",
                columns: new[] { "CustomerPaymentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentReversals_TenantId_IdempotencyKey",
                table: "CustomerPaymentReversals",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CustomerId_TenantId",
                table: "CustomerPayments",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_TenantId_IdempotencyKey",
                table: "CustomerPayments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_TenantId_PaymentNumber",
                table: "CustomerPayments",
                columns: new[] { "TenantId", "PaymentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReceivableLedger_CustomerId_TenantId",
                table: "CustomerReceivableLedger",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReceivableLedger_CustomerInvoiceId_TenantId",
                table: "CustomerReceivableLedger",
                columns: new[] { "CustomerInvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReceivableLedger_TenantId_CustomerId_BusinessDate",
                table: "CustomerReceivableLedger",
                columns: new[] { "TenantId", "CustomerId", "BusinessDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReceivableLedger_TenantId_IdempotencyKey",
                table: "CustomerReceivableLedger",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSellingRates_CustomerId_TenantId",
                table: "CustomerSellingRates",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSellingRates_ProductId_TenantId",
                table: "CustomerSellingRates",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSellingRates_TenantId_ProductId_CustomerId_Status_EffectiveFrom",
                table: "CustomerSellingRates",
                columns: new[] { "TenantId", "ProductId", "CustomerId", "Status", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmationItems_DeliveryConfirmationId_TenantId",
                table: "DeliveryConfirmationItems",
                columns: new[] { "DeliveryConfirmationId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmationItems_DispatchItemId_TenantId",
                table: "DeliveryConfirmationItems",
                columns: new[] { "DispatchItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmationItems_TenantId_DeliveryConfirmationId_DispatchItemId",
                table: "DeliveryConfirmationItems",
                columns: new[] { "TenantId", "DeliveryConfirmationId", "DispatchItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmations_AddressId_TenantId",
                table: "DeliveryConfirmations",
                columns: new[] { "AddressId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmations_CustomerId_TenantId",
                table: "DeliveryConfirmations",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmations_DistributionDispatchId_TenantId",
                table: "DeliveryConfirmations",
                columns: new[] { "DistributionDispatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmations_TenantId_DistributionDispatchId_ConfirmedAtUtc",
                table: "DeliveryConfirmations",
                columns: new[] { "TenantId", "DistributionDispatchId", "ConfirmedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryConfirmations_TenantId_IdempotencyKey",
                table: "DeliveryConfirmations",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_DeliveryConfirmationId_TenantId",
                table: "DeliveryProofs",
                columns: new[] { "DeliveryConfirmationId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_TenantId",
                table: "DeliveryProofs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteAssignments_DeliveryRouteId_TenantId",
                table: "DeliveryRouteAssignments",
                columns: new[] { "DeliveryRouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteAssignments_DriverWorkerId_TenantId",
                table: "DeliveryRouteAssignments",
                columns: new[] { "DriverWorkerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteAssignments_TenantId_DeliveryRouteId_BusinessDate_IsActive",
                table: "DeliveryRouteAssignments",
                columns: new[] { "TenantId", "DeliveryRouteId", "BusinessDate", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteAssignments_VehicleProfileId_TenantId",
                table: "DeliveryRouteAssignments",
                columns: new[] { "VehicleProfileId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRoutes_CentreId_TenantId",
                table: "DeliveryRoutes",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRoutes_TenantId_RouteCode",
                table: "DeliveryRoutes",
                columns: new[] { "TenantId", "RouteCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteStops_AddressId_TenantId",
                table: "DeliveryRouteStops",
                columns: new[] { "AddressId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteStops_CustomerId_TenantId",
                table: "DeliveryRouteStops",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteStops_DeliveryRouteId_TenantId",
                table: "DeliveryRouteStops",
                columns: new[] { "DeliveryRouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRouteStops_TenantId_DeliveryRouteId_Sequence",
                table: "DeliveryRouteStops",
                columns: new[] { "TenantId", "DeliveryRouteId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryStatusHistories_DistributionDispatchId_TenantId",
                table: "DeliveryStatusHistories",
                columns: new[] { "DistributionDispatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryStatusHistories_TenantId",
                table: "DeliveryStatusHistories",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionCustomerAddresses_CustomerId_TenantId",
                table: "DistributionCustomerAddresses",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionCustomerAddresses_TenantId_CustomerId_IsDefault",
                table: "DistributionCustomerAddresses",
                columns: new[] { "TenantId", "CustomerId", "IsDefault" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionCustomers_TenantId_CustomerCode",
                table: "DistributionCustomers",
                columns: new[] { "TenantId", "CustomerCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionCustomers_TenantId_IsActive_CustomerName",
                table: "DistributionCustomers",
                columns: new[] { "TenantId", "IsActive", "CustomerName" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatches_CentreId_TenantId",
                table: "DistributionDispatches",
                columns: new[] { "CentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatches_DeliveryRouteId_TenantId",
                table: "DistributionDispatches",
                columns: new[] { "DeliveryRouteId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatches_RouteAssignmentId_TenantId",
                table: "DistributionDispatches",
                columns: new[] { "RouteAssignmentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatches_TenantId_DispatchNumber",
                table: "DistributionDispatches",
                columns: new[] { "TenantId", "DispatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatches_TenantId_IdempotencyKey",
                table: "DistributionDispatches",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatchItems_BatchId_TenantId",
                table: "DistributionDispatchItems",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatchItems_CustomerOrderItemId_TenantId",
                table: "DistributionDispatchItems",
                columns: new[] { "CustomerOrderItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatchItems_DistributionDispatchId_TenantId",
                table: "DistributionDispatchItems",
                columns: new[] { "DistributionDispatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatchItems_ProductId_TenantId",
                table: "DistributionDispatchItems",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatchItems_TankId_TenantId",
                table: "DistributionDispatchItems",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionDispatchItems_TenantId_CustomerOrderItemId_DistributionDispatchId",
                table: "DistributionDispatchItems",
                columns: new[] { "TenantId", "CustomerOrderItemId", "DistributionDispatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionStockReservations_BatchId_TenantId",
                table: "DistributionStockReservations",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionStockReservations_DispatchItemId_TenantId",
                table: "DistributionStockReservations",
                columns: new[] { "DispatchItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionStockReservations_DistributionDispatchId_TenantId",
                table: "DistributionStockReservations",
                columns: new[] { "DistributionDispatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionStockReservations_TankId_TenantId",
                table: "DistributionStockReservations",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionStockReservations_TenantId_DispatchItemId_Status",
                table: "DistributionStockReservations",
                columns: new[] { "TenantId", "DispatchItemId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionStockReservations_TenantId_TankId_BatchId_Status_ExpiresAtUtc",
                table: "DistributionStockReservations",
                columns: new[] { "TenantId", "TankId", "BatchId", "Status", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionTaxRuleComponents_DistributionTaxRuleId_TenantId",
                table: "DistributionTaxRuleComponents",
                columns: new[] { "DistributionTaxRuleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionTaxRuleComponents_TenantId_DistributionTaxRuleId_ComponentCode",
                table: "DistributionTaxRuleComponents",
                columns: new[] { "TenantId", "DistributionTaxRuleId", "ComponentCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionTaxRules_ProductId_TenantId",
                table: "DistributionTaxRules",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionTaxRules_TenantId_ProductId_Status_EffectiveFrom",
                table: "DistributionTaxRules",
                columns: new[] { "TenantId", "ProductId", "Status", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionVehicleProfiles_ExpenseVehicleId_TenantId",
                table: "DistributionVehicleProfiles",
                columns: new[] { "ExpenseVehicleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionVehicleProfiles_TenantId_ExpenseVehicleId",
                table: "DistributionVehicleProfiles",
                columns: new[] { "TenantId", "ExpenseVehicleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionWastages_BatchId_TenantId",
                table: "DistributionWastages",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionWastages_DispatchItemId_TenantId",
                table: "DistributionWastages",
                columns: new[] { "DispatchItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionWastages_MilkReturnItemId_TenantId",
                table: "DistributionWastages",
                columns: new[] { "MilkReturnItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionWastages_TankId_TenantId",
                table: "DistributionWastages",
                columns: new[] { "TankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionWastages_TenantId_IdempotencyKey",
                table: "DistributionWastages",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionWastages_TenantId_WastageNumber",
                table: "DistributionWastages",
                columns: new[] { "TenantId", "WastageNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkProducts_TenantId_IsActive_ProductName",
                table: "MilkProducts",
                columns: new[] { "TenantId", "IsActive", "ProductName" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkProducts_TenantId_ProductCode",
                table: "MilkProducts",
                columns: new[] { "TenantId", "ProductCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturnItems_BatchId_TenantId",
                table: "MilkReturnItems",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturnItems_DispatchItemId_TenantId",
                table: "MilkReturnItems",
                columns: new[] { "DispatchItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturnItems_MilkReturnId_TenantId",
                table: "MilkReturnItems",
                columns: new[] { "MilkReturnId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturnItems_TenantId",
                table: "MilkReturnItems",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturns_DeliveryConfirmationId_TenantId",
                table: "MilkReturns",
                columns: new[] { "DeliveryConfirmationId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturns_DistributionDispatchId_TenantId",
                table: "MilkReturns",
                columns: new[] { "DistributionDispatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturns_QuarantineTankId_TenantId",
                table: "MilkReturns",
                columns: new[] { "QuarantineTankId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturns_TenantId_IdempotencyKey",
                table: "MilkReturns",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkReturns_TenantId_ReturnNumber",
                table: "MilkReturns",
                columns: new[] { "TenantId", "ReturnNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCustomerOrderItems_ProductId_TenantId",
                table: "RecurringCustomerOrderItems",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCustomerOrderItems_RecurringCustomerOrderId_TenantId",
                table: "RecurringCustomerOrderItems",
                columns: new[] { "RecurringCustomerOrderId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCustomerOrderItems_TenantId",
                table: "RecurringCustomerOrderItems",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCustomerOrders_CustomerId_TenantId",
                table: "RecurringCustomerOrders",
                columns: new[] { "CustomerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCustomerOrders_DeliveryAddressId_TenantId",
                table: "RecurringCustomerOrders",
                columns: new[] { "DeliveryAddressId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCustomerOrders_TenantId_ScheduleCode",
                table: "RecurringCustomerOrders",
                columns: new[] { "TenantId", "ScheduleCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringOrderGenerations_CustomerOrderId_TenantId",
                table: "RecurringOrderGenerations",
                columns: new[] { "CustomerOrderId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringOrderGenerations_RecurringCustomerOrderId_TenantId",
                table: "RecurringOrderGenerations",
                columns: new[] { "RecurringCustomerOrderId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringOrderGenerations_TenantId_RecurringCustomerOrderId_BusinessDate",
                table: "RecurringOrderGenerations",
                columns: new[] { "TenantId", "RecurringCustomerOrderId", "BusinessDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnQualityInspectionAssays_ReturnQualityInspectionId_TenantId",
                table: "ReturnQualityInspectionAssays",
                columns: new[] { "ReturnQualityInspectionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnQualityInspectionAssays_TenantId_ReturnQualityInspectionId_TestType",
                table: "ReturnQualityInspectionAssays",
                columns: new[] { "TenantId", "ReturnQualityInspectionId", "TestType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnQualityInspections_MilkQualityStandardId_TenantId",
                table: "ReturnQualityInspections",
                columns: new[] { "MilkQualityStandardId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnQualityInspections_MilkReturnItemId_TenantId",
                table: "ReturnQualityInspections",
                columns: new[] { "MilkReturnItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnQualityInspections_TenantId",
                table: "ReturnQualityInspections",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SellingRateApprovalHistories_CustomerSellingRateId_TenantId",
                table: "SellingRateApprovalHistories",
                columns: new[] { "CustomerSellingRateId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SellingRateApprovalHistories_TenantId_CustomerSellingRateId_RecordedAtUtc",
                table: "SellingRateApprovalHistories",
                columns: new[] { "TenantId", "CustomerSellingRateId", "RecordedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerCreditNotes");

            migrationBuilder.DropTable(
                name: "CustomerCreditOverrides");

            migrationBuilder.DropTable(
                name: "CustomerInvoiceItemTaxComponents");

            migrationBuilder.DropTable(
                name: "CustomerPaymentAllocations");

            migrationBuilder.DropTable(
                name: "CustomerPaymentReversalAllocations");

            migrationBuilder.DropTable(
                name: "CustomerReceivableLedger");

            migrationBuilder.DropTable(
                name: "DeliveryProofs");

            migrationBuilder.DropTable(
                name: "DeliveryRouteStops");

            migrationBuilder.DropTable(
                name: "DeliveryStatusHistories");

            migrationBuilder.DropTable(
                name: "DistributionStockReservations");

            migrationBuilder.DropTable(
                name: "DistributionTaxRuleComponents");

            migrationBuilder.DropTable(
                name: "DistributionWastages");

            migrationBuilder.DropTable(
                name: "RecurringCustomerOrderItems");

            migrationBuilder.DropTable(
                name: "RecurringOrderGenerations");

            migrationBuilder.DropTable(
                name: "ReturnQualityInspectionAssays");

            migrationBuilder.DropTable(
                name: "SellingRateApprovalHistories");

            migrationBuilder.DropTable(
                name: "TenantDistributionSettings");

            migrationBuilder.DropTable(
                name: "CustomerInvoiceItems");

            migrationBuilder.DropTable(
                name: "CustomerPaymentReversals");

            migrationBuilder.DropTable(
                name: "DistributionTaxRules");

            migrationBuilder.DropTable(
                name: "RecurringCustomerOrders");

            migrationBuilder.DropTable(
                name: "ReturnQualityInspections");

            migrationBuilder.DropTable(
                name: "CustomerInvoices");

            migrationBuilder.DropTable(
                name: "DeliveryConfirmationItems");

            migrationBuilder.DropTable(
                name: "CustomerPayments");

            migrationBuilder.DropTable(
                name: "MilkReturnItems");

            migrationBuilder.DropTable(
                name: "DistributionDispatchItems");

            migrationBuilder.DropTable(
                name: "MilkReturns");

            migrationBuilder.DropTable(
                name: "CustomerOrderItems");

            migrationBuilder.DropTable(
                name: "DeliveryConfirmations");

            migrationBuilder.DropTable(
                name: "CustomerOrders");

            migrationBuilder.DropTable(
                name: "CustomerSellingRates");

            migrationBuilder.DropTable(
                name: "DistributionDispatches");

            migrationBuilder.DropTable(
                name: "DistributionCustomerAddresses");

            migrationBuilder.DropTable(
                name: "MilkProducts");

            migrationBuilder.DropTable(
                name: "DeliveryRouteAssignments");

            migrationBuilder.DropTable(
                name: "DistributionCustomers");

            migrationBuilder.DropTable(
                name: "DeliveryRoutes");

            migrationBuilder.DropTable(
                name: "DistributionVehicleProfiles");

            migrationBuilder.DropColumn(
                name: "IsQuarantineOnly",
                table: "MilkStorageTanks");
        }
    }
}
