using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBankPaymentManagementModule14 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BankExportTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankExportTemplates", x => x.Id);
                    table.UniqueConstraint("AK_BankExportTemplates_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_BankExportTemplates_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BeneficiaryBankAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeneficiaryType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BeneficiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountHolderName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    AccountNumberEncrypted = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    AccountNumberLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    IFSC = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    AccountType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    VerificationStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeneficiaryBankAccounts", x => x.Id);
                    table.UniqueConstraint("AK_BeneficiaryBankAccounts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_BeneficiaryBankAccounts_Last4", "LEN([AccountNumberLast4]) = 4");
                    table.ForeignKey(
                        name: "FK_BeneficiaryBankAccounts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantBankPaymentSettings",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequireMakerChecker = table.Column<bool>(type: "bit", nullable: false),
                    RequireSeparateResponseReviewer = table.Column<bool>(type: "bit", nullable: false),
                    ArtifactRetentionDays = table.Column<int>(type: "int", nullable: false),
                    CurrencyCode = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantBankPaymentSettings", x => x.TenantId);
                    table.CheckConstraint("CK_TenantBankPaymentSettings_Retention", "[ArtifactRetentionDays] BETWEEN 1 AND 3650");
                    table.ForeignKey(
                        name: "FK_TenantBankPaymentSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankExportTemplateVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FileFormat = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    EncodingName = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DateFormat = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AmountFormat = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ColumnMappingsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    ResponseMappingsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SpecificationSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SpecificationReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    EvidenceArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankExportTemplateVersions", x => x.Id);
                    table.UniqueConstraint("AK_BankExportTemplateVersions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_BankExportTemplateVersions_BankExportTemplates_TemplateId_TenantId",
                        columns: x => new { x.TemplateId, x.TenantId },
                        principalTable: "BankExportTemplates",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankExportTemplateVersions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BeneficiaryBankAccountHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeneficiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeneficiaryType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MaskedSnapshotJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeneficiaryBankAccountHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeneficiaryBankAccountHistory_BeneficiaryBankAccounts_BankAccountId_TenantId",
                        columns: x => new { x.BankAccountId, x.TenantId },
                        principalTable: "BeneficiaryBankAccounts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BeneficiaryBankAccountHistory_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    BankExportTemplateVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CurrencyCode = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TotalItems = table.Column<int>(type: "int", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ValidationErrorsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RejectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExportedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentBatches", x => x.Id);
                    table.UniqueConstraint("AK_BankPaymentBatches_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_BankPaymentBatches_Totals", "[TotalItems] >= 0 AND [TotalAmount] >= 0");
                    table.ForeignKey(
                        name: "FK_BankPaymentBatches_BankExportTemplateVersions_BankExportTemplateVersionId_TenantId",
                        columns: x => new { x.BankExportTemplateVersionId, x.TenantId },
                        principalTable: "BankExportTemplateVersions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentBatches_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentApprovalHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentApprovalHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankPaymentApprovalHistory_BankPaymentBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "BankPaymentBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentApprovalHistory_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentArtifacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LengthBytes = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentArtifacts", x => x.Id);
                    table.UniqueConstraint("AK_BankPaymentArtifacts_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_BankPaymentArtifacts_Length", "[LengthBytes] >= 0");
                    table.ForeignKey(
                        name: "FK_BankPaymentArtifacts_BankPaymentBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "BankPaymentBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentArtifacts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentBatchItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FarmerSettlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkerPayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkerPayrollLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeneficiaryType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BeneficiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeneficiaryNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    AccountNumberEncryptedSnapshot = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    AccountLast4Snapshot = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    BankNameSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IFSCSnapshot = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentReference = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SourcePaymentIdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReservationStatus = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BankTransactionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ConfirmedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SourcePaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RetryOfItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RetryReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentBatchItems", x => x.Id);
                    table.UniqueConstraint("AK_BankPaymentBatchItems_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.CheckConstraint("CK_BankPaymentBatchItems_Amount", "[Amount] > 0 AND ([ConfirmedAmount] IS NULL OR [ConfirmedAmount] > 0)");
                    table.ForeignKey(
                        name: "FK_BankPaymentBatchItems_BankPaymentBatchItems_RetryOfItemId_TenantId",
                        columns: x => new { x.RetryOfItemId, x.TenantId },
                        principalTable: "BankPaymentBatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentBatchItems_BankPaymentBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "BankPaymentBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentBatchItems_BeneficiaryBankAccounts_BankAccountId_TenantId",
                        columns: x => new { x.BankAccountId, x.TenantId },
                        principalTable: "BeneficiaryBankAccounts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentBatchItems_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankSubmissionRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankSubmissionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    SubmittedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankSubmissionRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankSubmissionRecords_BankPaymentBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "BankPaymentBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankSubmissionRecords_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentResponseImports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ImportedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ImportedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentResponseImports", x => x.Id);
                    table.UniqueConstraint("AK_BankPaymentResponseImports_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_BankPaymentResponseImports_BankExportTemplateVersions_TemplateVersionId_TenantId",
                        columns: x => new { x.TemplateVersionId, x.TenantId },
                        principalTable: "BankExportTemplateVersions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentResponseImports_BankPaymentArtifacts_ArtifactId_TenantId",
                        columns: x => new { x.ArtifactId, x.TenantId },
                        principalTable: "BankPaymentArtifacts",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentResponseImports_BankPaymentBatches_BatchId_TenantId",
                        columns: x => new { x.BatchId, x.TenantId },
                        principalTable: "BankPaymentBatches",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentResponseImports_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentResponseRows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ImportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowNumber = table.Column<int>(type: "int", nullable: false),
                    RowSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PaymentReference = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ResolvedPaymentReference = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    BankTransactionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ConfirmedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ConfirmedPaymentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MatchStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    BatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RawRowEncryptedJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentResponseRows", x => x.Id);
                    table.UniqueConstraint("AK_BankPaymentResponseRows_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_BankPaymentResponseRows_BankPaymentResponseImports_ImportId_TenantId",
                        columns: x => new { x.ImportId, x.TenantId },
                        principalTable: "BankPaymentResponseImports",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentResponseRows_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentLateConfirmations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResponseRowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfirmedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BankTransactionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ConfirmedPaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SourcePaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentLateConfirmations", x => x.Id);
                    table.CheckConstraint("CK_BankPaymentLateConfirmations_Amount", "[ConfirmedAmount] > 0");
                    table.ForeignKey(
                        name: "FK_BankPaymentLateConfirmations_BankPaymentBatchItems_BatchItemId_TenantId",
                        columns: x => new { x.BatchItemId, x.TenantId },
                        principalTable: "BankPaymentBatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentLateConfirmations_BankPaymentResponseRows_ResponseRowId_TenantId",
                        columns: x => new { x.ResponseRowId, x.TenantId },
                        principalTable: "BankPaymentResponseRows",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentLateConfirmations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankPaymentReconciliations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResponseRowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Result = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ConfirmedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    BankTransactionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ReconciledBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReconciledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SourcePaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankPaymentReconciliations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankPaymentReconciliations_BankPaymentBatchItems_BatchItemId_TenantId",
                        columns: x => new { x.BatchItemId, x.TenantId },
                        principalTable: "BankPaymentBatchItems",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentReconciliations_BankPaymentResponseRows_ResponseRowId_TenantId",
                        columns: x => new { x.ResponseRowId, x.TenantId },
                        principalTable: "BankPaymentResponseRows",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankPaymentReconciliations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankExportTemplates_TenantId_TemplateCode",
                table: "BankExportTemplates",
                columns: new[] { "TenantId", "TemplateCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankExportTemplateVersions_TemplateId_TenantId",
                table: "BankExportTemplateVersions",
                columns: new[] { "TemplateId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankExportTemplateVersions_TenantId_TemplateId_VersionNumber",
                table: "BankExportTemplateVersions",
                columns: new[] { "TenantId", "TemplateId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentApprovalHistory_BatchId_TenantId",
                table: "BankPaymentApprovalHistory",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentApprovalHistory_TenantId",
                table: "BankPaymentApprovalHistory",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentArtifacts_BatchId_TenantId",
                table: "BankPaymentArtifacts",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentArtifacts_TenantId_BatchId_Kind_CreatedAtUtc",
                table: "BankPaymentArtifacts",
                columns: new[] { "TenantId", "BatchId", "Kind", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_BankPaymentArtifacts_ResponseHash",
                table: "BankPaymentArtifacts",
                columns: new[] { "TenantId", "BatchId", "Sha256" },
                unique: true,
                filter: "[Kind] = 'Response' AND [BatchId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatches_BankExportTemplateVersionId_TenantId",
                table: "BankPaymentBatches",
                columns: new[] { "BankExportTemplateVersionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatches_TenantId_BatchNumber",
                table: "BankPaymentBatches",
                columns: new[] { "TenantId", "BatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatches_TenantId_IdempotencyKey",
                table: "BankPaymentBatches",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatches_TenantId_Status_CreatedAtUtc",
                table: "BankPaymentBatches",
                columns: new[] { "TenantId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_BankAccountId_TenantId",
                table: "BankPaymentBatchItems",
                columns: new[] { "BankAccountId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_BatchId_TenantId",
                table: "BankPaymentBatchItems",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_RetryOfItemId_TenantId",
                table: "BankPaymentBatchItems",
                columns: new[] { "RetryOfItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_TenantId_BatchId_SourceType_SourceRecordId",
                table: "BankPaymentBatchItems",
                columns: new[] { "TenantId", "BatchId", "SourceType", "SourceRecordId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_TenantId_PaymentReference",
                table: "BankPaymentBatchItems",
                columns: new[] { "TenantId", "PaymentReference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_TenantId_SourcePaymentIdempotencyKey",
                table: "BankPaymentBatchItems",
                columns: new[] { "TenantId", "SourcePaymentIdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentBatchItems_TenantId_SourceType_SourceRecordId_ReservationStatus",
                table: "BankPaymentBatchItems",
                columns: new[] { "TenantId", "SourceType", "SourceRecordId", "ReservationStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentLateConfirmations_BatchItemId_TenantId",
                table: "BankPaymentLateConfirmations",
                columns: new[] { "BatchItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentLateConfirmations_ResponseRowId_TenantId",
                table: "BankPaymentLateConfirmations",
                columns: new[] { "ResponseRowId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentLateConfirmations_TenantId_BatchItemId",
                table: "BankPaymentLateConfirmations",
                columns: new[] { "TenantId", "BatchItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentLateConfirmations_TenantId_ResponseRowId",
                table: "BankPaymentLateConfirmations",
                columns: new[] { "TenantId", "ResponseRowId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentReconciliations_BatchItemId_TenantId",
                table: "BankPaymentReconciliations",
                columns: new[] { "BatchItemId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentReconciliations_ResponseRowId_TenantId",
                table: "BankPaymentReconciliations",
                columns: new[] { "ResponseRowId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentReconciliations_TenantId_BatchItemId",
                table: "BankPaymentReconciliations",
                columns: new[] { "TenantId", "BatchItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseImports_ArtifactId_TenantId",
                table: "BankPaymentResponseImports",
                columns: new[] { "ArtifactId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseImports_BatchId_TenantId",
                table: "BankPaymentResponseImports",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseImports_TemplateVersionId_TenantId",
                table: "BankPaymentResponseImports",
                columns: new[] { "TemplateVersionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseImports_TenantId",
                table: "BankPaymentResponseImports",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseRows_ImportId_TenantId",
                table: "BankPaymentResponseRows",
                columns: new[] { "ImportId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseRows_TenantId_ImportId_RowNumber",
                table: "BankPaymentResponseRows",
                columns: new[] { "TenantId", "ImportId", "RowNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPaymentResponseRows_TenantId_ImportId_RowSha256",
                table: "BankPaymentResponseRows",
                columns: new[] { "TenantId", "ImportId", "RowSha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankSubmissionRecords_BatchId_TenantId",
                table: "BankSubmissionRecords",
                columns: new[] { "BatchId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BankSubmissionRecords_TenantId_BankSubmissionReference",
                table: "BankSubmissionRecords",
                columns: new[] { "TenantId", "BankSubmissionReference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankSubmissionRecords_TenantId_BatchId_SubmittedAtUtc",
                table: "BankSubmissionRecords",
                columns: new[] { "TenantId", "BatchId", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BeneficiaryBankAccountHistory_BankAccountId_TenantId",
                table: "BeneficiaryBankAccountHistory",
                columns: new[] { "BankAccountId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_BeneficiaryBankAccountHistory_TenantId_BankAccountId_ChangedAtUtc",
                table: "BeneficiaryBankAccountHistory",
                columns: new[] { "TenantId", "BankAccountId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BeneficiaryBankAccounts_TenantId_BeneficiaryType_BeneficiaryId_IsActive",
                table: "BeneficiaryBankAccounts",
                columns: new[] { "TenantId", "BeneficiaryType", "BeneficiaryId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_BeneficiaryBankAccounts_PrimaryActive",
                table: "BeneficiaryBankAccounts",
                columns: new[] { "TenantId", "BeneficiaryType", "BeneficiaryId" },
                unique: true,
                filter: "[IsPrimary] = 1 AND [IsActive] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankPaymentApprovalHistory");

            migrationBuilder.DropTable(
                name: "BankPaymentLateConfirmations");

            migrationBuilder.DropTable(
                name: "BankPaymentReconciliations");

            migrationBuilder.DropTable(
                name: "BankSubmissionRecords");

            migrationBuilder.DropTable(
                name: "BeneficiaryBankAccountHistory");

            migrationBuilder.DropTable(
                name: "TenantBankPaymentSettings");

            migrationBuilder.DropTable(
                name: "BankPaymentBatchItems");

            migrationBuilder.DropTable(
                name: "BankPaymentResponseRows");

            migrationBuilder.DropTable(
                name: "BeneficiaryBankAccounts");

            migrationBuilder.DropTable(
                name: "BankPaymentResponseImports");

            migrationBuilder.DropTable(
                name: "BankPaymentArtifacts");

            migrationBuilder.DropTable(
                name: "BankPaymentBatches");

            migrationBuilder.DropTable(
                name: "BankExportTemplateVersions");

            migrationBuilder.DropTable(
                name: "BankExportTemplates");
        }
    }
}
