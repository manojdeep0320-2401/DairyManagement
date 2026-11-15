using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DairyManagement.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261111120000_AddCollectorsRoutesAndAssignments")]
public sealed class AddCollectorsRoutesAndAssignments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddUniqueConstraint("AK_AspNetUsers_Id_TenantId", "AspNetUsers", new[] { "Id", "TenantId" });

        migrationBuilder.CreateTable("TenantCodeCounters", table => new
        {
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CodeType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
            LastValue = table.Column<int>(type: "int", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_TenantCodeCounters", x => new { x.TenantId, x.CodeType });
            table.ForeignKey("FK_TenantCodeCounters_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("Collectors", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            ApplicationUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
            CollectorCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
            FullName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
            FatherName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
            MobileNumber = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: false),
            AlternateMobileNumber = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: true),
            Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
            Village = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
            District = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
            State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
            Pincode = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: true),
            JoiningDate = table.Column<DateOnly>(type: "date", nullable: false),
            EmploymentType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
            CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
            UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_Collectors", x => x.Id);
            table.UniqueConstraint("AK_Collectors_Id_TenantId", x => new { x.Id, x.TenantId });
            table.ForeignKey("FK_Collectors_AspNetUsers_ApplicationUserId_TenantId", x => new { x.ApplicationUserId, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_Collectors_AspNetUsers_CreatedBy_TenantId", x => new { x.CreatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_Collectors_AspNetUsers_UpdatedBy_TenantId", x => new { x.UpdatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_Collectors_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("CollectionRoutes", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            RouteCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
            RouteName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
            Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
            UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_CollectionRoutes", x => x.Id);
            table.UniqueConstraint("AK_CollectionRoutes_Id_TenantId", x => new { x.Id, x.TenantId });
            table.ForeignKey("FK_CollectionRoutes_AspNetUsers_CreatedBy_TenantId", x => new { x.CreatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CollectionRoutes_AspNetUsers_UpdatedBy_TenantId", x => new { x.UpdatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CollectionRoutes_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("Villages", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            VillageName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
            District = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
            State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
            UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_Villages", x => x.Id);
            table.UniqueConstraint("AK_Villages_Id_TenantId", x => new { x.Id, x.TenantId });
            table.ForeignKey("FK_Villages_AspNetUsers_CreatedBy_TenantId", x => new { x.CreatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_Villages_AspNetUsers_UpdatedBy_TenantId", x => new { x.UpdatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_Villages_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("OperationalAuditLogs", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            EntityType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
            EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            ActionName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
            PerformedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
            Timestamp = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_OperationalAuditLogs", x => x.Id);
            table.ForeignKey("FK_OperationalAuditLogs_AspNetUsers_PerformedBy_TenantId", x => new { x.PerformedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_OperationalAuditLogs_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("RouteVillages", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            VillageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            StopOrder = table.Column<int>(type: "int", nullable: false),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
            UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_RouteVillages", x => x.Id);
            table.ForeignKey("FK_RouteVillages_AspNetUsers_CreatedBy_TenantId", x => new { x.CreatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_RouteVillages_AspNetUsers_UpdatedBy_TenantId", x => new { x.UpdatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_RouteVillages_CollectionRoutes_RouteId_TenantId", x => new { x.RouteId, x.TenantId }, "CollectionRoutes", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_RouteVillages_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_RouteVillages_Villages_VillageId_TenantId", x => new { x.VillageId, x.TenantId }, "Villages", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("CollectorRouteAssignments", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            ShiftType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
            EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
            EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
            EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            EndedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_CollectorRouteAssignments", x => x.Id);
            table.ForeignKey("FK_CollectorRouteAssignments_AspNetUsers_CreatedBy_TenantId", x => new { x.CreatedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CollectorRouteAssignments_AspNetUsers_EndedBy_TenantId", x => new { x.EndedBy, x.TenantId }, "AspNetUsers", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CollectorRouteAssignments_CollectionRoutes_RouteId_TenantId", x => new { x.RouteId, x.TenantId }, "CollectionRoutes", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CollectorRouteAssignments_Collectors_CollectorId_TenantId", x => new { x.CollectorId, x.TenantId }, "Collectors", new[] { "Id", "TenantId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CollectorRouteAssignments_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateIndex("UX_Collectors_TenantId_CollectorCode", "Collectors", new[] { "TenantId", "CollectorCode" }, unique: true);
        migrationBuilder.CreateIndex("UX_Collectors_TenantId_MobileNumber_Active", "Collectors", new[] { "TenantId", "MobileNumber" }, unique: true, filter: "[IsActive] = 1");
        migrationBuilder.CreateIndex("UX_Collectors_ApplicationUserId", "Collectors", "ApplicationUserId", unique: true, filter: "[ApplicationUserId] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_Collectors_TenantId_FullName", "Collectors", new[] { "TenantId", "FullName" });
        migrationBuilder.CreateIndex("IX_Collectors_TenantId_Status_JoiningDate", "Collectors", new[] { "TenantId", "IsActive", "JoiningDate" });
        migrationBuilder.CreateIndex("IX_Collectors_TenantId_Village_FullName", "Collectors", new[] { "TenantId", "Village", "FullName" });
        migrationBuilder.CreateIndex("IX_Collectors_ApplicationUserId_TenantId", "Collectors", new[] { "ApplicationUserId", "TenantId" });
        migrationBuilder.CreateIndex("IX_Collectors_CreatedBy_TenantId", "Collectors", new[] { "CreatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_Collectors_UpdatedBy_TenantId", "Collectors", new[] { "UpdatedBy", "TenantId" });
        migrationBuilder.CreateIndex("UX_CollectionRoutes_TenantId_RouteCode", "CollectionRoutes", new[] { "TenantId", "RouteCode" }, unique: true);
        migrationBuilder.CreateIndex("IX_CollectionRoutes_TenantId_RouteName", "CollectionRoutes", new[] { "TenantId", "RouteName" });
        migrationBuilder.CreateIndex("IX_CollectionRoutes_TenantId_Status_Name", "CollectionRoutes", new[] { "TenantId", "IsActive", "RouteName" });
        migrationBuilder.CreateIndex("IX_CollectionRoutes_CreatedBy_TenantId", "CollectionRoutes", new[] { "CreatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_CollectionRoutes_UpdatedBy_TenantId", "CollectionRoutes", new[] { "UpdatedBy", "TenantId" });
        migrationBuilder.CreateIndex("UX_Villages_TenantId_Name_District_State", "Villages", new[] { "TenantId", "VillageName", "District", "State" }, unique: true);
        migrationBuilder.CreateIndex("IX_Villages_TenantId_Status_Name", "Villages", new[] { "TenantId", "IsActive", "VillageName" });
        migrationBuilder.CreateIndex("IX_Villages_CreatedBy_TenantId", "Villages", new[] { "CreatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_Villages_UpdatedBy_TenantId", "Villages", new[] { "UpdatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_Audit_Tenant_Entity_Timestamp", "OperationalAuditLogs", new[] { "TenantId", "EntityType", "EntityId", "Timestamp" });
        migrationBuilder.CreateIndex("IX_Audit_Tenant_PerformedBy_Timestamp", "OperationalAuditLogs", new[] { "TenantId", "PerformedBy", "Timestamp" });
        migrationBuilder.CreateIndex("IX_OperationalAuditLogs_PerformedBy_TenantId", "OperationalAuditLogs", new[] { "PerformedBy", "TenantId" });
        migrationBuilder.CreateIndex("UX_RouteVillages_Active_Route_Village", "RouteVillages", new[] { "TenantId", "RouteId", "VillageId" }, unique: true, filter: "[IsActive] = 1");
        migrationBuilder.CreateIndex("UX_RouteVillages_Active_StopOrder", "RouteVillages", new[] { "TenantId", "RouteId", "StopOrder" }, unique: true, filter: "[IsActive] = 1");
        migrationBuilder.CreateIndex("IX_RouteVillages_RouteId_TenantId", "RouteVillages", new[] { "RouteId", "TenantId" });
        migrationBuilder.CreateIndex("IX_RouteVillages_VillageId_TenantId", "RouteVillages", new[] { "VillageId", "TenantId" });
        migrationBuilder.CreateIndex("IX_RouteVillages_CreatedBy_TenantId", "RouteVillages", new[] { "CreatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_RouteVillages_UpdatedBy_TenantId", "RouteVillages", new[] { "UpdatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_Assignments_Tenant_Collector_Shift_Dates", "CollectorRouteAssignments", new[] { "TenantId", "CollectorId", "ShiftType", "EffectiveFrom", "EffectiveTo" });
        migrationBuilder.CreateIndex("IX_Assignments_Tenant_Route_Shift_Status_Date", "CollectorRouteAssignments", new[] { "TenantId", "RouteId", "ShiftType", "IsActive", "EffectiveFrom" });
        migrationBuilder.CreateIndex("IX_CollectorRouteAssignments_CollectorId_TenantId", "CollectorRouteAssignments", new[] { "CollectorId", "TenantId" });
        migrationBuilder.CreateIndex("IX_CollectorRouteAssignments_RouteId_TenantId", "CollectorRouteAssignments", new[] { "RouteId", "TenantId" });
        migrationBuilder.CreateIndex("IX_CollectorRouteAssignments_CreatedBy_TenantId", "CollectorRouteAssignments", new[] { "CreatedBy", "TenantId" });
        migrationBuilder.CreateIndex("IX_CollectorRouteAssignments_EndedBy_TenantId", "CollectorRouteAssignments", new[] { "EndedBy", "TenantId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("CollectorRouteAssignments");
        migrationBuilder.DropTable("RouteVillages");
        migrationBuilder.DropTable("OperationalAuditLogs");
        migrationBuilder.DropTable("TenantCodeCounters");
        migrationBuilder.DropTable("Collectors");
        migrationBuilder.DropTable("CollectionRoutes");
        migrationBuilder.DropTable("Villages");
        migrationBuilder.DropUniqueConstraint("AK_AspNetUsers_Id_TenantId", "AspNetUsers");
    }
}
