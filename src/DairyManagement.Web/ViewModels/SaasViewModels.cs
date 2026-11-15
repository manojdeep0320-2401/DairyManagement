using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class TenantRegistrationViewModel
{
    [Required, StringLength(160, MinimumLength = 2)] public string DairyName { get; set; } = "";
    [Required, RegularExpression("^[A-Za-z0-9-]{3,20}$")] public string TenantCode { get; set; } = "";
    [Required, StringLength(160, MinimumLength = 2)] public string OwnerName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string OwnerEmail { get; set; } = "";
    [Required, Phone, StringLength(32)] public string MobileNumber { get; set; } = "";
    [StringLength(500)] public string? Address { get; set; }
    [StringLength(120)] public string? Village { get; set; }
    [StringLength(120)] public string? District { get; set; }
    [StringLength(120)] public string? State { get; set; }
    [Required, StringLength(80, MinimumLength = 16)] public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
}

public sealed class FinishTenantSignupViewModel
{
    public Guid RequestId { get; set; }
    [Required, StringLength(80)] public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
    [Required, MinLength(12), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
}

public sealed class CheckoutPageViewModel
{
    public DairyManagement.Core.Contracts.SubscriptionCheckoutResult Checkout { get; set; } = default!;
    public string? StatusMessage { get; set; }
}

public sealed class TenantBillingViewModel
{
    public DairyManagement.Core.Contracts.TenantBillingPage Billing { get; set; } = default!;
    public DairyManagement.Core.Contracts.PlanCatalog Catalog { get; set; } = default!;
}

public sealed class PlatformPlanVersionViewModel
{
    [Required] public string PlanCode { get; set; } = "BASIC";
    [Range(0.01, 100000000)] public decimal MonthlyPrice { get; set; }
    [Range(0.01, 100000000)] public decimal YearlyPrice { get; set; }
    [Required, StringLength(3, MinimumLength = 3)] public string CurrencyCode { get; set; } = "INR";
    public DateTimeOffset EffectiveFromUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool Publish { get; set; }
    [Required] public string FeatureLines { get; set; } = "";
    [Required] public string LimitLines { get; set; } = "";
}

public sealed class PlatformRevenueViewModel
{
    public DairyManagement.Core.Contracts.PlatformSaasOverview Overview { get; set; } = default!;
    public DateTimeOffset FromUtc { get; set; }
    public DateTimeOffset ToUtc { get; set; }
}

public sealed class PlatformEntitlementOverrideViewModel
{
    [Required] public Guid TenantId { get; set; }
    [Required] public string FeatureLines { get; set; } = "";
    [Required] public string LimitLines { get; set; } = "";
    [Required] public DateTimeOffset EffectiveToUtc { get; set; }
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
    public IReadOnlyList<(Guid Id, string DairyName, string TenantCode)> Tenants { get; set; } = [];
    public IReadOnlyList<TenantEntitlementSnapshot> RecentOverrides { get; set; } = [];
}

public sealed class PlatformAdjustmentsViewModel
{
    [Required] public Guid TenantId { get; set; }
    public SubscriptionAdjustmentType Type { get; set; }
    [Range(0.01, 100000000)] public decimal Amount { get; set; }
    [Required, StringLength(100, MinimumLength = 16)] public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
    public string ReviewReason { get; set; } = "";
    public IReadOnlyList<(Guid Id, string DairyName, string TenantCode)> Tenants { get; set; } = [];
    public IReadOnlyList<PlatformAdjustmentItem> Adjustments { get; set; } = [];
}
