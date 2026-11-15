using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record UpsertBeneficiaryBankAccountRequest(
    [Required] BankBeneficiaryType BeneficiaryType,
    [Required] Guid BeneficiaryId,
    [Required, StringLength(160, MinimumLength = 2)] string AccountHolderName,
    [Required, StringLength(120, MinimumLength = 2)] string BankName,
    [Required, StringLength(32, MinimumLength = 6)] string AccountNumber,
    [Required, RegularExpression("^[A-Z]{4}0[A-Z0-9]{6}$")] string IFSC,
    [Required] BankAccountType AccountType,
    bool IsPrimary,
    bool IsActive,
    [Required, StringLength(500, MinimumLength = 3)] string Reason,
    string? ExpectedRowVersion = null);

public sealed record BeneficiaryBankAccountDetails(Guid Id, BankBeneficiaryType BeneficiaryType,
    Guid BeneficiaryId, string BeneficiaryName, string AccountHolderName, string BankName,
    string MaskedAccountNumber, string AccountNumberLast4, string IFSC, BankAccountType AccountType,
    bool IsPrimary, BankAccountVerificationStatus VerificationStatus, bool IsActive, string RowVersion);

public sealed record BeneficiaryBankAccountHistoryDetails(Guid Id, Guid BankAccountId,
    string Action, string MaskedSnapshotJson, string Reason, string ChangedBy, DateTimeOffset ChangedAtUtc);

public sealed record ChangeBankAccountStatusRequest([Required] bool IsActive,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, [Required] string ExpectedRowVersion);

public sealed record CreateBankPaymentBatchItemRequest([Required] Guid SourceRecordId,
    [Required] Guid BankAccountId,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount);

public sealed record CreateBankPaymentBatchRequest([Required] Guid IdempotencyKey,
    [Required] BankPaymentSourceType SourceType,
    [Required] DateOnly BatchDate,
    [Required, MinLength(1), MaxLength(500)] IReadOnlyList<CreateBankPaymentBatchItemRequest> Items,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);

public sealed record BankPaymentBatchItemDetails(Guid Id, BankPaymentSourceType SourceType,
    Guid SourceRecordId, BankBeneficiaryType BeneficiaryType, Guid BeneficiaryId,
    string BeneficiaryName, string MaskedAccountNumber, string BankName, string IFSC,
    decimal Amount, string PaymentReference, BankPaymentItemStatus Status,
    BankPaymentReservationStatus ReservationStatus, string? FailureReason,
    string? BankTransactionReference, decimal? ConfirmedAmount, Guid? RetryOfItemId);

public sealed record BankPaymentBatchDetails(Guid Id, string BatchNumber, BankPaymentSourceType SourceType,
    BankPaymentBatchStatus Status, DateOnly BatchDate, string CurrencyCode, int TotalItems,
    decimal TotalAmount, string CreatedBy, DateTimeOffset CreatedAtUtc, string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc, DateTimeOffset? ExportedAtUtc, DateTimeOffset? SubmittedAtUtc,
    string? RejectionReason, string RowVersion, IReadOnlyList<string> ValidationErrors,
    IReadOnlyList<BankPaymentBatchItemDetails> Items);

public sealed record BankPaymentBatchListItem(Guid Id, string BatchNumber,
    BankPaymentSourceType SourceType, BankPaymentBatchStatus Status, DateOnly BatchDate,
    int TotalItems, decimal TotalAmount, DateTimeOffset CreatedAtUtc);

public sealed record BankPaymentBatchPage(IReadOnlyList<BankPaymentBatchListItem> Items,
    int Page, int PageSize, int TotalCount);

public sealed record BankAccountChoice(Guid Id, string BankName, string MaskedAccountNumber,
    string IFSC, bool IsPrimary);

public sealed record BankBeneficiaryChoice(Guid Id, BankBeneficiaryType Type, string Name);

public sealed record BankPayableOption(Guid SourceRecordId, BankPaymentSourceType SourceType,
    Guid BeneficiaryId, string BeneficiaryName, string SourceLabel, decimal OutstandingAmount,
    IReadOnlyList<BankAccountChoice> BankAccounts);

public sealed record BankPaymentValidationResult(Guid BatchId, BankPaymentBatchStatus Status,
    IReadOnlyList<string> Errors, int TotalItems, decimal TotalAmount, string RowVersion);

public sealed record BankPaymentBatchActionRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedRowVersion);

public sealed record CreateBankExportTemplateRequest(
    [Required, StringLength(40, MinimumLength = 2)] string TemplateCode,
    [Required, StringLength(120, MinimumLength = 2)] string BankName,
    [Required] BankPaymentSourceType SourceType,
    [Required] BankExportFileFormat FileFormat,
    [Required, StringLength(32)] string EncodingName,
    [Required, StringLength(40)] string DateFormat,
    [Required, StringLength(40)] string AmountFormat,
    [Required, MinLength(1), MaxLength(32)] IReadOnlyList<BankExportColumnMapping> ColumnMappings,
    [Required] BankResponseColumnMapping ResponseMappings,
    [Required, StringLength(200)] string SpecificationReference,
    [Required, RegularExpression("^[A-Fa-f0-9]{64}$")] string SpecificationSha256,
    [Required, StringLength(500, MinimumLength = 3)] string Reason,
    Guid? TemplateId = null);

public sealed record BankExportColumnMapping([Required, StringLength(32)] string Field,
    [Required, StringLength(80)] string Header, int Order);

public sealed record BankResponseColumnMapping([Required, StringLength(80)] string PaymentReferenceHeader,
    [Required, StringLength(80)] string BankTransactionReferenceHeader,
    [Required, StringLength(80)] string AmountHeader,
    [Required, StringLength(80)] string StatusHeader,
    [StringLength(80)] string? FailureReasonHeader,
    [Required, StringLength(40)] string SuccessValue,
    [Required, StringLength(40)] string FailureValue,
    [Required, StringLength(40)] string ReturnedValue,
    [Required, StringLength(40)] string PendingValue,
    [Required, StringLength(40)] string UncertainValue,
    [StringLength(80)] string? PaymentDateHeader = null,
    [StringLength(40)] string? PaymentDateFormat = null);

public sealed record VerifyBankExportTemplateRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedSha256);

public sealed record BankExportTemplateDetails(Guid Id, string TemplateCode, string BankName,
    Guid VersionId, int VersionNumber, BankPaymentSourceType SourceType, BankExportFileFormat FileFormat,
    bool IsVerified, string? SpecificationReference, string? SpecificationSha256, string? VerifiedBy,
    DateTimeOffset? VerifiedAtUtc, IReadOnlyList<BankExportColumnMapping> ColumnMappings);

public sealed record BankPaymentArtifactDetails(Guid Id, string FileName, string ContentType,
    string Sha256, long LengthBytes, DateTimeOffset CreatedAtUtc, DateTimeOffset ExpiresAtUtc,
    BankPaymentArtifactKind Kind);

public sealed record RecordBankSubmissionRequest([Required, StringLength(120, MinimumLength = 2)] string BankSubmissionReference,
    [StringLength(500)] string? Notes,
    [Required] string ExpectedRowVersion);

public sealed record BankPaymentResponseRowDetails(Guid Id, int RowNumber, string? PaymentReference,
    string? BankTransactionReference, decimal? ConfirmedAmount, BankResponsePaymentStatus Status,
    DateOnly? ConfirmedPaymentDate, BankResponseRowStatus MatchStatus, string? ResolvedPaymentReference,
    string? BeneficiaryName, decimal? ExpectedAmount,
    string? FailureReason);

public sealed record BankPaymentResponseImportDetails(Guid Id, Guid BatchId, Guid ArtifactId,
    BankResponseImportStatus Status, string ImportedBy, DateTimeOffset ImportedAtUtc,
    string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string RowVersion,
    IReadOnlyList<BankPaymentResponseRowDetails> Rows);

public sealed record ReviewBankResponseImportRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedRowVersion);

public sealed record ResolveBankResponseRowRequest([Required] Guid TargetBatchItemId,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);

public sealed record CreateBankPaymentRetryRequest([Required] Guid FailedItemId,
    [Required] Guid BankAccountId,
    [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] Guid IdempotencyKey);

public sealed record BankPaymentDashboardSummary(int DraftBatches, int PendingApprovalBatches,
    int PendingSubmissionBatches, int ReconciliationExceptions, decimal ReservedAmount,
    decimal ConfirmedPaidAmount, decimal FailedAmount);

public sealed record BankPaymentFailureDetails(Guid BatchId, string BatchNumber, Guid ItemId,
    string PaymentReference, BankPaymentSourceType SourceType, BankBeneficiaryType BeneficiaryType,
    Guid BeneficiaryId, string BeneficiaryName,
    decimal Amount, BankPaymentItemStatus Status, string? FailureReason,
    string? BankTransactionReference, DateTimeOffset CreatedAtUtc);

public sealed record BankPaymentBankTotal(string BankName, int AttemptCount, decimal AttemptedAmount,
    decimal ConfirmedPaidAmount, decimal ReservedAmount);

public sealed record BankPaymentHistoryItem(Guid BatchId, string BatchNumber, DateOnly BatchDate,
    BankPaymentSourceType SourceType, Guid ItemId, string PaymentReference, string BeneficiaryName,
    string BankName, string MaskedAccountNumber, decimal Amount, BankPaymentItemStatus Status,
    decimal? ConfirmedAmount, string? BankTransactionReference, DateTimeOffset CreatedAtUtc);

public sealed record BankPaymentHistoryPage(IReadOnlyList<BankPaymentHistoryItem> Items, int Page,
    int PageSize, int TotalCount);

public sealed record BankRetryBatchDetails(Guid BatchId, string BatchNumber, BankPaymentBatchStatus Status);

public sealed record BankPaymentDownload(string FileName, string ContentType, byte[] Content);

public sealed record BankPaymentSettingsDetails(bool RequireMakerChecker,
    bool RequireSeparateResponseReviewer, int ArtifactRetentionDays, string CurrencyCode, string RowVersion);

public sealed record UpdateBankPaymentSettingsRequest(bool RequireMakerChecker,
    bool RequireSeparateResponseReviewer, [Range(1, 3650)] int ArtifactRetentionDays,
    [Required, RegularExpression("^[A-Z]{3}$")] string CurrencyCode, [Required] string ExpectedRowVersion);
