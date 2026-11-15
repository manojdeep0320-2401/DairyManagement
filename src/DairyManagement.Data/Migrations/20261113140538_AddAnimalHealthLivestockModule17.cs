using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAnimalHealthLivestockModule17 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsWithdrawalHold",
                table: "MilkCollections",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AnimalBreeds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Species = table.Column<int>(type: "int", nullable: false),
                    BreedName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalBreeds", x => x.Id);
                    table.UniqueConstraint("AK_AnimalBreeds_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "AnimalHealthAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalHealthRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LengthBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalHealthAttachments", x => x.Id);
                    table.UniqueConstraint("AK_AnimalHealthAttachments_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "AnimalHealthNotificationPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AlertType = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalHealthNotificationPreferences", x => x.Id);
                    table.UniqueConstraint("AK_AnimalHealthNotificationPreferences_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "AnimalMedicineAdministrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TreatmentMedicineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdministeredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AdministeredBy = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalMedicineAdministrations", x => x.Id);
                    table.UniqueConstraint("AK_AnimalMedicineAdministrations_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "AnimalTreatmentMedicines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TreatmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InventoryProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InventoryBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MedicineNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    DoseAsPrescribed = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Route = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AdministrationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    InventoryQuantityBaseUnits = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalTreatmentMedicines", x => x.Id);
                    table.UniqueConstraint("AK_AnimalTreatmentMedicines_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "MilkWithdrawalBatchLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestrictionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    QuantityIsEstimated = table.Column<bool>(type: "bit", nullable: false),
                    HoldReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkWithdrawalBatchLinks", x => x.Id);
                    table.UniqueConstraint("AK_MilkWithdrawalBatchLinks_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "MilkWithdrawalReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestrictionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    PreviousEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NewEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkWithdrawalReviews", x => x.Id);
                    table.UniqueConstraint("AK_MilkWithdrawalReviews_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "RestrictedMilkDeclarations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceStatus = table.Column<int>(type: "int", nullable: false),
                    AnimalAllocationComplete = table.Column<bool>(type: "bit", nullable: false),
                    DeclaredBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DeclaredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PreWithdrawalReviewReasons = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReviewStatus = table.Column<int>(type: "int", nullable: false),
                    SegregatedQuantityLitres = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestrictedMilkDeclarations", x => x.Id);
                    table.UniqueConstraint("AK_RestrictedMilkDeclarations_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "VeterinaryProfessionals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RegistrationNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IssuingAuthority = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    CredentialValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    VerifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VeterinaryProfessionals", x => x.Id);
                    table.UniqueConstraint("AK_VeterinaryProfessionals_Id_TenantId", x => new { x.Id, x.TenantId });
                });

            migrationBuilder.CreateTable(
                name: "Animals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BreedId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AnimalTagNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NormalizedTagNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Species = table.Column<int>(type: "int", nullable: false),
                    Sex = table.Column<int>(type: "int", nullable: false),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                    IsDateOfBirthEstimated = table.Column<bool>(type: "bit", nullable: false),
                    AcquisitionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Animals", x => x.Id);
                    table.UniqueConstraint("AK_Animals_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_Animals_AnimalBreeds_BreedId_TenantId",
                        columns: x => new { x.BreedId, x.TenantId },
                        principalTable: "AnimalBreeds",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Animals_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalBreedingEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    EventDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalBreedingEvents", x => x.Id);
                    table.UniqueConstraint("AK_AnimalBreedingEvents_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalBreedingEvents_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalCalvingRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalvedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Outcome = table.Column<int>(type: "int", nullable: false),
                    CalfAnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalCalvingRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalCalvingRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalCalvingRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalCareSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    CareName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NextDueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReminderLeadDays = table.Column<int>(type: "int", nullable: false),
                    ApprovedByVeterinarianId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalCareSchedules", x => x.Id);
                    table.UniqueConstraint("AK_AnimalCareSchedules_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalCareSchedules_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalDewormingRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MedicineName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    DoseAsPrescribed = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AdministeredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    AdministeredBy = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalDewormingRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalDewormingRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalDewormingRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalHealthAlerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Type = table.Column<int>(type: "int", nullable: false),
                    DeduplicationKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReadAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalHealthAlerts", x => x.Id);
                    table.UniqueConstraint("AK_AnimalHealthAlerts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalHealthAlerts_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalHealthRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VisitDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FarmerReportedSymptoms = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ClinicalObservations = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Diagnosis = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TreatmentPlan = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalHealthRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalHealthRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalHealthRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalIdentifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedValue = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Issuer = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IssuedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalIdentifications", x => x.Id);
                    table.UniqueConstraint("AK_AnimalIdentifications_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalIdentifications_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalInseminationRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ArtificialInsemination = table.Column<bool>(type: "bit", nullable: false),
                    BullOrSemenReference = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    TechnicianName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalInseminationRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalInseminationRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalInseminationRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalLactationRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LactationNumber = table.Column<int>(type: "int", nullable: false),
                    CalvingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    LactationStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DryOffDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalLactationRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalLactationRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalLactationRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalMilkProductionRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilkCollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CollectionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftType = table.Column<int>(type: "int", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    FatPercentage = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    SNFPercentage = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    Source = table.Column<int>(type: "int", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalMilkProductionRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalMilkProductionRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalMilkProductionRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalOwnershipHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousFarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NewFarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeType = table.Column<int>(type: "int", nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalOwnershipHistory", x => x.Id);
                    table.UniqueConstraint("AK_AnimalOwnershipHistory_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalOwnershipHistory_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalPregnancyChecks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Result = table.Column<int>(type: "int", nullable: false),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EstimatedCalvingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsEstimatedCalvingDate = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalPregnancyChecks", x => x.Id);
                    table.UniqueConstraint("AK_AnimalPregnancyChecks_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalPregnancyChecks_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalRecordCorrectionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetType = table.Column<int>(type: "int", nullable: false),
                    TargetRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestText = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SubmittedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalRecordCorrectionRequests", x => x.Id);
                    table.UniqueConstraint("AK_AnimalRecordCorrectionRequests_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalRecordCorrectionRequests_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnimalRecordCorrectionRequests_Farmers_FarmerId_TenantId",
                        columns: x => new { x.FarmerId, x.TenantId },
                        principalTable: "Farmers",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalTreatments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HealthRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrescribedByVeterinarianId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TreatmentName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    PrescriptionNotes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    FollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalTreatments", x => x.Id);
                    table.UniqueConstraint("AK_AnimalTreatments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalTreatments_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalVaccinationRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VaccineName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AdministeredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    DoseAsPrescribed = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AdministeredBy = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    VeterinaryProfessionalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalVaccinationRecords", x => x.Id);
                    table.UniqueConstraint("AK_AnimalVaccinationRecords_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalVaccinationRecords_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MilkWithdrawalRestrictions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TreatmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestrictionStartAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RestrictionEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    PrescribedByVeterinarianId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkWithdrawalRestrictions", x => x.Id);
                    table.UniqueConstraint("AK_MilkWithdrawalRestrictions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_MilkWithdrawalRestrictions_Animals_AnimalId_TenantId",
                        columns: x => new { x.AnimalId, x.TenantId },
                        principalTable: "Animals",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalHealthAlertReads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalHealthAlertId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReadAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalHealthAlertReads", x => x.Id);
                    table.UniqueConstraint("AK_AnimalHealthAlertReads_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalHealthAlertReads_AnimalHealthAlerts_AnimalHealthAlertId_TenantId",
                        columns: x => new { x.AnimalHealthAlertId, x.TenantId },
                        principalTable: "AnimalHealthAlerts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalHealthAmendments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalHealthRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    OriginalValuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    ProposedValuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    OriginalRecordVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Approved = table.Column<bool>(type: "bit", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalHealthAmendments", x => x.Id);
                    table.UniqueConstraint("AK_AnimalHealthAmendments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalHealthAmendments_AnimalHealthRecords_AnimalHealthRecordId_TenantId",
                        columns: x => new { x.AnimalHealthRecordId, x.TenantId },
                        principalTable: "AnimalHealthRecords",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnimalRecordCorrectionStatusHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousStatus = table.Column<int>(type: "int", nullable: true),
                    NewStatus = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnimalRecordCorrectionStatusHistory", x => x.Id);
                    table.UniqueConstraint("AK_AnimalRecordCorrectionStatusHistory_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_AnimalRecordCorrectionStatusHistory_AnimalRecordCorrectionRequests_RequestId_TenantId",
                        columns: x => new { x.RequestId, x.TenantId },
                        principalTable: "AnimalRecordCorrectionRequests",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalBreedingEvents_AnimalId_TenantId",
                table: "AnimalBreedingEvents",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalBreedingEvents_TenantId_AnimalId_EventDate",
                table: "AnimalBreedingEvents",
                columns: new[] { "TenantId", "AnimalId", "EventDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalBreeds_TenantId_Species_BreedName",
                table: "AnimalBreeds",
                columns: new[] { "TenantId", "Species", "BreedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalCalvingRecords_AnimalId_TenantId",
                table: "AnimalCalvingRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalCareSchedules_AnimalId_TenantId",
                table: "AnimalCareSchedules",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalCareSchedules_TenantId_AnimalId_Type_NextDueDate_IsActive",
                table: "AnimalCareSchedules",
                columns: new[] { "TenantId", "AnimalId", "Type", "NextDueDate", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalDewormingRecords_AnimalId_TenantId",
                table: "AnimalDewormingRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalDewormingRecords_TenantId_IdempotencyKey",
                table: "AnimalDewormingRecords",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAlertReads_AnimalHealthAlertId_TenantId",
                table: "AnimalHealthAlertReads",
                columns: new[] { "AnimalHealthAlertId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAlertReads_TenantId_AnimalHealthAlertId_UserId",
                table: "AnimalHealthAlertReads",
                columns: new[] { "TenantId", "AnimalHealthAlertId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAlerts_AnimalId_TenantId",
                table: "AnimalHealthAlerts",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAlerts_TenantId_DeduplicationKey",
                table: "AnimalHealthAlerts",
                columns: new[] { "TenantId", "DeduplicationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAlerts_TenantId_FarmerId_Status_DueDate",
                table: "AnimalHealthAlerts",
                columns: new[] { "TenantId", "FarmerId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAmendments_AnimalHealthRecordId_TenantId",
                table: "AnimalHealthAmendments",
                columns: new[] { "AnimalHealthRecordId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthAmendments_TenantId_AnimalHealthRecordId_RequestedAtUtc",
                table: "AnimalHealthAmendments",
                columns: new[] { "TenantId", "AnimalHealthRecordId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthNotificationPreferences_TenantId_UserId_AlertType",
                table: "AnimalHealthNotificationPreferences",
                columns: new[] { "TenantId", "UserId", "AlertType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthRecords_AnimalId_TenantId",
                table: "AnimalHealthRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalHealthRecords_TenantId_AnimalId_VisitDate",
                table: "AnimalHealthRecords",
                columns: new[] { "TenantId", "AnimalId", "VisitDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalIdentifications_AnimalId_TenantId",
                table: "AnimalIdentifications",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalIdentifications_TenantId_Type_NormalizedValue",
                table: "AnimalIdentifications",
                columns: new[] { "TenantId", "Type", "NormalizedValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalInseminationRecords_AnimalId_TenantId",
                table: "AnimalInseminationRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalLactationRecords_AnimalId_TenantId",
                table: "AnimalLactationRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalLactationRecords_TenantId_AnimalId_LactationNumber",
                table: "AnimalLactationRecords",
                columns: new[] { "TenantId", "AnimalId", "LactationNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalMedicineAdministrations_TenantId_IdempotencyKey",
                table: "AnimalMedicineAdministrations",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalMilkProductionRecords_AnimalId_TenantId",
                table: "AnimalMilkProductionRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalMilkProductionRecords_TenantId_AnimalId_CollectionDate_ShiftType",
                table: "AnimalMilkProductionRecords",
                columns: new[] { "TenantId", "AnimalId", "CollectionDate", "ShiftType" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalMilkProductionRecords_TenantId_IdempotencyKey",
                table: "AnimalMilkProductionRecords",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalOwnershipHistory_AnimalId_TenantId",
                table: "AnimalOwnershipHistory",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalOwnershipHistory_TenantId_IdempotencyKey",
                table: "AnimalOwnershipHistory",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalPregnancyChecks_AnimalId_TenantId",
                table: "AnimalPregnancyChecks",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalRecordCorrectionRequests_AnimalId_TenantId",
                table: "AnimalRecordCorrectionRequests",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalRecordCorrectionRequests_FarmerId_TenantId",
                table: "AnimalRecordCorrectionRequests",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalRecordCorrectionRequests_TenantId_IdempotencyKey",
                table: "AnimalRecordCorrectionRequests",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalRecordCorrectionRequests_TenantId_Status_SubmittedAtUtc",
                table: "AnimalRecordCorrectionRequests",
                columns: new[] { "TenantId", "Status", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalRecordCorrectionStatusHistory_RequestId_TenantId",
                table: "AnimalRecordCorrectionStatusHistory",
                columns: new[] { "RequestId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalRecordCorrectionStatusHistory_TenantId_RequestId_ChangedAtUtc",
                table: "AnimalRecordCorrectionStatusHistory",
                columns: new[] { "TenantId", "RequestId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Animals_BreedId_TenantId",
                table: "Animals",
                columns: new[] { "BreedId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Animals_FarmerId_TenantId",
                table: "Animals",
                columns: new[] { "FarmerId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Animals_TenantId_FarmerId_Status",
                table: "Animals",
                columns: new[] { "TenantId", "FarmerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Animals_TenantId_NormalizedTagNumber",
                table: "Animals",
                columns: new[] { "TenantId", "NormalizedTagNumber" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AnimalTreatmentMedicines_TenantId_IdempotencyKey",
                table: "AnimalTreatmentMedicines",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimalTreatments_AnimalId_TenantId",
                table: "AnimalTreatments",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalTreatments_TenantId_AnimalId_StartDate_Status",
                table: "AnimalTreatments",
                columns: new[] { "TenantId", "AnimalId", "StartDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalVaccinationRecords_AnimalId_TenantId",
                table: "AnimalVaccinationRecords",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnimalVaccinationRecords_TenantId_IdempotencyKey",
                table: "AnimalVaccinationRecords",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkWithdrawalBatchLinks_TenantId_MilkBatchId",
                table: "MilkWithdrawalBatchLinks",
                columns: new[] { "TenantId", "MilkBatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkWithdrawalBatchLinks_TenantId_MilkCollectionId_RestrictionId",
                table: "MilkWithdrawalBatchLinks",
                columns: new[] { "TenantId", "MilkCollectionId", "RestrictionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkWithdrawalRestrictions_AnimalId_TenantId",
                table: "MilkWithdrawalRestrictions",
                columns: new[] { "AnimalId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkWithdrawalRestrictions_TenantId_AnimalId_Status_RestrictionStartAtUtc_RestrictionEndAtUtc",
                table: "MilkWithdrawalRestrictions",
                columns: new[] { "TenantId", "AnimalId", "Status", "RestrictionStartAtUtc", "RestrictionEndAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MilkWithdrawalReviews_TenantId_RestrictionId_ReviewedAtUtc",
                table: "MilkWithdrawalReviews",
                columns: new[] { "TenantId", "RestrictionId", "ReviewedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RestrictedMilkDeclarations_TenantId_MilkCollectionId",
                table: "RestrictedMilkDeclarations",
                columns: new[] { "TenantId", "MilkCollectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VeterinaryProfessionals_TenantId_ApplicationUserId",
                table: "VeterinaryProfessionals",
                columns: new[] { "TenantId", "ApplicationUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VeterinaryProfessionals_TenantId_RegistrationNumber",
                table: "VeterinaryProfessionals",
                columns: new[] { "TenantId", "RegistrationNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnimalBreedingEvents");

            migrationBuilder.DropTable(
                name: "AnimalCalvingRecords");

            migrationBuilder.DropTable(
                name: "AnimalCareSchedules");

            migrationBuilder.DropTable(
                name: "AnimalDewormingRecords");

            migrationBuilder.DropTable(
                name: "AnimalHealthAlertReads");

            migrationBuilder.DropTable(
                name: "AnimalHealthAmendments");

            migrationBuilder.DropTable(
                name: "AnimalHealthAttachments");

            migrationBuilder.DropTable(
                name: "AnimalHealthNotificationPreferences");

            migrationBuilder.DropTable(
                name: "AnimalIdentifications");

            migrationBuilder.DropTable(
                name: "AnimalInseminationRecords");

            migrationBuilder.DropTable(
                name: "AnimalLactationRecords");

            migrationBuilder.DropTable(
                name: "AnimalMedicineAdministrations");

            migrationBuilder.DropTable(
                name: "AnimalMilkProductionRecords");

            migrationBuilder.DropTable(
                name: "AnimalOwnershipHistory");

            migrationBuilder.DropTable(
                name: "AnimalPregnancyChecks");

            migrationBuilder.DropTable(
                name: "AnimalRecordCorrectionStatusHistory");

            migrationBuilder.DropTable(
                name: "AnimalTreatmentMedicines");

            migrationBuilder.DropTable(
                name: "AnimalTreatments");

            migrationBuilder.DropTable(
                name: "AnimalVaccinationRecords");

            migrationBuilder.DropTable(
                name: "MilkWithdrawalBatchLinks");

            migrationBuilder.DropTable(
                name: "MilkWithdrawalRestrictions");

            migrationBuilder.DropTable(
                name: "MilkWithdrawalReviews");

            migrationBuilder.DropTable(
                name: "RestrictedMilkDeclarations");

            migrationBuilder.DropTable(
                name: "VeterinaryProfessionals");

            migrationBuilder.DropTable(
                name: "AnimalHealthAlerts");

            migrationBuilder.DropTable(
                name: "AnimalHealthRecords");

            migrationBuilder.DropTable(
                name: "AnimalRecordCorrectionRequests");

            migrationBuilder.DropTable(
                name: "Animals");

            migrationBuilder.DropTable(
                name: "AnimalBreeds");

            migrationBuilder.DropColumn(
                name: "IsWithdrawalHold",
                table: "MilkCollections");
        }
    }
}
