using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMilkAdulterationAssayTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MilkAdulterationTests_MilkQualityTestAttemptId_TenantId",
                table: "MilkAdulterationTests");

            migrationBuilder.DropIndex(
                name: "UX_MilkAdulterationTests_Tenant_TestAttempt",
                table: "MilkAdulterationTests");

            migrationBuilder.AddColumn<string>(
                name: "EvidenceReference",
                table: "MilkAdulterationTests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IdempotencyKey",
                table: "MilkAdulterationTests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "MilkAdulterationTests",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TestType",
                table: "MilkAdulterationTests",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.Sql("UPDATE [MilkAdulterationTests] SET [IdempotencyKey] = NEWID(), [TestType] = N'Other' WHERE [IdempotencyKey] IS NULL OR [TestType] IS NULL;");

            migrationBuilder.AlterColumn<Guid>(
                name: "IdempotencyKey",
                table: "MilkAdulterationTests",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "TestType",
                table: "MilkAdulterationTests",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkAdulterationTests_MilkQualityTestAttemptId_TenantId",
                table: "MilkAdulterationTests",
                columns: new[] { "MilkQualityTestAttemptId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkAdulterationTests_Tenant_Attempt_Type",
                table: "MilkAdulterationTests",
                columns: new[] { "TenantId", "MilkQualityTestAttemptId", "TestType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkAdulterationTests_Tenant_Idempotency",
                table: "MilkAdulterationTests",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MilkAdulterationTests_MilkQualityTestAttemptId_TenantId",
                table: "MilkAdulterationTests");

            migrationBuilder.DropIndex(
                name: "UX_MilkAdulterationTests_Tenant_Attempt_Type",
                table: "MilkAdulterationTests");

            migrationBuilder.DropIndex(
                name: "UX_MilkAdulterationTests_Tenant_Idempotency",
                table: "MilkAdulterationTests");

            migrationBuilder.DropColumn(
                name: "EvidenceReference",
                table: "MilkAdulterationTests");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "MilkAdulterationTests");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "MilkAdulterationTests");

            migrationBuilder.DropColumn(
                name: "TestType",
                table: "MilkAdulterationTests");

            migrationBuilder.CreateIndex(
                name: "IX_MilkAdulterationTests_MilkQualityTestAttemptId_TenantId",
                table: "MilkAdulterationTests",
                columns: new[] { "MilkQualityTestAttemptId", "TenantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MilkAdulterationTests_Tenant_TestAttempt",
                table: "MilkAdulterationTests",
                columns: new[] { "TenantId", "MilkQualityTestAttemptId" },
                unique: true);
        }
    }
}
