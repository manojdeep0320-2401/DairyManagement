using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixWorkerAttendanceGpsConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkerAttendanceEvents_Gps",
                table: "WorkerAttendanceEvents");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkerAttendanceEvents_Gps",
                table: "WorkerAttendanceEvents",
                sql: "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND CAST([Latitude] AS REAL) BETWEEN -90 AND 90 AND CAST([Longitude] AS REAL) BETWEEN -180 AND 180)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkerAttendanceEvents_Gps",
                table: "WorkerAttendanceEvents");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkerAttendanceEvents_Gps",
                table: "WorkerAttendanceEvents",
                sql: "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
        }
    }
}
