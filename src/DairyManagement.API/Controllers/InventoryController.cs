using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageInventory), Route("api/v1")]
[DairyManagement.Core.Security.SaasFeature("INVENTORY")]
public sealed class InventoryController(IInventoryService inventory) : ControllerBase
{
    [HttpGet("inventory/dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => await Run(() => inventory.GetDashboardAsync(ct));

    [HttpGet("inventory/categories")]
    public async Task<IActionResult> Categories(CancellationToken ct) => await Run(() => inventory.GetCategoriesAsync(ct));
    [HttpPost("inventory/categories")]
    public async Task<IActionResult> CreateCategory([FromBody] CreateInventoryCategoryRequest request, CancellationToken ct) => await Run(() => inventory.CreateCategoryAsync(request, ct), true);
    [HttpPut("inventory/categories/{id:guid}")]
    public async Task<IActionResult> UpdateCategory(Guid id, [FromBody] UpdateInventoryCategoryRequest request, CancellationToken ct) => await Run(() => inventory.UpdateCategoryAsync(id, request, ct));

    [HttpGet("inventory/products")]
    public async Task<IActionResult> Products([FromQuery] string? search, CancellationToken ct) => await Run(() => inventory.GetProductsAsync(search, ct));
    [HttpGet("inventory/products/{id:guid}")]
    public async Task<IActionResult> Product(Guid id, CancellationToken ct)
    {
        try { var item = await inventory.GetProductAsync(id, ct); return item is null ? NotFound() : Ok(item); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost("inventory/products")]
    public async Task<IActionResult> CreateProduct([FromBody] CreateInventoryProductRequest request, CancellationToken ct) => await Run(() => inventory.CreateProductAsync(request, ct), true);
    [HttpPut("inventory/products/{id:guid}")]
    public async Task<IActionResult> UpdateProduct(Guid id, [FromBody] UpdateInventoryProductRequest request, CancellationToken ct) => await Run(() => inventory.UpdateProductAsync(id, request, ct));

    [HttpGet("inventory/suppliers")]
    public async Task<IActionResult> Suppliers([FromQuery] string? search, CancellationToken ct) => await Run(() => inventory.GetSuppliersAsync(search, ct));
    [HttpPost("inventory/suppliers")]
    public async Task<IActionResult> CreateSupplier([FromBody] CreateInventorySupplierRequest request, CancellationToken ct) => await Run(() => inventory.CreateSupplierAsync(request, ct), true);
    [HttpPut("inventory/suppliers/{id:guid}")]
    public async Task<IActionResult> UpdateSupplier(Guid id, [FromBody] UpdateInventorySupplierRequest request, CancellationToken ct) => await Run(() => inventory.UpdateSupplierAsync(id, request, ct));

    [HttpGet("inventory/purchases")]
    public async Task<IActionResult> Purchases([FromQuery] Guid? supplierId, CancellationToken ct) => await Run(() => inventory.GetPurchasesAsync(supplierId, ct));
    [HttpPost("inventory/purchases")]
    public async Task<IActionResult> CreatePurchase([FromBody] CreateInventoryPurchaseRequest request, CancellationToken ct)
    {
        try { var id = await inventory.CreatePurchaseAsync(request, ct); return Created($"/api/v1/inventory/purchases/{id}", new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
    [HttpPost("inventory/purchases/{id:guid}/post")]
    public async Task<IActionResult> PostPurchase(Guid id, [FromBody] PostInventoryDocumentRequest request, CancellationToken ct) => await RunAction(() => inventory.PostPurchaseAsync(id, request.ExpectedRowVersion, ct));
    [HttpPost("inventory/purchases/{id:guid}/returns")]
    public async Task<IActionResult> ReturnPurchase(Guid id, [FromBody] CreateInventoryPurchaseReturnRequest request, CancellationToken ct)
    {
        try { var returnId = await inventory.ReturnPurchaseAsync(id, request, ct); return Ok(new { id = returnId }); }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("inventory/stock")]
    public async Task<IActionResult> Stock([FromQuery] string? search, CancellationToken ct) => await Run(() => inventory.GetStockAsync(search, ct));
    [HttpGet("inventory/stock-movements")]
    public async Task<IActionResult> Movements([FromQuery] Guid? productId, CancellationToken ct) => await Run(() => inventory.GetMovementsAsync(productId, ct));
    [HttpGet("inventory/batches")]
    public async Task<IActionResult> Batches([FromQuery] Guid? productId, CancellationToken ct) => await Run(() => inventory.GetBatchesAsync(productId, ct));
    [HttpPost("inventory/stock/adjustments")]
    public async Task<IActionResult> Adjust([FromBody] InventoryStockAdjustmentRequest request, CancellationToken ct) => await RunAction(() => inventory.AdjustStockAsync(request, ct));
    [HttpGet("inventory/batches/expiring")]
    public async Task<IActionResult> Expiring([FromQuery] bool includeExpired = false, CancellationToken ct = default) => await Run(() => inventory.GetExpiryAlertsAsync(includeExpired, ct));

    [HttpGet("inventory/sales")]
    public async Task<IActionResult> Sales(CancellationToken ct) => await Run(() => inventory.GetSalesAsync(ct));
    [HttpPost("inventory/sales")]
    public async Task<IActionResult> CreateSale([FromBody] CreateInventorySaleRequest request, CancellationToken ct)
    {
        try { var id = await inventory.CreateSaleAsync(request, ct); return CreatedAtAction(nameof(Sale), new { id }, new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
    [HttpGet("inventory/sales/{id:guid}")]
    public async Task<IActionResult> Sale(Guid id, CancellationToken ct)
    {
        try { var sale = await inventory.GetSaleAsync(id, ct); return sale is null ? NotFound() : Ok(sale); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost("inventory/sales/{id:guid}/post")]
    public async Task<IActionResult> PostSale(Guid id, [FromBody] PostInventoryDocumentRequest request, CancellationToken ct) => await RunAction(() => inventory.PostSaleAsync(id, request.ExpectedRowVersion, ct));
    [HttpPost("inventory/sales/{id:guid}/return")]
    public async Task<IActionResult> ReturnSale(Guid id, [FromBody] CreateInventorySalesReturnRequest request, CancellationToken ct)
    {
        try { return Ok(new { id = await inventory.ReturnSaleAsync(id, request, ct) }); }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("farmers/{farmerId:guid}/credit")]
    public async Task<IActionResult> FarmerCredit(Guid farmerId, CancellationToken ct)
    {
        try { var result = await inventory.GetFarmerCreditAsync(farmerId, ct); return result is null ? NotFound() : Ok(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost("farmers/{farmerId:guid}/credit/repayments")]
    public async Task<IActionResult> RepayCredit(Guid farmerId, [FromBody] RecordFarmerCreditRepaymentRequest request, CancellationToken ct) => await Run(() => inventory.RecordCreditRepaymentAsync(farmerId, request, ct));
    [HttpGet("inventory/reports/stock")]
    public async Task<IActionResult> StockReport(CancellationToken ct) => await Run(() => inventory.GetStockReportAsync(ct));
    [HttpGet("inventory/reports/slow-moving")]
    public async Task<IActionResult> SlowMoving([FromQuery] int noSaleDays = 90, CancellationToken ct = default) => await Run(() => inventory.GetSlowMovingStockAsync(noSaleDays, ct));
    [HttpGet("inventory/reports/sales")]
    public async Task<IActionResult> SalesReport(CancellationToken ct) => await Run(() => inventory.GetSalesReportAsync(ct));
    [HttpGet("inventory/reports/credit-outstanding")]
    public async Task<IActionResult> CreditReport(CancellationToken ct) => await Run(() => inventory.GetFarmerCreditReportAsync(ct));

    private async Task<IActionResult> Run<T>(Func<Task<T>> action, bool created = false)
    {
        try { var result = await action(); return created ? StatusCode(StatusCodes.Status201Created, result) : Ok(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
    private async Task<IActionResult> RunAction(Func<Task> action)
    {
        try { await action(); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
}
