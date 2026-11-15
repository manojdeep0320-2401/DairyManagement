using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChillingCentresAndTanks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChillingCentres",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CentreCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CentreName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Village = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    District = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    ContactNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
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
                    table.PrimaryKey("PK_ChillingCentres", x => x.Id);
                    table.UniqueConstraint("AK_ChillingCentres_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_ChillingCentres_Location", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
                    table.ForeignKey(
                        name: "FK_ChillingCentres_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChillingCentres_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChillingCentres_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChillingCentreUserAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChillingCentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AssignmentType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AssignedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChillingCentreUserAssignments", x => x.Id);
                    table.UniqueConstraint("AK_ChillingCentreUserAssignments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ChillingCentreUserAssignments_AspNetUsers_AssignedBy_TenantId",
                        columns: x => new { x.AssignedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChillingCentreUserAssignments_AspNetUsers_RevokedBy_TenantId",
                        columns: x => new { x.RevokedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChillingCentreUserAssignments_AspNetUsers_UserId_TenantId",
                        columns: x => new { x.UserId, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChillingCentreUserAssignments_ChillingCentres_ChillingCentreId_TenantId",
                        columns: x => new { x.ChillingCentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChillingCentreUserAssignments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkStorageTanks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChillingCentreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TankCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TankName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CapacityLitres = table.Column<decimal>(type: "decimal(14,3)", precision: 14, scale: 3, nullable: false),
                    CompatibilityPolicy = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsUnderMaintenance = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkStorageTanks", x => x.Id);
                    table.UniqueConstraint("AK_MilkStorageTanks_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_MilkStorageTanks_Capacity", "[CapacityLitres] > 0");
                    table.ForeignKey(
                        name: "FK_MilkStorageTanks_AspNetUsers_CreatedBy_TenantId",
                        columns: x => new { x.CreatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStorageTanks_AspNetUsers_UpdatedBy_TenantId",
                        columns: x => new { x.UpdatedBy, x.TenantId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "Id", "TenantMembershipKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStorageTanks_ChillingCentres_ChillingCentreId_TenantId",
                        columns: x => new { x.ChillingCentreId, x.TenantId },
                        principalTable: "ChillingCentres",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MilkStorageTanks_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentres_CreatedBy_TenantId",
                table: "ChillingCentres",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentres_Tenant_Status_Name",
                table: "ChillingCentres",
                columns: new[] { "TenantId", "IsActive", "CentreName" });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentres_UpdatedBy_TenantId",
                table: "ChillingCentres",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_ChillingCentres_Tenant_Code",
                table: "ChillingCentres",
                columns: new[] { "TenantId", "CentreCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentreAssignments_Tenant_User",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "TenantId", "UserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentreUserAssignments_AssignedBy_TenantId",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "AssignedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentreUserAssignments_ChillingCentreId_TenantId",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "ChillingCentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentreUserAssignments_RevokedBy_TenantId",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "RevokedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChillingCentreUserAssignments_UserId_TenantId",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "UserId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_ChillingCentreAssignments_Active_Manager",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "TenantId", "ChillingCentreId", "AssignmentType" },
                unique: true,
                filter: "[IsActive] = 1 AND [AssignmentType] = 'Manager'");

            migrationBuilder.CreateIndex(
                name: "UX_ChillingCentreAssignments_Active_User",
                table: "ChillingCentreUserAssignments",
                columns: new[] { "TenantId", "ChillingCentreId", "UserId", "AssignmentType" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_MilkStorageTanks_ChillingCentreId_TenantId",
                table: "MilkStorageTanks",
                columns: new[] { "ChillingCentreId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStorageTanks_CreatedBy_TenantId",
                table: "MilkStorageTanks",
                columns: new[] { "CreatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStorageTanks_Tenant_Centre_Status_Name",
                table: "MilkStorageTanks",
                columns: new[] { "TenantId", "ChillingCentreId", "IsActive", "TankName" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkStorageTanks_UpdatedBy_TenantId",
                table: "MilkStorageTanks",
                columns: new[] { "UpdatedBy", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "UX_MilkStorageTanks_Tenant_Centre_Code",
                table: "MilkStorageTanks",
                columns: new[] { "TenantId", "ChillingCentreId", "TankCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChillingCentreUserAssignments");

            migrationBuilder.DropTable(
                name: "MilkStorageTanks");

            migrationBuilder.DropTable(
                name: "ChillingCentres");
        }
    }
}
