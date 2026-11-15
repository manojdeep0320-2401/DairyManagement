using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class HardenMilkRateChartLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_MilkRateCharts_ValidateStatusTransition
                ON dbo.MilkRateCharts AFTER UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (
                        SELECT 1 FROM inserted i
                        JOIN deleted d ON d.Id = i.Id AND d.TenantId = i.TenantId
                        WHERE (d.Status = 'Draft' AND i.Status NOT IN ('Draft', 'Approved'))
                           OR (d.Status = 'Approved' AND i.Status NOT IN ('Approved', 'Active'))
                           OR (d.Status = 'Active' AND i.Status NOT IN ('Active', 'Retired'))
                           OR (d.Status = 'Retired' AND i.Status <> 'Retired')
                    )
                        THROW 51015, 'Rate charts must follow Draft, Approved, Active and Retired status transitions.', 1;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_MilkRateCharts_ValidateStatusTransition;");
        }
    }
}
