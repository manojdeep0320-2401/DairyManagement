using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IBankPaymentManagementService
{
    Task<IReadOnlyList<BeneficiaryBankAccountDetails>> GetBeneficiariesAsync(BankBeneficiaryType? type, Guid? beneficiaryId, CancellationToken ct);
    Task<IReadOnlyList<BankBeneficiaryChoice>> GetBeneficiaryChoicesAsync(BankBeneficiaryType type, CancellationToken ct);
    Task<BeneficiaryBankAccountDetails> SaveBeneficiaryAccountAsync(Guid? id, UpsertBeneficiaryBankAccountRequest request, CancellationToken ct);
    Task<BeneficiaryBankAccountDetails> ChangeBeneficiaryBankAccountStatusAsync(Guid id, ChangeBankAccountStatusRequest request, CancellationToken ct);
    Task<IReadOnlyList<BeneficiaryBankAccountHistoryDetails>> GetBeneficiaryAccountHistoryAsync(Guid id, CancellationToken ct);
    Task<BankPaymentBatchPage> SearchBatchesAsync(BankPaymentBatchStatus? status, BankPaymentSourceType? sourceType, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<BankPayableOption>> GetEligiblePayablesAsync(BankPaymentSourceType sourceType, CancellationToken ct);
    Task<BankPaymentBatchDetails> CreateBatchAsync(CreateBankPaymentBatchRequest request, CancellationToken ct);
    Task<BankPaymentBatchDetails?> GetBatchAsync(Guid id, CancellationToken ct);
    Task<BankPaymentValidationResult> ValidateBatchAsync(Guid id, string expectedRowVersion, CancellationToken ct);
    Task<BankPaymentBatchDetails> RequestApprovalAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct);
    Task<BankPaymentBatchDetails> ApproveBatchAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct);
    Task<BankPaymentBatchDetails> RejectBatchAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct);
    Task<BankPaymentBatchDetails> CancelBatchAsync(Guid id, BankPaymentBatchActionRequest request, CancellationToken ct);
    Task<IReadOnlyList<BankExportTemplateDetails>> GetTemplatesAsync(CancellationToken ct);
    Task<BankExportTemplateDetails> CreateTemplateAsync(CreateBankExportTemplateRequest request, CancellationToken ct);
    Task<BankExportTemplateDetails> VerifyTemplateAsync(Guid versionId, VerifyBankExportTemplateRequest request, string fileName, Stream evidence, CancellationToken ct);
    Task<BankPaymentArtifactDetails> ExportBatchAsync(Guid batchId, Guid templateVersionId, string expectedRowVersion, CancellationToken ct);
    Task<BankPaymentDownload?> DownloadArtifactAsync(Guid artifactId, CancellationToken ct);
    Task<BankPaymentBatchDetails> RecordSubmissionAsync(Guid batchId, RecordBankSubmissionRequest request, CancellationToken ct);
    Task<BankPaymentResponseImportDetails> ImportResponseAsync(Guid batchId, Guid templateVersionId, string fileName, Stream content, CancellationToken ct);
    Task<BankPaymentResponseImportDetails?> GetResponseImportAsync(Guid importId, CancellationToken ct);
    Task<BankPaymentResponseImportDetails> ResolveResponseRowAsync(Guid importId, Guid responseRowId,
        ResolveBankResponseRowRequest request, CancellationToken ct);
    Task<BankPaymentResponseImportDetails> ConfirmLateSuccessAsync(Guid importId, Guid responseRowId,
        ReviewBankResponseImportRequest request, CancellationToken ct);
    Task<BankPaymentResponseImportDetails> ReconcileResponseAsync(Guid importId, ReviewBankResponseImportRequest request, CancellationToken ct);
    Task<BankPaymentBatchDetails> RetryFailedItemAsync(CreateBankPaymentRetryRequest request, CancellationToken ct);
    Task<BankPaymentBatchDetails?> GetRetryBatchForFailedItemAsync(Guid failedItemId, CancellationToken ct);
    Task<BankPaymentDashboardSummary> GetDashboardSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<BankPaymentFailureDetails>> GetFailuresAsync(int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<BankPaymentBankTotal>> GetBankTotalsAsync(CancellationToken ct);
    Task<BankPaymentHistoryPage> GetPaymentHistoryAsync(BankPaymentSourceType? sourceType, BankPaymentItemStatus? status,
        int page, int pageSize, CancellationToken ct);
    Task<BankPaymentSettingsDetails> GetSettingsAsync(CancellationToken ct);
    Task<BankPaymentSettingsDetails> UpdateSettingsAsync(UpdateBankPaymentSettingsRequest request, CancellationToken ct);
}
