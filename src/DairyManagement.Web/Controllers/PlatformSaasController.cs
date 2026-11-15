using System.Globalization;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.PlatformAdmin)]
public sealed class PlatformSaasController(IPlatformSaasService platform, ApplicationDbContext db,
    ISecurityComplianceService security) : Controller
{
    [HttpGet]
    public async Task<IActionResult> SupportAccess(CancellationToken ct)
    {
        ViewBag.Tenants = await db.Tenants.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DairyName)
            .Select(x => new ValueTuple<Guid, string, string>(x.Id, x.DairyName, x.TenantCode)).ToListAsync(ct);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestSupportAccess(CreatePlatformSupportAccessCommand command, CancellationToken ct)
    {
        try
        {
            var id = await security.RequestPlatformSupportAccessAsync(command, ct);
            TempData["Success"] = $"Support request {id:N} sent to the dairy Owner. Approval opens a 30-minute read-only summary session.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(SupportAccess));
    }

    [HttpGet]
    public async Task<IActionResult> SupportTenantSummary(Guid id, CancellationToken ct)
    {
        try { return View(await security.GetPlatformSupportTenantSummaryAsync(id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpGet]
    public async Task<IActionResult> ProvisioningRequests(CancellationToken ct)
        => View(await platform.GetProvisioningRequestsAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewProvisioningRequest(ProvisioningReviewRequest request, CancellationToken ct)
    {
        try
        {
            await platform.ReviewProvisioningRequestAsync(request, ct);
            TempData["Success"] = request.Approve ? "Dairy registration approved. The owner can finish setup." : "Dairy registration rejected.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(ProvisioningRequests));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var to = DateTimeOffset.UtcNow;
        return View(new PlatformRevenueViewModel { FromUtc = to.AddDays(-30), ToUtc = to,
            Overview = await platform.GetOverviewAsync(to.AddDays(-30), to, ct) });
    }

    [HttpGet]
    public async Task<IActionResult> Tenants(string? search, SubscriptionState? state, int page = 1, CancellationToken ct = default)
    {
        ViewBag.Search = search; ViewBag.State = state; ViewBag.Page = page;
        return View(await platform.GetTenantsAsync(search, state, page, 50, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Plans(CancellationToken ct) => View(await platform.GetPlansAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePlan(PlatformPlanVersionViewModel model, CancellationToken ct)
    {
        try
        {
            var features = ParseFeatures(model.FeatureLines);
            var limits = ParseLimits(model.LimitLines);
            var request = new PlanVersionUpsertRequest(model.PlanCode, model.MonthlyPrice, model.YearlyPrice,
                model.CurrencyCode, model.EffectiveFromUtc, features, limits, model.Publish);
            await platform.SavePlanVersionAsync(request, ct);
            TempData["Success"] = "A new plan version was saved. Existing subscribers retain their purchased terms.";
            return RedirectToAction(nameof(Plans));
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            ViewBag.Plans = await platform.GetPlansAsync(ct);
            return View("Plans", ViewBag.Plans);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Trials(CancellationToken ct)
        => View(await db.TenantTrials.IgnoreQueryFilters().AsNoTracking().OrderByDescending(x => x.TrialStartAtUtc).Take(200).ToListAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ExtendTrial(TrialExtensionRequest request, CancellationToken ct)
    {
        await platform.ExtendTrialAsync(request, ct); TempData["Success"] = "Trial extension recorded and audited.";
        return RedirectToAction(nameof(Trials));
    }

    [HttpGet]
    public async Task<IActionResult> EntitlementOverrides(CancellationToken ct)
    {
        var tenants = await db.Tenants.AsNoTracking().OrderBy(x => x.DairyName)
            .Select(x => new ValueTuple<Guid, string, string>(x.Id, x.DairyName, x.TenantCode)).ToListAsync(ct);
        var history = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Source == "AuthorizedTemporaryOverride" || x.Source == "TemporaryOverrideRestore")
            .OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(ct);
        return View(new PlatformEntitlementOverrideViewModel { Tenants = tenants, RecentOverrides = history,
            EffectiveToUtc = DateTimeOffset.UtcNow.AddDays(7) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EntitlementOverrides(PlatformEntitlementOverrideViewModel model, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid) throw new InvalidOperationException("Select a dairy, set an expiry, and enter a reason.");
            await platform.SetTemporaryEntitlementOverrideAsync(model.TenantId,
                new TenantEntitlementOverrideRequest(model.EffectiveToUtc, ParseFeatures(model.FeatureLines),
                    ParseLimits(model.LimitLines), model.Reason), ct);
            TempData["Success"] = "Temporary plan override saved with an automatic restore and audit record.";
            return RedirectToAction(nameof(EntitlementOverrides));
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Tenants = await db.Tenants.AsNoTracking().OrderBy(x => x.DairyName)
                .Select(x => new ValueTuple<Guid, string, string>(x.Id, x.DairyName, x.TenantCode)).ToListAsync(ct);
            model.RecentOverrides = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Source == "AuthorizedTemporaryOverride" || x.Source == "TemporaryOverrideRestore")
                .OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(ct);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Adjustments(CancellationToken ct)
    {
        var model = new PlatformAdjustmentsViewModel
        {
            Tenants = await db.Tenants.AsNoTracking().OrderBy(x => x.DairyName)
                .Select(x => new ValueTuple<Guid, string, string>(x.Id, x.DairyName, x.TenantCode)).ToListAsync(ct),
            Adjustments = await platform.GetAdjustmentsAsync(null, ct)
        };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestAdjustment(PlatformAdjustmentsViewModel model, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid) throw new InvalidOperationException("Select a dairy and enter a positive amount and reason.");
            await platform.RequestAdjustmentAsync(new PlatformAdjustmentRequest(model.TenantId, model.Type, model.Amount,
                model.IdempotencyKey, model.Reason), ct);
            TempData["Success"] = "Adjustment submitted for review. It will apply once to the next invoice after another administrator approves it.";
            return RedirectToAction(nameof(Adjustments));
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Tenants = await db.Tenants.AsNoTracking().OrderBy(x => x.DairyName)
                .Select(x => new ValueTuple<Guid, string, string>(x.Id, x.DairyName, x.TenantCode)).ToListAsync(ct);
            model.Adjustments = await platform.GetAdjustmentsAsync(null, ct);
            return View("Adjustments", model);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAdjustment(PlatformAdjustmentReviewRequest request, CancellationToken ct)
    {
        try { await platform.ReviewAdjustmentAsync(request, ct); TempData["Success"] = request.Approve ? "Adjustment approved." : "Adjustment rejected."; }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Adjustments));
    }

    [HttpGet]
    public async Task<IActionResult> Refunds(CancellationToken ct)
        => View(await db.SubscriptionRefunds.IgnoreQueryFilters().AsNoTracking().OrderByDescending(x => x.RequestedAtUtc).Take(200).ToListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Payments(CancellationToken ct)
        => View(await db.SubscriptionPayments.IgnoreQueryFilters().AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(200).ToListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Invoices(CancellationToken ct)
        => View(await db.SubscriptionInvoices.IgnoreQueryFilters().AsNoTracking().OrderByDescending(x => x.IssuedAtUtc).Take(200).ToListAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestRefund(RefundRequest request, CancellationToken ct)
    {
        await platform.RequestRefundAsync(request, ct); TempData["Success"] = "Refund request saved. Another platform administrator must approve it.";
        return RedirectToAction(nameof(Refunds));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRefund(Guid id, CancellationToken ct)
    {
        try { await platform.ApproveRefundAsync(id, ct); TempData["Success"] = "Refund submitted to the payment gateway. Status changes only after provider confirmation."; }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Refunds));
    }

    [HttpGet]
    public async Task<IActionResult> Coupons(CancellationToken ct)
        => View(await db.SubscriptionCoupons.AsNoTracking().OrderByDescending(x => x.StartsAtUtc).Take(200).ToListAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCoupon(CreateCouponRequest request, CancellationToken ct)
    {
        await platform.CreateCouponAsync(request, ct); TempData["Success"] = "Coupon created.";
        return RedirectToAction(nameof(Coupons));
    }

    [HttpGet]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        ViewBag.Taxes = await db.SaasTaxConfigurations.AsNoTracking().OrderBy(x => x.TaxCode).ThenBy(x => x.ComponentCode).ToListAsync(ct);
        return View(await db.SaasPlatformSettings.AsNoTracking().SingleAsync(x => x.Id == 1, ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSettings(SaasPlatformSettingsInput request, CancellationToken ct)
    {
        await platform.SaveSettingsAsync(request, ct); TempData["Success"] = "Seller billing profile saved.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTax(SaasTaxConfigurationInput request, CancellationToken ct)
    {
        await platform.SaveTaxConfigurationAsync(request, ct); TempData["Success"] = "Tax component configuration saved. No tax rate is prefilled.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRegistration(bool enabled, CancellationToken ct)
    {
        await platform.SetRegistrationAsync(enabled, ct); TempData["Success"] = enabled ? "Public registration opened." : "Public registration closed.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCheckout(bool enabled, CancellationToken ct)
    {
        await platform.SetCheckoutAsync(enabled, ct); TempData["Success"] = enabled ? "Gateway checkout opened." : "Gateway checkout closed.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpGet]
    public async Task<IActionResult> Audit(Guid? tenantId, int page = 1, CancellationToken ct = default)
    {
        ViewBag.TenantId = tenantId;
        return View(await platform.GetAuditAsync(tenantId, page, 100, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Revenue(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var to = toUtc ?? DateTimeOffset.UtcNow; var from = fromUtc ?? to.AddDays(-30);
        return View(new PlatformRevenueViewModel { FromUtc = from, ToUtc = to, Overview = await platform.GetOverviewAsync(from, to, ct) });
    }

    private static IReadOnlyList<PlanFeatureInput> ParseFeatures(string text)
        => text.Split(['\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => { var parts = line.Split('=', 2, StringSplitOptions.TrimEntries); return new PlanFeatureInput(parts[0], parts.Length == 1 || bool.Parse(parts[1])); }).ToArray();

    private static IReadOnlyList<PlanLimitInput> ParseLimits(string text)
        => text.Split(['\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => { var parts = line.Split('=', 2, StringSplitOptions.TrimEntries); if (parts.Length != 2 || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var value)) throw new FormatException($"Limit line '{line}' must be CODE=whole-number."); return new PlanLimitInput(parts[0], value); }).ToArray();
}
