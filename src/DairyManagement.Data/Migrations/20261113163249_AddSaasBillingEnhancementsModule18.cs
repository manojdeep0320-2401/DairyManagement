using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSaasBillingEnhancementsModule18 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LineType",
                table: "SubscriptionInvoiceLines",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Plan");

            migrationBuilder.CreateTable(
                name: "SubscriptionAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppliedInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AppliedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionAdjustments", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionAdjustments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionAdjustments_SubscriptionInvoices_AppliedInvoiceId_TenantId",
                        columns: x => new { x.AppliedInvoiceId, x.TenantId },
                        principalTable: "SubscriptionInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionAdjustments_TenantSubscriptions_SubscriptionId_TenantId",
                        columns: x => new { x.SubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustments_AppliedInvoiceId_TenantId",
                table: "SubscriptionAdjustments",
                columns: new[] { "AppliedInvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustments_SubscriptionId_TenantId",
                table: "SubscriptionAdjustments",
                columns: new[] { "SubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustments_TenantId_IdempotencyKey",
                table: "SubscriptionAdjustments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustments_TenantId_State_RequestedAtUtc",
                table: "SubscriptionAdjustments",
                columns: new[] { "TenantId", "State", "RequestedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubscriptionAdjustments");

            migrationBuilder.DropColumn(
                name: "LineType",
                table: "SubscriptionInvoiceLines");
        }
    }
}
