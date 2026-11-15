using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAnimalPhotosModule17 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnimalPhotos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LengthBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalPhotos", x => x.Id);
                    table.UniqueConstraint("AK_AnimalPhotos_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalPhotos_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAttachments_AnimalHealthRecordId_TenantId",
                table: "AnimalHealthAttachments",
                columns: new[] { "AnimalHealthRecordId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalPhotos_AnimalId_TenantId",
                table: "AnimalPhotos",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalPhotos_TenantId_AnimalId_UploadedAtUtc",
                table: "AnimalPhotos",
                columns: new[] { "TenantId", "AnimalId", "UploadedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_AnimalHealthAttachments_AnimalHealthRecords_AnimalHealthRecordId_TenantId",
                table: "AnimalHealthAttachments",
                columns: new[] { "AnimalHealthRecordId", "TenantId" },
                principalTable: "AnimalHealthRecords",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AnimalHealthAttachments_AnimalHealthRecords_AnimalHealthRecordId_TenantId",
                table: "AnimalHealthAttachments");

            migrationBuilder.DropTable(
                name: "AnimalPhotos");

            migrationBuilder.DropIndex(
                name: "IX_AnimalHealthAttachments_AnimalHealthRecordId_TenantId",
                table: "AnimalHealthAttachments");
        }
    }
}
