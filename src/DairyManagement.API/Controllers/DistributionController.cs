using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController, Route("api/v1/distribution"), Authorize(Policy = DairyPolicies.ViewDistribution)]
[DairyManagement.Core.Security.SaasFeature("DISTRIBUTION")]
public sealed class DistributionController(IDistributionService distribution, ApplicationDbContext db, ITenantContext tenantContext) : ControllerBase
{
    private Guid TenantId => tenantContext.TenantId is Guid id && !tenantContext.IsPlatformAdmin ? id : throw new UnauthorizedAccessException("A dairy tenant is required.");

    [HttpGet("customers")]
    public Task<IActionResult> Customers([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Run(() => distribution.SearchCustomersAsync(search, page, pageSize, ct));
    [HttpPost("customers"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateCustomer([FromBody] DistributionCustomerRequest request, CancellationToken ct)
        => Run(() => distribution.CreateCustomerAsync(request, ct), created: true);
    [HttpGet("customers/{id:guid}/addresses")]
    public Task<IActionResult> Addresses(Guid id, CancellationToken ct) => Run(() => distribution.GetAddressesAsync(id, ct));
    [HttpPost("customers/{id:guid}/addresses"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> AddAddress(Guid id, [FromBody] DistributionCustomerAddressRequest request, CancellationToken ct)
        => Run(() => distribution.AddAddressAsync(request with { CustomerId = id }, ct), created: true);

    [HttpGet("products")]
    public Task<IActionResult> Products([FromQuery] string? search, CancellationToken ct) => Run(() => distribution.SearchProductsAsync(search, ct));
    [HttpPost("products"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateProduct([FromBody] MilkProductRequest request, CancellationToken ct)
        => Run(() => distribution.CreateProductAsync(request, ct), created: true);
    [HttpPost("rates"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateRate([FromBody] CustomerSellingRateRequest request, CancellationToken ct)
        => Run(() => distribution.CreateRateDraftAsync(request, ct), created: true);
    [HttpPost("rates/{id:guid}/approve"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> ApproveRate(Guid id, [FromBody] DecisionRequest request, CancellationToken ct)
        => Run(() => distribution.ApproveRateAsync(id, request.Reason, ct));
    [HttpPost("tax-rules"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateTaxRule([FromBody] DistributionTaxRuleRequest request, CancellationToken ct)
        => Run(() => distribution.CreateTaxRuleDraftAsync(request, ct), created: true);
    [HttpPost("tax-rules/{id:guid}/approve"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> ApproveTaxRule(Guid id, [FromBody] DecisionRequest request, CancellationToken ct)
        => Run(() => distribution.ApproveTaxRuleAsync(id, request.Reason, ct));

    [HttpGet("orders")]
    public Task<IActionResult> Orders([FromQuery] DateOnly? date, [FromQuery] CustomerOrderStatus? status, [FromQuery] int page = 1, CancellationToken ct = default)
        => Run(() => distribution.SearchOrdersAsync(date, status, page, ct));
    [HttpPost("orders"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateOrder([FromBody] CustomerOrderRequest request, CancellationToken ct)
        => Run(() => distribution.CreateOrderAsync(request, ct), created: true);
    [HttpPost("orders/{id:guid}/confirm"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> ConfirmOrder(Guid id, [FromBody] VersionRequest request, CancellationToken ct)
        => Run(() => distribution.ConfirmOrderAsync(id, request.ExpectedVersion, ct));
    [HttpPost("orders/{id:guid}/cancel"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CancelOrder(Guid id, [FromBody] DecisionRequest request, CancellationToken ct)
        => Run(() => distribution.CancelOrderAsync(id, request.Reason, ct));
    [HttpPost("recurring-orders"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateRecurringOrder([FromBody] RecurringOrderRequest request, CancellationToken ct)
        => Run(() => distribution.CreateRecurringOrderAsync(request, ct), created: true);
    [HttpPost("recurring-orders/generate"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> GenerateRecurringOrders([FromBody] GenerateRecurringRequest request, CancellationToken ct)
        => Run(() => distribution.GenerateRecurringOrdersAsync(request.BusinessDate, ct));

    [HttpGet("routes"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Routes(CancellationToken ct)
    {
        try { var tenant = TenantId; return Ok(await db.DeliveryRoutes.AsNoTracking().Where(x => x.TenantId == tenant).OrderBy(x => x.RouteName).ToListAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost("routes"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> CreateRoute([FromBody] DeliveryRouteRequest request, CancellationToken ct)
        => Run(() => distribution.CreateRouteAsync(request, ct), created: true);
    [HttpPost("routes/stops"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> AddRouteStop([FromBody] DeliveryRouteStopRequest request, CancellationToken ct)
        => Run(() => distribution.AddRouteStopAsync(request, ct), created: true);
    [HttpPost("vehicles/profile"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> SaveVehicleProfile([FromBody] DistributionVehicleProfileRequest request, CancellationToken ct)
        => Run(() => distribution.SaveVehicleProfileAsync(request, ct));
    [HttpPost("routes/assignments"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> AssignRoute([FromBody] RouteAssignmentRequest request, CancellationToken ct)
        => Run(() => distribution.AssignRouteAsync(request, ct), created: true);

    [HttpGet("stock/availability")]
    public Task<IActionResult> Availability([FromQuery] Guid centreId, [FromQuery] Guid? tankId, CancellationToken ct)
        => Run(() => distribution.GetAvailabilityAsync(centreId, tankId, ct));
    [HttpGet("dispatches"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Dispatches([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        try
        {
            var tenant = TenantId; var query = db.DistributionDispatches.AsNoTracking().Where(x => x.TenantId == tenant);
            if (from.HasValue) query = query.Where(x => x.DispatchDate >= from.Value); if (to.HasValue) query = query.Where(x => x.DispatchDate <= to.Value);
            return Ok(await query.OrderByDescending(x => x.DispatchDate).ThenByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost("dispatches"), Authorize(Policy = DairyPolicies.ManageDistributionDispatch)]
    public Task<IActionResult> CreateDispatch([FromBody] DistributionDispatchRequest request, CancellationToken ct)
        => Run(() => distribution.CreateDispatchAsync(request, ct), created: true);
    [HttpPost("dispatches/{id:guid}/submit"), Authorize(Policy = DairyPolicies.ManageDistributionDispatch)]
    public Task<IActionResult> SubmitDispatch(Guid id, [FromBody] VersionRequest request, CancellationToken ct)
        => Run(() => distribution.SubmitDispatchAsync(id, request.ExpectedVersion, ct));
    [HttpPost("dispatches/{id:guid}/approve"), Authorize(Policy = DairyPolicies.ApproveDistributionDispatch)]
    public Task<IActionResult> ApproveDispatch(Guid id, [FromBody] DecisionVersionRequest request, CancellationToken ct)
        => Run(() => distribution.ApproveDispatchAsync(id, request.ExpectedVersion, request.Reason, ct));
    [HttpPost("dispatches/{id:guid}/post"), Authorize(Policy = DairyPolicies.ManageDistributionDispatch)]
    public Task<IActionResult> PostDispatch(Guid id, [FromBody] VersionRequest request, CancellationToken ct)
        => Run(() => distribution.PostDispatchAsync(id, request.ExpectedVersion, ct));

    [HttpPost("deliveries/confirm"), Authorize(Policy = DairyPolicies.ConfirmDistributionDelivery)]
    public Task<IActionResult> ConfirmDelivery([FromBody] DeliveryConfirmationRequest request, CancellationToken ct)
        => Run(() => distribution.ConfirmDeliveryAsync(request, ct), created: true);
    [HttpPost("deliveries/{id:guid}/proof"), Authorize(Policy = DairyPolicies.ConfirmDistributionDelivery)]
    [RequestSizeLimit(10_500_000)]
    public async Task<IActionResult> UploadProof(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > 10_485_760) return BadRequest(new { message = "Proof file must be between 1 byte and 10 MB." });
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        return await Run(() => distribution.AddDeliveryProofAsync(id, file.ContentType, stream.ToArray(), ct), created: true);
    }
    [HttpGet("deliveries/proof/{id:guid}"), Authorize(Policy = DairyPolicies.ViewDistribution)]
    public async Task<IActionResult> Proof(Guid id, CancellationToken ct)
    {
        try { var proof = await distribution.ReadDeliveryProofAsync(id, ct); return proof is null ? NotFound() : File(proof.Value.Content, proof.Value.ContentType); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost("returns"), Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public Task<IActionResult> ReceiveReturn([FromBody] ReturnRequest request, CancellationToken ct)
        => Run(() => distribution.ReceiveReturnAsync(request, ct), created: true);
    [HttpPost("returns/quality"), Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public Task<IActionResult> InspectReturn([FromBody] ReturnInspectionRequest request, CancellationToken ct)
        => Run(() => distribution.RecordReturnInspectionAsync(request, ct), created: true);
    [HttpPost("returns/{id:guid}/disposition"), Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> DisposeReturn(Guid id, [FromBody] ReturnDispositionRequest request, CancellationToken ct)
    { try { await distribution.ApproveReturnDispositionAsync(id, request, ct); return NoContent(); } catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); } }
    [HttpPost("wastage"), Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public Task<IActionResult> RequestWastage([FromBody] WastageRequest request, CancellationToken ct)
        => Run(() => distribution.RequestWastageAsync(request, ct), created: true);
    [HttpPost("wastage/{id:guid}/review"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> ReviewWastage(Guid id, [FromBody] WastageReviewRequest request, CancellationToken ct)
        => Run(() => distribution.ReviewWastageAsync(id, request.Approve, request.Reason, request.ExpectedVersion, ct));

    [HttpGet("invoices"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> Invoices([FromQuery] Guid? customerId, [FromQuery] bool overdueOnly = false, [FromQuery] int page = 1, CancellationToken ct = default)
        => Run(() => distribution.SearchInvoicesAsync(customerId, overdueOnly, page, ct));
    [HttpPost("invoices"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> CreateInvoice([FromBody] InvoiceRequest request, CancellationToken ct)
        => Run(() => distribution.CreateInvoiceAsync(request, ct), created: true);
    [HttpGet("invoices/{id:guid}/pdf"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> InvoicePdf(Guid id, CancellationToken ct)
    { try { return File(await distribution.RenderInvoicePdfAsync(id, ct), "application/pdf", $"invoice-{id:N}.pdf"); } catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return NotFound(new { message = ex.Message }); } }
    [HttpPost("invoices/credit-notes"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> CreditNote([FromBody] CustomerCreditNoteRequest request, CancellationToken ct)
        => Run(() => distribution.CreateCreditNoteAsync(request, ct), created: true);
    [HttpPost("payments"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> RecordPayment([FromBody] CustomerPaymentRequest request, CancellationToken ct)
        => Run(() => distribution.RecordPaymentAsync(request, ct), created: true);
    [HttpPost("payments/{id:guid}/confirm-bank"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> ConfirmBankPayment(Guid id, [FromBody] ConfirmBankPaymentRequest request, CancellationToken ct)
        => Run(() => distribution.ConfirmBankPaymentAsync(id, request.Reference, request.Allocations, ct));
    [HttpPost("payments/{id:guid}/reverse"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> ReversePayment(Guid id, [FromBody] PaymentReversalRequest request, CancellationToken ct)
        => Run(() => distribution.ReversePaymentAsync(id, request.Amount, request.Reason, request.IdempotencyKey, ct));
    [HttpGet("outstanding"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> Outstanding(CancellationToken ct) => Run(() => distribution.GetOutstandingAsync(ct));
    [HttpPost("credit-overrides"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> CreditOverride([FromBody] CustomerCreditOverrideRequest request, CancellationToken ct)
        => Run(() => distribution.OverrideCreditAsync(request, ct), created: true);
    [HttpGet("reports/summary")]
    public Task<IActionResult> Report([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? centreId, CancellationToken ct)
        => Run(() => distribution.GetReportSummaryAsync(from, to, centreId, ct));
    [HttpGet("reports/details")]
    public Task<IActionResult> ReportDetails([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? centreId, CancellationToken ct)
        => Run(() => distribution.GetReportDetailsAsync(from, to, centreId, ct));
    [HttpGet("reports/outstanding"), Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public Task<IActionResult> OutstandingReport(CancellationToken ct) => Run(() => distribution.GetOutstandingAsync(ct));
    [HttpPost("settings"), Authorize(Policy = DairyPolicies.ManageDistribution)]
    public Task<IActionResult> SaveSettings([FromBody] DistributionSettingsRequest request, CancellationToken ct)
        => Run(() => distribution.SaveSettingsAsync(request, ct));

    private async Task<IActionResult> Run<T>(Func<Task<T>> work, bool created = false)
    {
        try { var result = await work(); return created ? Created(string.Empty, result) : Ok(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }
}

public sealed record DecisionRequest(string Reason);
public sealed record VersionRequest(string ExpectedVersion);
public sealed record DecisionVersionRequest(string ExpectedVersion, string Reason);
public sealed record GenerateRecurringRequest(DateOnly BusinessDate);
public sealed record ConfirmBankPaymentRequest(string Reference, IReadOnlyList<CustomerPaymentAllocationRequest> Allocations);
public sealed record PaymentReversalRequest(decimal Amount, string Reason, Guid IdempotencyKey);
public sealed record WastageReviewRequest(bool Approve, string Reason, string ExpectedVersion);
