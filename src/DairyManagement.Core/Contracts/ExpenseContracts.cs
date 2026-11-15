using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record ExpenseCategoryDetails(Guid Id, string CategoryCode, string Name, Guid? ParentCategoryId,
    bool IsActive, string RowVersion);
public sealed record CreateExpenseCategoryRequest([Required, StringLength(32)] string CategoryCode,
    [Required, StringLength(100, MinimumLength = 2)] string Name, Guid? ParentCategoryId = null);
public sealed record UpdateExpenseCategoryRequest([Required, StringLength(100, MinimumLength = 2)] string Name,
    bool IsActive, [Required] string ExpectedRowVersion);
public sealed record ExpenseVendorDetails(Guid Id, string SupplierCode, string Name, string? Phone,
    string? TaxRegistrationNumber, bool IsActive);
public sealed record CreateExpenseVendorRequest([Required, StringLength(40)] string SupplierCode,
    [Required, StringLength(160, MinimumLength = 2)] string Name, [StringLength(32)] string? Phone,
    [StringLength(500)] string? Address, [StringLength(32)] string? TaxRegistrationNumber);
public sealed record ExpenseVehicleDetails(Guid Id, string VehicleCode, string RegistrationNumber,
    string? Description, bool IsActive, string RowVersion);
public sealed record CreateExpenseVehicleRequest([Required, StringLength(32)] string VehicleCode,
    [Required, StringLength(32)] string RegistrationNumber, [StringLength(160)] string? Description);
public sealed record ExpenseAllocationRequest(Guid? CentreId, Guid? RouteId, Guid? VehicleId,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal AllocatedAmount);
public sealed record ExpenseAllocationDetails(Guid Id, Guid? CentreId, string? CentreCode, Guid? RouteId,
    string? RouteName, Guid? VehicleId, string? VehicleCode, decimal AllocatedAmount);
public sealed record CreateDairyExpenseRequest(Guid IdempotencyKey, DateOnly ExpenseDate, Guid CategoryId,
    Guid? VendorId, [StringLength(1000)] string? Description,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal AmountBeforeTax,
    [Range(typeof(decimal), "0", "9999999999999999.99")] decimal TaxAmount,
    [Required, MinLength(1)] IReadOnlyList<ExpenseAllocationRequest> Allocations);
public sealed record UpdateDairyExpenseRequest(DateOnly ExpenseDate, Guid CategoryId, Guid? VendorId,
    [StringLength(1000)] string? Description,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal AmountBeforeTax,
    [Range(typeof(decimal), "0", "9999999999999999.99")] decimal TaxAmount,
    [Required, MinLength(1)] IReadOnlyList<ExpenseAllocationRequest> Allocations,
    [Required] string ExpectedRowVersion);
public sealed record ExpensePaymentDetails(Guid Id, Guid ExpenseId, DateOnly PaymentDate, decimal Amount,
    ExpensePaymentMethod Method, string? PaymentReference, decimal ReversedAmount, string RecordedBy,
    DateTimeOffset CreatedAtUtc);
public sealed record ExpenseAdjustmentDetails(Guid Id, Guid ExpenseId, ExpenseAdjustmentKind Kind,
    decimal Amount, string Reason, ExpenseAdjustmentStatus Status, string RequestedBy, DateTimeOffset RequestedAtUtc,
    string? ReviewedBy, DateTimeOffset? ReviewedAtUtc, string RowVersion);
public sealed record ExpenseAttachmentDetails(Guid Id, string FileName, string ContentType, long LengthBytes,
    ExpenseDocumentScanStatus ScanStatus, string UploadedBy, DateTimeOffset UploadedAtUtc);
public sealed record ExpenseApprovalHistoryDetails(Guid Id, DairyExpenseStatus FromStatus, DairyExpenseStatus ToStatus,
    string? Reason, bool WasOverBudget, string? BudgetSnapshotJson, string PerformedBy, DateTimeOffset PerformedAtUtc);
public sealed record DairyExpenseListItem(Guid Id, string ExpenseNumber, DateOnly ExpenseDate, string Category,
    string? Vendor, string? Description, decimal AmountBeforeTax, decimal TaxAmount, decimal TotalAmount,
    decimal PaidAmount, decimal OutstandingAmount, ExpensePaymentStatus? PaymentStatus, DairyExpenseStatus Status,
    Guid? CentreId, string? CentreCode, Guid? RouteId, string? RouteName, string? VehicleCode);
public sealed record DairyExpenseDetails(Guid Id, string ExpenseNumber, DateOnly ExpenseDate, Guid CategoryId,
    string Category, Guid? VendorId, string? Vendor, string? Description, decimal AmountBeforeTax, decimal TaxAmount,
    decimal TotalAmount, decimal PaidAmount, decimal OutstandingAmount, ExpensePaymentStatus? PaymentStatus,
    DairyExpenseStatus Status, string SourceType, string? RowVersion, string CreatedBy, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ExpenseAllocationDetails> Allocations, IReadOnlyList<ExpensePaymentDetails> Payments,
    IReadOnlyList<ExpenseAdjustmentDetails> Adjustments, IReadOnlyList<ExpenseAttachmentDetails> Attachments,
    IReadOnlyList<ExpenseApprovalHistoryDetails> ApprovalHistory);
public sealed record ExpensePage(IReadOnlyList<DairyExpenseListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record SubmitExpenseRequest([Required] string ExpectedRowVersion);
public sealed record ApproveExpenseRequest([StringLength(500, MinimumLength = 3)] string? Reason,
    [Required] string ExpectedRowVersion);
public sealed record RejectExpenseRequest([Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedRowVersion);
public sealed record CreateExpenseAdjustmentRequest(ExpenseAdjustmentKind Kind,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record ReviewExpenseAdjustmentRequest(bool Approve, [Required, StringLength(500, MinimumLength = 3)] string Reason,
    [Required] string ExpectedRowVersion);
public sealed record RecordExpensePaymentRequest(Guid IdempotencyKey, DateOnly PaymentDate,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount, ExpensePaymentMethod Method,
    [StringLength(120)] string? PaymentReference);
public sealed record ReverseExpensePaymentRequest(Guid IdempotencyKey,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
    [Required, StringLength(500, MinimumLength = 3)] string Reason);
public sealed record ExpenseDashboardSummary(int DraftCount, int PendingApprovalCount, int ApprovedCount,
    decimal ApprovedAmount, decimal PaidAmount, decimal OutstandingAmount, decimal PendingAmount,
    int OverBudgetCount);
public sealed record CreateRecurringExpenseRequest([Required, StringLength(100)] string Name,
    ExpenseScheduleFrequency Frequency, [Range(1, 12)] int Interval, [Range(1, 31)] int? DayOfMonth,
    DateOnly StartsOn, DateOnly? EndsOn, Guid CategoryId, Guid? VendorId,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal AmountBeforeTaxEstimate,
    [Range(typeof(decimal), "0", "9999999999999999.99")] decimal TaxAmountEstimate,
    [StringLength(1000)] string? Description, Guid? CentreId, Guid? RouteId, Guid? VehicleId);
public sealed record RecurringExpenseScheduleDetails(Guid Id, string Name, ExpenseScheduleFrequency Frequency,
    int Interval, int? DayOfMonth, DateOnly StartsOn, DateOnly? EndsOn, DateOnly NextOccurrenceDate,
    Guid CategoryId, string Category, Guid? VendorId, string? Vendor, decimal AmountBeforeTaxEstimate,
    decimal TaxAmountEstimate, bool IsPaused, string RowVersion);
public sealed record ExpenseBudgetLineRequest(Guid CategoryId, Guid? CentreId,
    [Range(typeof(decimal), "0", "9999999999999999.99")] decimal BudgetAmount);
public sealed record CreateExpenseBudgetRequest(int Year, [Range(1, 12)] int Month,
    [Required, MinLength(1)] IReadOnlyList<ExpenseBudgetLineRequest> Lines);
public sealed record ExpenseBudgetLineDetails(Guid Id, Guid CategoryId, string Category, Guid? CentreId,
    string? CentreCode, decimal BudgetAmount, decimal ApprovedActual, decimal PendingReserved,
    decimal AvailableAmount, decimal Variance);
public sealed record ExpenseBudgetDetails(Guid Id, int Year, int Month, ExpenseBudgetStatus Status,
    int RevisionNumber, string RowVersion, IReadOnlyList<ExpenseBudgetLineDetails> Lines);
public sealed record ExpenseReportSummary(DateOnly From, DateOnly To, decimal ApprovedExpenses, decimal PaidAmount,
    decimal OutstandingAmount, decimal PendingApprovalAmount, decimal EligibleMilkLitres,
    decimal? ExpensePerLitre, bool IsFinalized, DateTimeOffset GeneratedAtUtc);
public sealed record ExpenseCategoryReportRow(Guid CategoryId, string Category, decimal ApprovedAmount,
    decimal PaidAmount, decimal OutstandingAmount, decimal BudgetAmount, decimal Variance);
public sealed record ExpensePeriodFinalizationDetails(Guid Id, DateOnly FromDate, DateOnly ToDate,
    Guid? CentreId, decimal ApprovedExpenseAmount, decimal PaidAmount, decimal PendingApprovalAmount,
    decimal EligibleMilkLitres, decimal? ExpensePerLitre,
    string SourceHash, string FinalizedBy, DateTimeOffset FinalizedAtUtc);
public sealed record FinalizeExpenseReportRequest(DateOnly FromDate, DateOnly ToDate, Guid? CentreId);
public sealed record TenantExpenseSettingsDetails(decimal? ManagerApprovalLimit, bool AllowSelfApproval,
    bool RequirePaymentReference, string TimeZoneId, string RowVersion);
public sealed record UpdateTenantExpenseSettingsRequest(decimal? ManagerApprovalLimit, bool AllowSelfApproval,
    bool RequirePaymentReference, [Required, StringLength(100)] string TimeZoneId, [Required] string ExpectedRowVersion);
public sealed record ExpenseReceiptPolicyDetails(Guid Id, Guid? CategoryId, bool AlwaysRequireReceipt,
    decimal? ReceiptRequiredAtOrAboveAmount, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string RowVersion);
public sealed record CreateExpenseReceiptPolicyRequest(Guid? CategoryId, bool AlwaysRequireReceipt,
    [Range(typeof(decimal), "0", "9999999999999999.99")] decimal? ReceiptRequiredAtOrAboveAmount,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo);
public sealed record UpdateExpenseBudgetRequest(int Year, int Month,
    [Required, MinLength(1)] IReadOnlyList<ExpenseBudgetLineRequest> Lines,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, string? ExpectedRowVersion = null);
