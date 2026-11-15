using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class ExpenseListViewModel
{
    public ExpenseDashboardSummary Dashboard { get; set; } = new(0, 0, 0, 0, 0, 0, 0, 0);
    public ExpensePage Page { get; set; } = new([], 1, 25, 0);
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public DairyExpenseStatus? Status { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
}

public sealed class ExpenseCreateViewModel
{
    public Guid? Id { get; set; }
    public string? ExpectedRowVersion { get; set; }
    public DateOnly ExpenseDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Required] public Guid CategoryId { get; set; }
    public Guid? VendorId { get; set; }
    [StringLength(1000)] public string? Description { get; set; }
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] public decimal AmountBeforeTax { get; set; }
    [Range(typeof(decimal), "0", "9999999999999999.99")] public decimal TaxAmount { get; set; }
    public Guid? CentreId { get; set; }
    public Guid? RouteId { get; set; }
    public Guid? VehicleId { get; set; }
}

public sealed class ExpenseReportViewModel
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public Guid? CentreId { get; set; }
    public ExpenseReportSummary? Summary { get; set; }
    public IReadOnlyList<ExpenseCategoryReportRow> Categories { get; set; } = [];
}

public sealed class ExpenseSettingsViewModel
{
    public TenantExpenseSettingsDetails Settings { get; set; } = new(null, false, false, "Asia/Kolkata", "");
    public IReadOnlyList<ExpenseReceiptPolicyDetails> Policies { get; set; } = [];
    public IReadOnlyList<ExpenseCategoryDetails> Categories { get; set; } = [];
}
