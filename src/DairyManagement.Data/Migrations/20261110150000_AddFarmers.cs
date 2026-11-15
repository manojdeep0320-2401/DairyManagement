using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DairyManagement.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261110150000_AddFarmers")]
public sealed class AddFarmers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Farmers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FarmerCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                FullName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                FatherName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                MobileNumber = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: false),
                AlternateMobileNumber = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: true),
                Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Village = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                District = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Pincode = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                RegistrationDate = table.Column<DateOnly>(type: "date", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Farmers", x => x.Id);
                table.ForeignKey("FK_Farmers_AspNetUsers_CreatedBy", x => x.CreatedBy, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Farmers_AspNetUsers_UpdatedBy", x => x.UpdatedBy, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Farmers_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("UX_Farmers_TenantId_FarmerCode", "Farmers", new[] { "TenantId", "FarmerCode" }, unique: true);
        migrationBuilder.CreateIndex("UX_Farmers_TenantId_MobileNumber_Active", "Farmers", new[] { "TenantId", "MobileNumber" }, unique: true, filter: "[IsActive] = 1");
        migrationBuilder.CreateIndex("IX_Farmers_TenantId_Village_FullName", "Farmers", new[] { "TenantId", "Village", "FullName" });
        migrationBuilder.CreateIndex("IX_Farmers_TenantId_Status_RegistrationDate", "Farmers", new[] { "TenantId", "IsActive", "RegistrationDate" });
        migrationBuilder.CreateIndex("IX_Farmers_CreatedBy", "Farmers", "CreatedBy");
        migrationBuilder.CreateIndex("IX_Farmers_UpdatedBy", "Farmers", "UpdatedBy");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "Farmers");
}
