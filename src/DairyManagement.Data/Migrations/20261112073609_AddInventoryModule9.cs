using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryModule9 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "FarmerCreditRecoveryAmount",
                table: "FarmerSettlements",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "FarmerCreditRecoveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerSettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecoveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReversalOfRecoveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerCreditRecoveries", x => x.Id);
                    table.UniqueConstraint("AK_FarmerCreditRecoveries_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveries_FarmerSettlements_FarmerSettlementId_TenantId_FarmerId",
                        columns: x => new { x.FarmerSettlementId, x.TenantId, x.FarmerId },
                        principalTable: "FarmerSettlements",
                        principalColumns: new[] { "Id", "TenantId", "FarmerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveries_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsMedicine = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryCategories", x => x.Id);
                    table.UniqueConstraint("AK_InventoryCategories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventoryCategories_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryCategories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventorySales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SaleDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AmountPaid = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventorySales", x => x.Id);
                    table.UniqueConstraint("AK_InventorySales_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventorySales_Amounts", "CAST([Subtotal] AS DECIMAL(18,2)) >= 0 AND CAST([DiscountAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TaxAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TotalAmount] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) >= 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) + CAST([CreditAmount] AS DECIMAL(18,2)) = CAST([TotalAmount] AS DECIMAL(18,2))");
                    table.ForeignKey(
                        name: "FK_InventorySales_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySales_AspNetUsers_PostedBy_TenantId",
                        columns: x => new { x.PostedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySales_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySales_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventorySuppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TaxRegistrationNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventorySuppliers", x => x.Id);
                    table.UniqueConstraint("AK_InventorySuppliers_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventorySuppliers_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySuppliers_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryProducts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    BaseUnit = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PurchasePricePerBaseUnit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    SellingPricePerBaseUnit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxRatePercent = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    TracksBatch = table.Column<bool>(type: "bit", nullable: false),
                    TracksExpiry = table.Column<bool>(type: "bit", nullable: false),
                    MinimumStockBaseUnits = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryProducts", x => x.Id);
                    table.UniqueConstraint("AK_InventoryProducts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventoryProducts_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryProducts_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryProducts_InventoryCategories_CategoryId_TenantId",
                        columns: x => new { x.CategoryId, x.TenantId },
                        principalTable: "InventoryCategories",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryProducts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerCreditTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceSaleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    DebitAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransactionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReversalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerCreditTransactions", x => x.Id);
                    table.UniqueConstraint("AK_FarmerCreditTransactions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_FarmerCreditTransactions_OneSide", "CAST([DebitAmount] AS DECIMAL(18,2)) >= 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) >= 0 AND ((CAST([DebitAmount] AS DECIMAL(18,2)) > 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) = 0) OR (CAST([CreditAmount] AS DECIMAL(18,2)) > 0 AND CAST([DebitAmount] AS DECIMAL(18,2)) = 0))");
                    table.ForeignKey(
                        name: "FK_FarmerCreditTransactions_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerCreditTransactions_InventorySales_InvoiceSaleId_TenantId",
                        columns: x => new { x.InvoiceSaleId, x.TenantId },
                        principalTable: "InventorySales",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerCreditTransactions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventorySalesReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReturnNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Disposition = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TotalCredit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventorySalesReturns", x => x.Id);
                    table.UniqueConstraint("AK_InventorySalesReturns_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventorySalesReturns_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySalesReturns_InventorySales_SaleId_TenantId",
                        columns: x => new { x.SaleId, x.TenantId },
                        principalTable: "InventorySales",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySalesReturns_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryPurchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PurchaseDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AmountPaid = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PostedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryPurchases", x => x.Id);
                    table.UniqueConstraint("AK_InventoryPurchases_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventoryPurchases_Amounts", "CAST([Subtotal] AS DECIMAL(18,2)) >= 0 AND CAST([TaxAmount] AS DECIMAL(18,2)) >= 0 AND CAST([DiscountAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TotalAmount] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) <= CAST([TotalAmount] AS DECIMAL(18,2))");
                    table.ForeignKey(
                        name: "FK_InventoryPurchases_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchases_AspNetUsers_PostedBy_TenantId",
                        columns: x => new { x.PostedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchases_InventorySuppliers_SupplierId_TenantId",
                        columns: x => new { x.SupplierId, x.TenantId },
                        principalTable: "InventorySuppliers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchases_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ManufacturingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsQuarantined = table.Column<bool>(type: "bit", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryBatches", x => x.Id);
                    table.UniqueConstraint("AK_InventoryBatches_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventoryBatches_InventoryProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "InventoryProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryBatches_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryProductUnits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    UnitName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    BaseUnitsPerUnit = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryProductUnits", x => x.Id);
                    table.UniqueConstraint("AK_InventoryProductUnits_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventoryProductUnits_InventoryProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "InventoryProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InventoryProductUnits_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryStockBalances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityBaseUnits = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    InventoryValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AverageCostPerBaseUnit = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryStockBalances", x => x.Id);
                    table.UniqueConstraint("AK_InventoryStockBalances_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventoryStockBalances_NonNegative", "CAST([QuantityBaseUnits] AS DECIMAL(18,3)) >= 0 AND CAST([InventoryValue] AS DECIMAL(18,2)) >= 0 AND CAST([AverageCostPerBaseUnit] AS DECIMAL(18,6)) >= 0");
                    table.ForeignKey(
                        name: "FK_InventoryStockBalances_InventoryProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "InventoryProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryStockBalances_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FarmerCreditRecoveryAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecoveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceSaleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FarmerCreditTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FarmerCreditRecoveryAllocations", x => x.Id);
                    table.UniqueConstraint("AK_FarmerCreditRecoveryAllocations_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveryAllocations_FarmerCreditRecoveries_RecoveryId_TenantId",
                        columns: x => new { x.RecoveryId, x.TenantId },
                        principalTable: "FarmerCreditRecoveries",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveryAllocations_FarmerCreditTransactions_FarmerCreditTransactionId_TenantId",
                        columns: x => new { x.FarmerCreditTransactionId, x.TenantId },
                        principalTable: "FarmerCreditTransactions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveryAllocations_InventorySales_InvoiceSaleId_TenantId",
                        columns: x => new { x.InvoiceSaleId, x.TenantId },
                        principalTable: "InventorySales",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FarmerCreditRecoveryAllocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryPurchaseReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReturnNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryPurchaseReturns", x => x.Id);
                    table.UniqueConstraint("AK_InventoryPurchaseReturns_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturns_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturns_InventoryPurchases_PurchaseId_TenantId",
                        columns: x => new { x.PurchaseId, x.TenantId },
                        principalTable: "InventoryPurchases",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturns_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryPurchaseLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRatePercent = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetCostExcludingTax = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ManufacturingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryPurchaseLines", x => x.Id);
                    table.UniqueConstraint("AK_InventoryPurchaseLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventoryPurchaseLines_Quantity", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([UnitCost] AS DECIMAL(18,4)) >= 0 AND CAST([NetCostExcludingTax] AS DECIMAL(18,2)) >= 0");
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseLines_InventoryBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "InventoryBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseLines_InventoryProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "InventoryProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseLines_InventoryPurchases_PurchaseId_TenantId",
                        columns: x => new { x.PurchaseId, x.TenantId },
                        principalTable: "InventoryPurchases",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventorySaleLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRatePercent = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CostAtSale = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventorySaleLines", x => x.Id);
                    table.UniqueConstraint("AK_InventorySaleLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventorySaleLines_Quantity", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([UnitPrice] AS DECIMAL(18,4)) >= 0 AND CAST([LineTotal] AS DECIMAL(18,2)) >= 0");
                    table.ForeignKey(
                        name: "FK_InventorySaleLines_InventoryBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "InventoryBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySaleLines_InventoryProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "InventoryProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySaleLines_InventorySales_SaleId_TenantId",
                        columns: x => new { x.SaleId, x.TenantId },
                        principalTable: "InventorySales",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InventorySaleLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryStockMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    QuantityInBaseUnits = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QuantityOutBaseUnits = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    ExtendedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReversalOfMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryStockMovements", x => x.Id);
                    table.UniqueConstraint("AK_InventoryStockMovements_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventoryStockMovements_Direction", "CAST([QuantityInBaseUnits] AS DECIMAL(18,3)) >= 0 AND CAST([QuantityOutBaseUnits] AS DECIMAL(18,3)) >= 0 AND ((CAST([QuantityInBaseUnits] AS DECIMAL(18,3)) > 0 AND CAST([QuantityOutBaseUnits] AS DECIMAL(18,3)) = 0) OR (CAST([QuantityOutBaseUnits] AS DECIMAL(18,3)) > 0 AND CAST([QuantityInBaseUnits] AS DECIMAL(18,3)) = 0))");
                    table.ForeignKey(
                        name: "FK_InventoryStockMovements_InventoryBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "InventoryBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryStockMovements_InventoryProducts_ProductId_TenantId",
                        columns: x => new { x.ProductId, x.TenantId },
                        principalTable: "InventoryProducts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryStockMovements_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryPurchaseReturnLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryPurchaseReturnLines", x => x.Id);
                    table.UniqueConstraint("AK_InventoryPurchaseReturnLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventoryPurchaseReturnLines_Amounts", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([Amount] AS DECIMAL(18,2)) >= 0");
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturnLines_InventoryBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "InventoryBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturnLines_InventoryPurchaseLines_PurchaseLineId_TenantId",
                        columns: x => new { x.PurchaseLineId, x.TenantId },
                        principalTable: "InventoryPurchaseLines",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturnLines_InventoryPurchaseReturns_PurchaseReturnId_TenantId",
                        columns: x => new { x.PurchaseReturnId, x.TenantId },
                        principalTable: "InventoryPurchaseReturns",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InventoryPurchaseReturnLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventorySalesReturnLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaleLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventorySalesReturnLines", x => x.Id);
                    table.UniqueConstraint("AK_InventorySalesReturnLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_InventorySalesReturnLines_Amounts", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) >= 0");
                    table.ForeignKey(
                        name: "FK_InventorySalesReturnLines_InventorySaleLines_SaleLineId_TenantId",
                        columns: x => new { x.SaleLineId, x.TenantId },
                        principalTable: "InventorySaleLines",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventorySalesReturnLines_InventorySalesReturns_ReturnId_TenantId",
                        columns: x => new { x.ReturnId, x.TenantId },
                        principalTable: "InventorySalesReturns",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InventorySalesReturnLines_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_FarmerSettlements_FarmerCreditRecovery",
                table: "FarmerSettlements",
                sql: "[FarmerCreditRecoveryAmount] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveries_FarmerId_TenantId",
                table: "FarmerCreditRecoveries",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveries_FarmerSettlementId_TenantId_FarmerId",
                table: "FarmerCreditRecoveries",
                columns: new[] { "FarmerSettlementId", "TenantId", "FarmerId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveries_TenantId_FarmerSettlementId",
                table: "FarmerCreditRecoveries",
                columns: new[] { "TenantId", "FarmerSettlementId" },
                unique: true,
                filter: "[FarmerSettlementId] IS NOT NULL AND [Type] = 'SettlementRecovery'");

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveries_TenantId_IdempotencyKey",
                table: "FarmerCreditRecoveries",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveryAllocations_FarmerCreditTransactionId_TenantId",
                table: "FarmerCreditRecoveryAllocations",
                columns: new[] { "FarmerCreditTransactionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveryAllocations_InvoiceSaleId_TenantId",
                table: "FarmerCreditRecoveryAllocations",
                columns: new[] { "InvoiceSaleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveryAllocations_RecoveryId_TenantId",
                table: "FarmerCreditRecoveryAllocations",
                columns: new[] { "RecoveryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditRecoveryAllocations_TenantId_RecoveryId_InvoiceSaleId",
                table: "FarmerCreditRecoveryAllocations",
                columns: new[] { "TenantId", "RecoveryId", "InvoiceSaleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditTransactions_FarmerId_TenantId",
                table: "FarmerCreditTransactions",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditTransactions_InvoiceSaleId_TenantId",
                table: "FarmerCreditTransactions",
                columns: new[] { "InvoiceSaleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditTransactions_TenantId_FarmerId_InvoiceSaleId_TransactionDate",
                table: "FarmerCreditTransactions",
                columns: new[] { "TenantId", "FarmerId", "InvoiceSaleId", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FarmerCreditTransactions_TenantId_IdempotencyKey",
                table: "FarmerCreditTransactions",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryBatches_ProductId_TenantId",
                table: "InventoryBatches",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryBatches_TenantId_ProductId_BatchNumber",
                table: "InventoryBatches",
                columns: new[] { "TenantId", "ProductId", "BatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCategories_CreatedBy_TenantId",
                table: "InventoryCategories",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCategories_TenantId_Name",
                table: "InventoryCategories",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProducts_CategoryId_TenantId",
                table: "InventoryProducts",
                columns: new[] { "CategoryId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProducts_CreatedBy_TenantId",
                table: "InventoryProducts",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProducts_TenantId_ProductCode",
                table: "InventoryProducts",
                columns: new[] { "TenantId", "ProductCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProducts_UpdatedBy_TenantId",
                table: "InventoryProducts",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductUnits_ProductId_TenantId",
                table: "InventoryProductUnits",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductUnits_TenantId_ProductId_UnitCode",
                table: "InventoryProductUnits",
                columns: new[] { "TenantId", "ProductId", "UnitCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseLines_BatchId_TenantId",
                table: "InventoryPurchaseLines",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseLines_ProductId_TenantId",
                table: "InventoryPurchaseLines",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseLines_PurchaseId_TenantId",
                table: "InventoryPurchaseLines",
                columns: new[] { "PurchaseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseLines_TenantId",
                table: "InventoryPurchaseLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturnLines_BatchId_TenantId",
                table: "InventoryPurchaseReturnLines",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturnLines_PurchaseLineId_TenantId",
                table: "InventoryPurchaseReturnLines",
                columns: new[] { "PurchaseLineId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturnLines_PurchaseReturnId_TenantId",
                table: "InventoryPurchaseReturnLines",
                columns: new[] { "PurchaseReturnId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturnLines_TenantId",
                table: "InventoryPurchaseReturnLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturns_CreatedBy_TenantId",
                table: "InventoryPurchaseReturns",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturns_PurchaseId_TenantId",
                table: "InventoryPurchaseReturns",
                columns: new[] { "PurchaseId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturns_TenantId_IdempotencyKey",
                table: "InventoryPurchaseReturns",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchaseReturns_TenantId_ReturnNumber",
                table: "InventoryPurchaseReturns",
                columns: new[] { "TenantId", "ReturnNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchases_CreatedBy_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchases_PostedBy_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "PostedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchases_SupplierId_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "SupplierId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchases_TenantId_IdempotencyKey",
                table: "InventoryPurchases",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryPurchases_TenantId_InvoiceNumber",
                table: "InventoryPurchases",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventorySaleLines_BatchId_TenantId",
                table: "InventorySaleLines",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySaleLines_ProductId_TenantId",
                table: "InventorySaleLines",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySaleLines_SaleId_TenantId",
                table: "InventorySaleLines",
                columns: new[] { "SaleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySaleLines_TenantId",
                table: "InventorySaleLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventorySales_CreatedBy_TenantId",
                table: "InventorySales",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySales_FarmerId_TenantId",
                table: "InventorySales",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySales_PostedBy_TenantId",
                table: "InventorySales",
                columns: new[] { "PostedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySales_TenantId_IdempotencyKey",
                table: "InventorySales",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventorySales_TenantId_InvoiceNumber",
                table: "InventorySales",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturnLines_ReturnId_TenantId",
                table: "InventorySalesReturnLines",
                columns: new[] { "ReturnId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturnLines_SaleLineId_TenantId",
                table: "InventorySalesReturnLines",
                columns: new[] { "SaleLineId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturnLines_TenantId",
                table: "InventorySalesReturnLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturns_CreatedBy_TenantId",
                table: "InventorySalesReturns",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturns_SaleId_TenantId",
                table: "InventorySalesReturns",
                columns: new[] { "SaleId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturns_TenantId_IdempotencyKey",
                table: "InventorySalesReturns",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventorySalesReturns_TenantId_ReturnNumber",
                table: "InventorySalesReturns",
                columns: new[] { "TenantId", "ReturnNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockBalances_ProductId_TenantId",
                table: "InventoryStockBalances",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockBalances_TenantId_ProductId",
                table: "InventoryStockBalances",
                columns: new[] { "TenantId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockMovements_BatchId_TenantId",
                table: "InventoryStockMovements",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockMovements_ProductId_TenantId",
                table: "InventoryStockMovements",
                columns: new[] { "ProductId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockMovements_TenantId_IdempotencyKey",
                table: "InventoryStockMovements",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockMovements_TenantId_ProductId_OccurredAtUtc",
                table: "InventoryStockMovements",
                columns: new[] { "TenantId", "ProductId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockMovements_TenantId_SourceType_SourceId_SourceLineId",
                table: "InventoryStockMovements",
                columns: new[] { "TenantId", "SourceType", "SourceId", "SourceLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySuppliers_CreatedBy_TenantId",
                table: "InventorySuppliers",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventorySuppliers_TenantId_SupplierCode",
                table: "InventorySuppliers",
                columns: new[] { "TenantId", "SupplierCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FarmerCreditRecoveryAllocations");

            migrationBuilder.DropTable(
                name: "InventoryProductUnits");

            migrationBuilder.DropTable(
                name: "InventoryPurchaseReturnLines");

            migrationBuilder.DropTable(
                name: "InventorySalesReturnLines");

            migrationBuilder.DropTable(
                name: "InventoryStockBalances");

            migrationBuilder.DropTable(
                name: "InventoryStockMovements");

            migrationBuilder.DropTable(
                name: "FarmerCreditRecoveries");

            migrationBuilder.DropTable(
                name: "FarmerCreditTransactions");

            migrationBuilder.DropTable(
                name: "InventoryPurchaseLines");

            migrationBuilder.DropTable(
                name: "InventoryPurchaseReturns");

            migrationBuilder.DropTable(
                name: "InventorySaleLines");

            migrationBuilder.DropTable(
                name: "InventorySalesReturns");

            migrationBuilder.DropTable(
                name: "InventoryPurchases");

            migrationBuilder.DropTable(
                name: "InventoryBatches");

            migrationBuilder.DropTable(
                name: "InventorySales");

            migrationBuilder.DropTable(
                name: "InventorySuppliers");

            migrationBuilder.DropTable(
                name: "InventoryProducts");

            migrationBuilder.DropTable(
                name: "InventoryCategories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FarmerSettlements_FarmerCreditRecovery",
                table: "FarmerSettlements");

            migrationBuilder.DropColumn(
                name: "FarmerCreditRecoveryAmount",
                table: "FarmerSettlements");
        }
    }
}
