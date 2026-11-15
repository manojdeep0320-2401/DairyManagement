using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IExpenseManagementService
{
    Task<ExpenseDashboardSummary> GetDashboardAsync(CancellationToken ct);
    Task<TenantExpenseSettingsDetails> GetSettingsAsync(CancellationToken ct);
    Task<TenantExpenseSettingsDetails> UpdateSettingsAsync(UpdateTenantExpenseSettingsRequest request, CancellationToken ct);
    Task<IReadOnlyList<ExpenseReceiptPolicyDetails>> GetReceiptPoliciesAsync(CancellationToken ct);
    Task<ExpenseReceiptPolicyDetails> CreateReceiptPolicyAsync(CreateExpenseReceiptPolicyRequest request, CancellationToken ct);
    Task<IReadOnlyList<ExpenseCategoryDetails>> GetCategoriesAsync(CancellationToken ct);
    Task<ExpenseCategoryDetails> CreateCategoryAsync(CreateExpenseCategoryRequest request, CancellationToken ct);
    Task<ExpenseCategoryDetails> UpdateCategoryAsync(Guid id, UpdateExpenseCategoryRequest request, CancellationToken ct);
    Task<IReadOnlyList<ExpenseVendorDetails>> GetVendorsAsync(string? search, CancellationToken ct);
    Task<ExpenseVendorDetails> CreateVendorAsync(CreateExpenseVendorRequest request, CancellationToken ct);
    Task<IReadOnlyList<ExpenseVehicleDetails>> GetVehiclesAsync(CancellationToken ct);
    Task<ExpenseVehicleDetails> CreateVehicleAsync(CreateExpenseVehicleRequest request, CancellationToken ct);
    Task<ExpensePage> SearchExpensesAsync(DateOnly? from, DateOnly? to, Guid? categoryId, Guid? centreId,
        Guid? routeId, Guid? vehicleId, DairyExpenseStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<DairyExpenseDetails?> GetExpenseAsync(Guid id, CancellationToken ct);
    Task<DairyExpenseDetails> CreateExpenseAsync(CreateDairyExpenseRequest request, CancellationToken ct);
    Task<DairyExpenseDetails> UpdateDraftExpenseAsync(Guid id, UpdateDairyExpenseRequest request, CancellationToken ct);
    Task<DairyExpenseDetails> SubmitExpenseAsync(Guid id, SubmitExpenseRequest request, CancellationToken ct);
    Task<DairyExpenseDetails> ApproveExpenseAsync(Guid id, ApproveExpenseRequest request, CancellationToken ct);
    Task<DairyExpenseDetails> RejectExpenseAsync(Guid id, RejectExpenseRequest request, CancellationToken ct);
    Task<ExpensePaymentDetails> RecordPaymentAsync(Guid expenseId, RecordExpensePaymentRequest request, CancellationToken ct);
    Task<ExpensePaymentDetails> ReversePaymentAsync(Guid paymentId, ReverseExpensePaymentRequest request, CancellationToken ct);
    Task<ExpenseAdjustmentDetails> CreateAdjustmentAsync(Guid expenseId, CreateExpenseAdjustmentRequest request, CancellationToken ct);
    Task<ExpenseAdjustmentDetails> ReviewAdjustmentAsync(Guid id, ReviewExpenseAdjustmentRequest request, CancellationToken ct);
    Task<ExpenseAttachmentDetails> AddAttachmentAsync(Guid expenseId, string fileName, string contentType,
        Stream content, long length, CancellationToken ct);
    Task<ExpenseDocumentContent?> GetAttachmentAsync(Guid attachmentId, CancellationToken ct);
    Task<IReadOnlyList<RecurringExpenseScheduleDetails>> GetRecurringSchedulesAsync(CancellationToken ct);
    Task<RecurringExpenseScheduleDetails> CreateRecurringScheduleAsync(CreateRecurringExpenseRequest request, CancellationToken ct);
    Task<RecurringExpenseScheduleDetails> SetRecurringSchedulePausedAsync(Guid id, bool paused, string expectedRowVersion, CancellationToken ct);
    Task<int> GenerateDueRecurringDraftsAsync(CancellationToken ct);
    Task<ExpenseBudgetDetails?> GetBudgetAsync(int year, int month, CancellationToken ct);
    Task<ExpenseBudgetDetails> CreateOrReviseBudgetAsync(UpdateExpenseBudgetRequest request, CancellationToken ct);
    Task<ExpenseBudgetDetails> ApproveBudgetAsync(Guid id, string reason, string expectedRowVersion, CancellationToken ct);
    Task<ExpenseReportSummary> GetSummaryReportAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct);
    Task<IReadOnlyList<ExpenseCategoryReportRow>> GetCategoryReportAsync(DateOnly from, DateOnly to, CancellationToken ct);
    Task<byte[]> ExportExpensesCsvAsync(DateOnly from, DateOnly to, CancellationToken ct);
    Task<ExpensePeriodFinalizationDetails> FinalizeReportAsync(FinalizeExpenseReportRequest request, CancellationToken ct);
}

public sealed record ExpenseDocumentContent(byte[] Content, string FileName, string ContentType);

public interface IExpenseDocumentStorage
{
    Task<string> StoreAsync(Guid tenantId, Guid expenseId, Guid attachmentId, Stream content, CancellationToken ct);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct);
}

public interface IExpenseMalwareScanner
{
    Task<ExpenseDocumentScanStatus> ScanAsync(Stream content, CancellationToken ct);
}
