namespace DairyManagement.Core.Entities;

public enum BankBeneficiaryType { Farmer = 1, Worker = 2 }
public enum BankAccountType { Savings = 1, Current = 2, Other = 3 }
public enum BankAccountVerificationStatus { Unverified = 1, FormatValidated = 2, ProviderVerified = 3, Rejected = 4 }
public enum BankPaymentSourceType { FarmerSettlement = 1, WorkerPayroll = 2 }
public enum BankPaymentBatchStatus { Draft = 1, ValidationFailed = 2, Validated = 3, PendingApproval = 4, Rejected = 5, Approved = 6, Exported = 7, SubmittedToBank = 8, PartiallyReconciled = 9, Reconciled = 10, Cancelled = 11 }
public enum BankPaymentItemStatus { Reserved = 1, Exported = 2, Submitted = 3, Pending = 4, Uncertain = 5, Succeeded = 6, Failed = 7, Returned = 8, Cancelled = 9 }
public enum BankPaymentReservationStatus { Active = 1, Consumed = 2, Released = 3 }
public enum BankExportFileFormat { Csv = 1, Xlsx = 2 }
public enum BankPaymentArtifactKind { Export = 1, Response = 2, TemplateEvidence = 3 }
public enum BankResponsePaymentStatus { Success = 1, Failed = 2, Returned = 3, Pending = 4, Uncertain = 5 }
public enum BankResponseImportStatus { Staged = 1, PartiallyMatched = 2, ReadyForReview = 3, Reconciled = 4, Rejected = 5 }
public enum BankResponseRowStatus { Matched = 1, Unmatched = 2, Ambiguous = 3, Duplicate = 4, Reconciled = 5, Rejected = 6 }

public sealed class BeneficiaryBankAccount : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public BankBeneficiaryType BeneficiaryType { get; set; }
    public Guid BeneficiaryId { get; set; }
    public required string AccountHolderName { get; set; }
    public required string BankName { get; set; }
    public required string AccountNumberEncrypted { get; set; }
    public required string AccountNumberLast4 { get; set; }
    public required string IFSC { get; set; }
    public BankAccountType AccountType { get; set; }
    public bool IsPrimary { get; set; }
    public BankAccountVerificationStatus VerificationStatus { get; set; } = BankAccountVerificationStatus.Unverified;
    public bool IsActive { get; set; } = true;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BeneficiaryBankAccountHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BankAccountId { get; set; }
    public Guid BeneficiaryId { get; set; }
    public BankBeneficiaryType BeneficiaryType { get; set; }
    public required string Action { get; set; }
    public required string MaskedSnapshotJson { get; set; }
    public required string Reason { get; set; }
    public required string ChangedBy { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TenantBankPaymentSettings : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public bool RequireMakerChecker { get; set; } = true;
    public bool RequireSeparateResponseReviewer { get; set; } = true;
    public int ArtifactRetentionDays { get; set; } = 365;
    public string CurrencyCode { get; set; } = "INR";
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BankPaymentBatch : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string BatchNumber { get; set; }
    public Guid IdempotencyKey { get; set; }
    public BankPaymentSourceType SourceType { get; set; }
    public Guid? BankExportTemplateVersionId { get; set; }
    public DateOnly BatchDate { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public BankPaymentBatchStatus Status { get; set; } = BankPaymentBatchStatus.Draft;
    public int TotalItems { get; set; }
    public decimal TotalAmount { get; set; }
    public string ValidationErrorsJson { get; set; } = "[]";
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? RejectedBy { get; set; }
    public DateTimeOffset? RejectedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset? ExportedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BankPaymentBatchItem : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public BankPaymentSourceType SourceType { get; set; }
    public Guid SourceRecordId { get; set; }
    public Guid? FarmerSettlementId { get; set; }
    public Guid? WorkerPayrollPeriodId { get; set; }
    public Guid? WorkerPayrollLineId { get; set; }
    public Guid BankAccountId { get; set; }
    public BankBeneficiaryType BeneficiaryType { get; set; }
    public Guid BeneficiaryId { get; set; }
    public required string BeneficiaryNameSnapshot { get; set; }
    public required string AccountNumberEncryptedSnapshot { get; set; }
    public required string AccountLast4Snapshot { get; set; }
    public required string BankNameSnapshot { get; set; }
    public required string IFSCSnapshot { get; set; }
    public decimal Amount { get; set; }
    public required string PaymentReference { get; set; }
    public Guid SourcePaymentIdempotencyKey { get; set; }
    public BankPaymentItemStatus Status { get; set; } = BankPaymentItemStatus.Reserved;
    public BankPaymentReservationStatus ReservationStatus { get; set; } = BankPaymentReservationStatus.Active;
    public string? FailureReason { get; set; }
    public string? BankTransactionReference { get; set; }
    public decimal? ConfirmedAmount { get; set; }
    public Guid? SourcePaymentId { get; set; }
    public Guid? RetryOfItemId { get; set; }
    public string? RetryReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BankPaymentApprovalHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public required string Action { get; set; }
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public required string ActorId { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BankExportTemplate : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string TemplateCode { get; set; }
    public required string BankName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
}

public sealed class BankExportTemplateVersion : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid TemplateId { get; set; }
    public int VersionNumber { get; set; }
    public BankPaymentSourceType SourceType { get; set; }
    public BankExportFileFormat FileFormat { get; set; }
    public string EncodingName { get; set; } = "utf-8";
    public string DateFormat { get; set; } = "yyyy-MM-dd";
    public string AmountFormat { get; set; } = "0.00";
    public required string ColumnMappingsJson { get; set; }
    public required string ResponseMappingsJson { get; set; }
    public required string SpecificationSha256 { get; set; }
    public required string SpecificationReference { get; set; }
    public bool IsVerified { get; set; }
    public Guid? EvidenceArtifactId { get; set; }
    public string? VerifiedBy { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BankPaymentArtifact : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid? BatchId { get; set; }
    public BankPaymentArtifactKind Kind { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public required string StorageKey { get; set; }
    public required string Sha256 { get; set; }
    public long LengthBytes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public sealed class BankSubmissionRecord : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public required string BankSubmissionReference { get; set; }
    public required string SubmittedBy { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Notes { get; set; }
}

public sealed class BankPaymentResponseImport : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public Guid ArtifactId { get; set; }
    public BankResponseImportStatus Status { get; set; } = BankResponseImportStatus.Staged;
    public required string ImportedBy { get; set; }
    public DateTimeOffset ImportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BankPaymentResponseRow : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ImportId { get; set; }
    public int RowNumber { get; set; }
    public required string RowSha256 { get; set; }
    public string? PaymentReference { get; set; }
    public string? ResolvedPaymentReference { get; set; }
    public string? BankTransactionReference { get; set; }
    public decimal? ConfirmedAmount { get; set; }
    public DateOnly? ConfirmedPaymentDate { get; set; }
    public BankResponsePaymentStatus Status { get; set; }
    public BankResponseRowStatus MatchStatus { get; set; }
    public Guid? BatchItemId { get; set; }
    public string? FailureReason { get; set; }
    public required string RawRowEncryptedJson { get; set; }
}

public sealed class BankPaymentReconciliation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BatchItemId { get; set; }
    public Guid ResponseRowId { get; set; }
    public BankResponsePaymentStatus Result { get; set; }
    public decimal? ConfirmedAmount { get; set; }
    public string? BankTransactionReference { get; set; }
    public required string ReconciledBy { get; set; }
    public DateTimeOffset ReconciledAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string ReviewReason { get; set; }
    public Guid? SourcePaymentId { get; set; }
}

public sealed class BankPaymentLateConfirmation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BatchItemId { get; set; }
    public Guid ResponseRowId { get; set; }
    public decimal ConfirmedAmount { get; set; }
    public required string BankTransactionReference { get; set; }
    public DateOnly ConfirmedPaymentDate { get; set; }
    public Guid SourcePaymentId { get; set; }
    public required string ApprovedBy { get; set; }
    public DateTimeOffset ApprovedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string Reason { get; set; }
}
