using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DairyManagement.API.Controllers;

[ApiController]
[Route("api/v1/saas")]
public sealed class SaasApiController(ISaasBillingService billing, ISecurityComplianceService security,
    ILogger<SaasApiController> logger) : ControllerBase
{
    [AllowAnonymous, HttpPost("tenants/register"), EnableRateLimiting("saas-provisioning")]
    public async Task<ActionResult<TenantRegistrationResult>> Register(TenantRegistrationRequest request, CancellationToken ct)
        => Ok(await billing.RegisterTenantAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [AllowAnonymous, HttpPost("tenants/verify-email"), EnableRateLimiting("saas-provisioning")]
    public async Task<ActionResult<bool>> VerifyEmail(ProvisioningContactCodeRequest request, CancellationToken ct)
        => Ok(await billing.VerifyEmailAsync(request, ct));

    [AllowAnonymous, HttpPost("tenants/verify-mobile"), EnableRateLimiting("saas-provisioning")]
    public async Task<ActionResult<bool>> VerifyMobile(ProvisioningContactCodeRequest request, CancellationToken ct)
        => Ok(await billing.VerifyMobileAsync(request, ct));

    [AllowAnonymous, HttpGet("tenants/{requestId:guid}/status"), EnableRateLimiting("saas-provisioning")]
    public async Task<ActionResult<TenantProvisioningStatusItem>> ProvisioningStatus(Guid requestId, CancellationToken ct)
        => await billing.GetProvisioningStatusAsync(requestId, ct) is { } status ? Ok(status) : NotFound();

    [AllowAnonymous, HttpPost("tenants/provision"), EnableRateLimiting("saas-provisioning")]
    public async Task<ActionResult<TenantProvisioningResult>> Provision(CompleteTenantProvisioningRequest request, CancellationToken ct)
        => Ok(await billing.CompleteProvisioningAsync(request, ct));

    [AllowAnonymous, HttpGet("plans")]
    public async Task<ActionResult<PlanCatalog>> Plans(CancellationToken ct) => Ok(await billing.GetCatalogAsync(ct));

    [Authorize(Roles = DairyRoles.Owner), HttpGet("subscription")]
    public async Task<ActionResult<TenantSubscriptionSummary?>> Subscription(CancellationToken ct) => Ok(await billing.GetCurrentSubscriptionAsync(ct));

    [Authorize(Roles = DairyRoles.Owner), HttpPost("subscription/checkout")]
    public async Task<ActionResult<SubscriptionCheckoutResult>> Checkout(SubscriptionCheckoutRequest request, CancellationToken ct)
        => Ok(await billing.CreateCheckoutAsync(request, ct));

    [Authorize(Roles = DairyRoles.Owner), HttpPost("subscription/renew")]
    public async Task<ActionResult<SubscriptionCheckoutResult>> Renew(SubscriptionCheckoutRequest request, CancellationToken ct)
        => Ok(await billing.CreateCheckoutAsync(request, ct));

    [Authorize(Roles = DairyRoles.Owner), HttpPost("subscription/change-plan")]
    public async Task<IActionResult> ChangePlan(ChangeSubscriptionPlanRequest request, CancellationToken ct)
    {
        await billing.SchedulePlanChangeAsync(request, ct);
        return NoContent();
    }

    [Authorize(Roles = DairyRoles.Owner), HttpPost("subscription/cancel")]
    public async Task<IActionResult> Cancel(CancelSubscriptionRequest request, CancellationToken ct)
    {
        await billing.CancelSubscriptionAsync(request, ct);
        return NoContent();
    }

    [Authorize(Roles = DairyRoles.Owner), HttpGet("billing/invoices")]
    public async Task<IActionResult> Invoices([FromQuery] int page = 1, CancellationToken ct = default)
        => Ok((await billing.GetBillingPageAsync(page, 50, ct)).Invoices);

    [Authorize(Roles = DairyRoles.Owner), HttpGet("billing/payments")]
    public async Task<IActionResult> Payments([FromQuery] int page = 1, CancellationToken ct = default)
        => Ok((await billing.GetBillingPageAsync(page, 50, ct)).Payments);

    [Authorize(Roles = DairyRoles.Owner), HttpGet("billing/payments/{id:guid}/receipt")]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken ct)
        => await billing.GetPaymentReceiptAsync(id, ct) is { } receipt ? Ok(receipt) : NotFound();

    [AllowAnonymous, HttpPost("payments/webhook")]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var body = await reader.ReadToEndAsync(ct);
        var signature = Request.Headers["X-Razorpay-Signature"].ToString();
        var eventId = Request.Headers["X-Razorpay-Event-Id"].ToString();
        try
        {
            var accepted = await billing.ReceiveWebhookAsync(body, signature, eventId, ct);
            return accepted ? Ok() : StatusCode(StatusCodes.Status500InternalServerError);
        }
        catch (UnauthorizedAccessException)
        {
            await RecordInvalidWebhookAsync(ct);
            return Unauthorized();
        }
        catch (FormatException)
        {
            await RecordInvalidWebhookAsync(ct);
            return BadRequest();
        }
    }

    private async Task RecordInvalidWebhookAsync(CancellationToken ct)
    {
        try
        {
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(null, null,
                "Webhook.VerificationFailed", "Failed", SecuritySeverity.High,
                HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Could not persist the invalid payment webhook security event.");
        }
    }
}

[ApiController]
[Route("api/v1/platform")]
[Authorize(Policy = DairyPolicies.PlatformAdmin)]
public sealed class PlatformSaasApiController(IPlatformSaasService platform, ISecurityComplianceService security) : ControllerBase
{
    [HttpGet("provisioning-requests")]
    public async Task<IActionResult> ProvisioningRequests(CancellationToken ct)
        => Ok(await platform.GetProvisioningRequestsAsync(ct));

    [HttpPost("provisioning-requests/{id:guid}/review")]
    public async Task<IActionResult> ReviewProvisioningRequest(Guid id, [FromBody] ProvisioningReviewRequest request, CancellationToken ct)
    {
        await platform.ReviewProvisioningRequestAsync(request with { RequestId = id }, ct);
        return NoContent();
    }

    [HttpGet("tenants")]
    public async Task<IActionResult> Tenants([FromQuery] string? search, [FromQuery] SubscriptionState? state,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => Ok(await platform.GetTenantsAsync(search, state, page, pageSize, ct));

    [HttpGet("subscriptions")]
    public async Task<IActionResult> Subscriptions([FromQuery] string? search, [FromQuery] SubscriptionState? state,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => Ok(await platform.GetTenantsAsync(search, state, page, pageSize, ct));

    [HttpGet("plans")]
    public async Task<IActionResult> Plans(CancellationToken ct) => Ok(await platform.GetPlansAsync(ct));

    [HttpPost("plans")]
    public async Task<IActionResult> SavePlan(PlanVersionUpsertRequest request, CancellationToken ct)
        => Ok(await platform.SavePlanVersionAsync(request, ct));

    [HttpPost("tenants/{tenantId:guid}/entitlements/temporary-override")]
    public async Task<IActionResult> TemporaryEntitlementOverride(Guid tenantId, TenantEntitlementOverrideRequest request, CancellationToken ct)
    {
        await platform.SetTemporaryEntitlementOverrideAsync(tenantId, request, ct);
        return NoContent();
    }

    [HttpGet("adjustments")]
    public async Task<IActionResult> Adjustments([FromQuery] Guid? tenantId, CancellationToken ct)
        => Ok(await platform.GetAdjustmentsAsync(tenantId, ct));

    [HttpPost("adjustments")]
    public async Task<IActionResult> RequestAdjustment(PlatformAdjustmentRequest request, CancellationToken ct)
        => Ok(new { Id = await platform.RequestAdjustmentAsync(request, ct) });

    [HttpPost("adjustments/{id:guid}/review")]
    public async Task<IActionResult> ReviewAdjustment(Guid id, [FromBody] PlatformAdjustmentReviewRequest request, CancellationToken ct)
    {
        await platform.ReviewAdjustmentAsync(request with { AdjustmentId = id }, ct);
        return NoContent();
    }

    [HttpGet("revenue/summary")]
    public async Task<IActionResult> Revenue([FromQuery] DateTimeOffset fromUtc, [FromQuery] DateTimeOffset toUtc, CancellationToken ct)
        => Ok(await platform.GetOverviewAsync(fromUtc, toUtc, ct));

    [HttpPost("support-access/requests")]
    public async Task<IActionResult> RequestSupportAccess(CreatePlatformSupportAccessCommand command, CancellationToken ct)
    {
        try { return Accepted(new { id = await security.RequestPlatformSupportAccessAsync(command, ct) }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("support-access/requests/{id:guid}/tenant-summary")]
    public async Task<IActionResult> SupportTenantSummary(Guid id, CancellationToken ct)
    {
        try { return Ok(await security.GetPlatformSupportTenantSummaryAsync(id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }
}
