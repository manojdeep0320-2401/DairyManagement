namespace DairyManagement.Core.Entities;

public enum DairyExpenseStatus { Draft = 1, PendingApproval = 2, Approved = 3, Rejected = 4, Cancelled = 5 }
public enum ExpensePaymentMethod { Cash = 1, Upi = 2, BankTransfer = 3, Other = 4 }
public enum ExpensePaymentStatus { Unpaid = 1, PartiallyPaid = 2, Paid = 3 }
public enum ExpenseAdjustmentStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }
public enum ExpenseAdjustmentKind { Increase = 1, Decrease = 2 }
public enum ExpenseScheduleFrequency { Weekly = 1, Monthly = 2, Quarterly = 3, Annual = 4 }
public enum ExpenseBudgetStatus { Draft = 1, Approved = 2 }
public enum ExpenseDocumentScanStatus { Pending = 1, Clean = 2, Infected = 3, ScanUnavailable = 4 }

public sealed class TenantExpenseSettings : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public decimal? ManagerApprovalLimit { get; set; }
    public bool AllowSelfApproval { get; set; }
    public bool RequirePaymentReference { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Kolkata";
    public required string UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpenseCategory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string CategoryCode { get; set; }
    public required string Name { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpenseVehicle : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string VehicleCode { get; set; }
    public required string RegistrationNumber { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DairyExpense : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string ExpenseNumber { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? VendorId { get; set; }
    public string? Description { get; set; }
    public decimal AmountBeforeTax { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public DairyExpenseStatus Status { get; set; } = DairyExpenseStatus.Draft;
    public Guid IdempotencyKey { get; set; }
    public string SourceType { get; set; } = "Manual";
    public Guid? SourceReferenceId { get; set; }
    public Guid? RecurringScheduleId { get; set; }
    public DateOnly? RecurringOccurrenceDate { get; set; }
    public string? ApprovedBudgetSnapshotJson { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpenseAllocation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ExpenseId { get; set; }
    public Guid? CentreId { get; set; }
    public Guid? RouteId { get; set; }
    public Guid? VehicleId { get; set; }
    public decimal AllocatedAmount { get; set; }
}

public sealed class ExpenseApprovalHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ExpenseId { get; set; }
    public DairyExpenseStatus FromStatus { get; set; }
    public DairyExpenseStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    public bool WasOverBudget { get; set; }
    public string? BudgetSnapshotJson { get; set; }
    public required string PerformedBy { get; set; }
    public DateTimeOffset PerformedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ExpenseAdjustment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ExpenseId { get; set; }
    public ExpenseAdjustmentKind Kind { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public ExpenseAdjustmentStatus Status { get; set; } = ExpenseAdjustmentStatus.PendingApproval;
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpensePayment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ExpenseId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public ExpensePaymentMethod Method { get; set; }
    public string? PaymentReference { get; set; }
    public required string RecordedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpensePaymentReversal : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public required string ReversedBy { get; set; }
    public DateTimeOffset ReversedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ExpenseAttachment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ExpenseId { get; set; }
    public required string StorageKey { get; set; }
    public required string OriginalFileName { get; set; }
    public required string ContentType { get; set; }
    public long LengthBytes { get; set; }
    public required string Sha256 { get; set; }
    public ExpenseDocumentScanStatus ScanStatus { get; set; } = ExpenseDocumentScanStatus.Pending;
    public required string UploadedBy { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpenseReceiptPolicy : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid? CategoryId { get; set; }
    public decimal? ReceiptRequiredAtOrAboveAmount { get; set; }
    public bool AlwaysRequireReceipt { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public required string ChangedBy { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class RecurringExpenseSchedule : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public ExpenseScheduleFrequency Frequency { get; set; }
    public int Interval { get; set; } = 1;
    public int? DayOfMonth { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public DateOnly NextOccurrenceDate { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? VendorId { get; set; }
    public decimal AmountBeforeTaxEstimate { get; set; }
    public decimal TaxAmountEstimate { get; set; }
    public string? Description { get; set; }
    public Guid? CentreId { get; set; }
    public Guid? RouteId { get; set; }
    public Guid? VehicleId { get; set; }
    public bool IsPaused { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class RecurringExpenseOccurrence : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ScheduleId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public Guid ExpenseId { get; set; }
    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ExpenseBudget : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public ExpenseBudgetStatus Status { get; set; } = ExpenseBudgetStatus.Draft;
    public int RevisionNumber { get; set; } = 1;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExpenseBudgetLine : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BudgetId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? CentreId { get; set; }
    public decimal BudgetAmount { get; set; }
}

public sealed class ExpenseBudgetRevision : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BudgetId { get; set; }
    public int RevisionNumber { get; set; }
    public required string SnapshotJson { get; set; }
    public required string Reason { get; set; }
    public required string ChangedBy { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ExpenseReportFinalization : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public Guid? CentreId { get; set; }
    public decimal ApprovedExpenseAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal PendingApprovalAmount { get; set; }
    public decimal EligibleMilkLitres { get; set; }
    public decimal? ExpensePerLitre { get; set; }
    public required string ReportSnapshotJson { get; set; }
    public required string SourceHash { get; set; }
    public required string FinalizedBy { get; set; }
    public DateTimeOffset FinalizedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
