using System.Globalization;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DairyManagement.Web.Controllers;

public sealed class SaasController(ISaasBillingService billing) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new TenantRegistrationViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("saas-provisioning")]
    public async Task<IActionResult> Register(TenantRegistrationViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var result = await billing.RegisterTenantAsync(new TenantRegistrationRequest(model.DairyName, model.TenantCode,
                model.OwnerName, model.OwnerEmail, model.MobileNumber, model.Address, model.Village, model.District,
                model.State, model.IdempotencyKey), HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
            return View("VerifyOwner", result);
        }
        catch (InvalidOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(model); }
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("saas-provisioning")]
    public async Task<IActionResult> VerifyEmail(ProvisioningContactCodeRequest request, CancellationToken ct)
    {
        ViewBag.Contact = "email";
        ViewBag.Verified = await billing.VerifyEmailAsync(request, ct);
        ViewBag.RequestId = request.RequestId;
        return View("VerifyResult");
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("saas-provisioning")]
    public async Task<IActionResult> VerifyMobile(ProvisioningContactCodeRequest request, CancellationToken ct)
    {
        ViewBag.Contact = "mobile";
        ViewBag.Verified = await billing.VerifyMobileAsync(request, ct);
        ViewBag.RequestId = request.RequestId;
        return View("VerifyResult");
    }

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> FinishSignup(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return BadRequest();
        var status = await billing.GetProvisioningStatusAsync(id, ct);
        if (status is null) return NotFound();
        if (status.Status != DairyManagement.Core.Entities.TenantProvisioningStatus.ApprovedToProvision)
            return View("ProvisioningStatus", status);
        return View(new FinishTenantSignupViewModel { RequestId = id });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("saas-provisioning")]
    public async Task<IActionResult> FinishSignup(FinishTenantSignupViewModel model, CancellationToken ct)
    {
        var status = await billing.GetProvisioningStatusAsync(model.RequestId, ct);
        if (status is null) return NotFound();
        if (status.Status != DairyManagement.Core.Entities.TenantProvisioningStatus.ApprovedToProvision)
            return View("ProvisioningStatus", status);
        if (!ModelState.IsValid) return View(model);
        try
        {
            var result = await billing.CompleteProvisioningAsync(new CompleteTenantProvisioningRequest(model.RequestId, model.Password), ct);
            return View("Provisioned", result);
        }
        catch (InvalidOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(model); }
    }

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> ProvisioningStatus(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return BadRequest();
        var status = await billing.GetProvisioningStatusAsync(id, ct);
        return status is null ? NotFound() : View(status);
    }

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Plans(CancellationToken ct) => View(await billing.GetCatalogAsync(ct));

    [Authorize(Roles = DairyRoles.Owner), HttpGet]
    public async Task<IActionResult> Billing(int page = 1, CancellationToken ct = default)
    {
        ViewBag.Restricted = string.Equals(Request.Query["restricted"], "1", StringComparison.Ordinal);
        return View(new TenantBillingViewModel { Billing = await billing.GetBillingPageAsync(page, 20, ct), Catalog = await billing.GetCatalogAsync(ct) });
    }

    [Authorize(Roles = DairyRoles.Owner), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(SubscriptionCheckoutRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return RedirectToAction(nameof(Plans));
        try { return View(new CheckoutPageViewModel { Checkout = await billing.CreateCheckoutAsync(request, ct) }); }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Billing)); }
    }

    [Authorize(Roles = DairyRoles.Owner), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReconcileCheckout(GatewayCheckoutCallback request, CancellationToken ct)
        => Json(await billing.ReconcileCheckoutAsync(request, ct));

    [Authorize(Roles = DairyRoles.Owner), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(CancelSubscriptionRequest request, CancellationToken ct)
    {
        await billing.CancelSubscriptionAsync(request, ct);
        TempData["Success"] = "Subscription cancellation preference saved.";
        return RedirectToAction(nameof(Billing));
    }

    [Authorize(Roles = DairyRoles.Owner), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePlan(ChangeSubscriptionPlanRequest request, CancellationToken ct)
    {
        try { await billing.SchedulePlanChangeAsync(request, ct); TempData["Success"] = "Plan change scheduled for the current period end."; }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Billing));
    }

    [Authorize(Roles = DairyRoles.Owner), HttpGet]
    public async Task<IActionResult> Invoice(Guid id, CancellationToken ct)
    {
        var invoice = await billing.GetInvoiceAsync(id, ct);
        if (invoice is null) return NotFound();
        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4); page.Margin(38); page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Column(column =>
            {
                column.Item().Text(invoice.SellerName).FontSize(22).Bold();
                column.Item().Text(invoice.SellerAddress ?? "");
                column.Item().Text($"GSTIN: {invoice.SellerTaxRegistration ?? "Not configured"}");
            });
            page.Content().PaddingVertical(20).Column(column =>
            {
                column.Item().Text($"Subscription invoice {invoice.Invoice.InvoiceNumber}").FontSize(16).Bold();
                column.Item().Text($"Billed to: {invoice.Invoice.BilledToName}");
                column.Item().Text($"Issued (UTC): {invoice.Invoice.IssuedAtUtc:yyyy-MM-dd HH:mm}");
                column.Item().PaddingTop(18).Table(table =>
                {
                    table.ColumnsDefinition(columns => { columns.RelativeColumn(4); columns.RelativeColumn(1); columns.RelativeColumn(2); });
                    table.Header(header => { header.Cell().Text("Description").Bold(); header.Cell().AlignRight().Text("Qty").Bold(); header.Cell().AlignRight().Text("Amount").Bold(); });
                    foreach (var line in invoice.Lines)
                    {
                        table.Cell().Text(line.Description); table.Cell().AlignRight().Text(line.Quantity.ToString("0.##", CultureInfo.InvariantCulture));
                        table.Cell().AlignRight().Text(line.LineAmount.ToString("N2", CultureInfo.InvariantCulture));
                    }
                });
                column.Item().AlignRight().PaddingTop(14).Text($"Subtotal: {invoice.CurrencyCode} {invoice.Invoice.Subtotal:N2}");
                column.Item().AlignRight().Text($"Discount: {invoice.CurrencyCode} {invoice.Invoice.Discount:N2}");
                column.Item().AlignRight().Text($"Tax: {invoice.CurrencyCode} {invoice.Invoice.Tax:N2}");
                column.Item().AlignRight().Text($"Total: {invoice.CurrencyCode} {invoice.Invoice.Total:N2}").Bold().FontSize(13);
            });
            page.Footer().AlignCenter().Text("Generated by DairyFlow. Tax components reflect the platform billing configuration at issue time.");
        })).GeneratePdf();
        return File(pdf, "application/pdf", $"{invoice.Invoice.InvoiceNumber}.pdf");
    }

    [Authorize(Roles = DairyRoles.Owner), HttpGet]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken ct)
    {
        var receipt = await billing.GetPaymentReceiptAsync(id, ct);
        if (receipt is null) return NotFound();
        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4); page.Margin(38); page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Column(column =>
            {
                column.Item().Text(receipt.SellerName).FontSize(22).Bold();
                column.Item().Text(receipt.SellerAddress ?? "");
                column.Item().Text($"GSTIN: {receipt.SellerTaxRegistration ?? "Not configured"}");
            });
            page.Content().PaddingVertical(24).Column(column =>
            {
                column.Item().Text("Payment receipt").FontSize(18).Bold();
                column.Item().Text($"Receipt for invoice {receipt.InvoiceNumber}");
                column.Item().Text($"Billed to: {receipt.BilledToName}");
                column.Item().Text($"Paid (UTC): {receipt.CapturedAtUtc:yyyy-MM-dd HH:mm}");
                column.Item().Text($"Gateway: {receipt.Gateway}");
                column.Item().Text($"Gateway payment reference: {receipt.GatewayPaymentId}");
                column.Item().PaddingTop(24).AlignRight().Text($"Amount received: {receipt.CurrencyCode} {receipt.Amount:N2}")
                    .FontSize(15).Bold();
            });
            page.Footer().AlignCenter().Text("Generated by DairyFlow. This receipt reflects a payment confirmed by the payment gateway.");
        })).GeneratePdf();
        return File(pdf, "application/pdf", $"Receipt-{receipt.InvoiceNumber}-{receipt.PaymentId:N}.pdf");
    }
}
