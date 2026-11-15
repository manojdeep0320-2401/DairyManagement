using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ManageInventory)]
[DairyManagement.Core.Security.SaasFeature("INVENTORY")]
public sealed class InventoryController(IInventoryService inventory, ApplicationDbContext db, ITenantContext tenantContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try { return View(await inventory.GetDashboardAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Categories(CancellationToken ct)
    {
        try { return View(new InventoryCategoryPageViewModel { Items = await inventory.GetCategoriesAsync(ct) }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateCategory(InventoryCategoryPageViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { model.Items = await inventory.GetCategoriesAsync(ct); return View("Categories", model); }
        try { await inventory.CreateCategoryAsync(new(model.Name, model.Description, model.IsMedicine), ct); TempData["Status"] = "Inventory category created."; return RedirectToAction(nameof(Categories)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(nameof(model.Name), ex.Message); model.Items = await inventory.GetCategoriesAsync(ct); return View("Categories", model); }
    }

    [HttpGet]
    public async Task<IActionResult> EditCategory(Guid id, CancellationToken ct)
    {
        try
        {
            var item = (await inventory.GetCategoriesAsync(ct)).SingleOrDefault(x => x.Id == id);
            return item is null ? NotFound() : View(new InventoryCategoryEditViewModel
                { Name = item.Name, Description = item.Description, IsMedicine = item.IsMedicine, IsActive = item.IsActive, ExpectedRowVersion = item.RowVersion });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> EditCategory(Guid id, InventoryCategoryEditViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await inventory.UpdateCategoryAsync(id, new(model.Name, model.Description, model.IsMedicine, model.IsActive, model.ExpectedRowVersion), ct);
            TempData["Status"] = "Category updated."; return RedirectToAction(nameof(Categories));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(model); }
    }

    [HttpGet]
    public async Task<IActionResult> Products(string? search, CancellationToken ct)
    {
        try { ViewBag.Search = search; return View(await inventory.GetProductsAsync(search, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> CreateProduct(CancellationToken ct)
    {
        try { await SetCategoriesAsync(ct); return View(new InventoryProductFormViewModel()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateProduct(InventoryProductFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { await SetCategoriesAsync(ct); return View(model); }
        try
        {
            await inventory.CreateProductAsync(new(model.CategoryId, model.ProductCode, model.Name, model.BaseUnit,
                model.PurchasePricePerBaseUnit, model.SellingPricePerBaseUnit, model.TaxRatePercent, model.TracksBatch,
                model.TracksExpiry, model.MinimumStockBaseUnits, ToUnits(model.Units)), ct);
            TempData["Status"] = "Product created."; return RedirectToAction(nameof(Products));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); await SetCategoriesAsync(ct); return View(model); }
    }

    [HttpGet]
    public async Task<IActionResult> EditProduct(Guid id, CancellationToken ct)
    {
        try
        {
            var item = await inventory.GetProductAsync(id, ct); if (item is null) return NotFound(); await SetCategoriesAsync(ct);
            return View(new InventoryProductFormViewModel { Id = item.Id, CategoryId = item.CategoryId, ProductCode = item.ProductCode,
                Name = item.Name, BaseUnit = item.BaseUnit, PurchasePricePerBaseUnit = item.PurchasePricePerBaseUnit,
                SellingPricePerBaseUnit = item.SellingPricePerBaseUnit, TaxRatePercent = item.TaxRatePercent,
                TracksBatch = item.TracksBatch, TracksExpiry = item.TracksExpiry, MinimumStockBaseUnits = item.MinimumStockBaseUnits,
                IsActive = item.IsActive, Units = item.Units.Select(x => new InventoryProductUnitFormViewModel { UnitCode = x.UnitCode, UnitName = x.UnitName, BaseUnitsPerUnit = x.BaseUnitsPerUnit }).ToList(), ExpectedRowVersion = item.RowVersion });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> EditProduct(Guid id, InventoryProductFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { await SetCategoriesAsync(ct); return View(model); }
        try
        {
            await inventory.UpdateProductAsync(id, new(model.CategoryId, model.Name, model.PurchasePricePerBaseUnit,
                model.SellingPricePerBaseUnit, model.TaxRatePercent, model.TracksBatch, model.TracksExpiry,
                model.MinimumStockBaseUnits, model.IsActive, ToUnits(model.Units), model.ExpectedRowVersion ?? ""), ct);
            TempData["Status"] = "Product updated."; return RedirectToAction(nameof(Products));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); await SetCategoriesAsync(ct); return View(model); }
    }

    [HttpGet]
    public async Task<IActionResult> Suppliers(string? search, CancellationToken ct)
    {
        try { ViewBag.Search = search; return View(await inventory.GetSuppliersAsync(search, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateSupplier(InventorySupplierFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Suppliers", await inventory.GetSuppliersAsync(null, ct));
        try { await inventory.CreateSupplierAsync(new(model.SupplierCode, model.Name, model.Phone, model.Address, model.TaxRegistrationNumber), ct); TempData["Status"] = "Supplier created."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View("Suppliers", await inventory.GetSuppliersAsync(null, ct)); }
        return RedirectToAction(nameof(Suppliers));
    }

    [HttpGet]
    public async Task<IActionResult> EditSupplier(Guid id, CancellationToken ct)
    {
        try
        {
            var item = (await inventory.GetSuppliersAsync(null, ct)).SingleOrDefault(x => x.Id == id);
            return item is null ? NotFound() : View(new InventorySupplierFormViewModel
                { Id = item.Id, SupplierCode = item.SupplierCode, Name = item.Name, Phone = item.Phone, Address = item.Address,
                    TaxRegistrationNumber = item.TaxRegistrationNumber, IsActive = item.IsActive, ExpectedRowVersion = item.RowVersion });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> EditSupplier(Guid id, InventorySupplierFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await inventory.UpdateSupplierAsync(id, new(model.Name, model.Phone, model.Address, model.TaxRegistrationNumber,
                model.IsActive, model.ExpectedRowVersion ?? ""), ct);
            TempData["Status"] = "Supplier updated."; return RedirectToAction(nameof(Suppliers));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(model); }
    }

    [HttpGet]
    public async Task<IActionResult> Purchases(Guid? supplierId, CancellationToken ct)
    {
        try { ViewBag.SupplierId = supplierId; return View(await inventory.GetPurchasesAsync(supplierId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Purchase(Guid id, CancellationToken ct)
    {
        try { var result = await inventory.GetPurchaseAsync(id, ct); return result is null ? NotFound() : View(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> CreatePurchase(CancellationToken ct)
    {
        try { return View(await LoadPurchaseFormAsync(new InventoryPurchaseFormViewModel(), ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreatePurchase(InventoryPurchaseFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(await LoadPurchaseFormAsync(model, ct));
        try
        {
            var request = new CreateInventoryPurchaseRequest(model.SupplierId, model.InvoiceNumber, model.PurchaseDate,
                model.AmountPaid, model.IdempotencyKey, model.Lines.Where(x => x.ProductId != Guid.Empty && x.Quantity > 0).Select(x => new InventoryPurchaseLineInput(x.ProductId, x.UnitCode, x.Quantity,
                    x.UnitCost, x.DiscountAmount, x.BatchNumber, x.ManufacturingDate, x.ExpiryDate)).ToArray(), model.Remarks);
            await inventory.CreatePurchaseAsync(request, ct); TempData["Status"] = "Purchase draft saved. Review the invoice, then post it to receive stock.";
            return RedirectToAction(nameof(Purchases));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(await LoadPurchaseFormAsync(model, ct)); }
    }

    [HttpPost]
    public async Task<IActionResult> PostPurchase(Guid id, string? expectedRowVersion, CancellationToken ct)
    {
        try { await inventory.PostPurchaseAsync(id, expectedRowVersion, ct); TempData["Status"] = "Purchase posted; stock and weighted average cost updated."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Purchases));
    }

    [HttpPost]
    public async Task<IActionResult> ReturnPurchase(Guid id, CreateInventoryPurchaseReturnRequest request, CancellationToken ct)
    {
        try { await inventory.ReturnPurchaseAsync(id, request with { Lines = request.Lines.Where(x => x.Quantity > 0).ToArray() }, ct); TempData["Status"] = "Supplier return recorded; stock reduced at current weighted average cost."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Purchases));
    }

    [HttpGet]
    public async Task<IActionResult> Stock(string? search, CancellationToken ct)
    {
        try { ViewBag.Search = search; ViewBag.Products = await inventory.GetProductsAsync(null, ct); ViewBag.Batches = await inventory.GetBatchesAsync(null, ct); return View(await inventory.GetStockAsync(search, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Movements(Guid? productId, CancellationToken ct)
    {
        try { ViewBag.ProductId = productId; return View(await inventory.GetMovementsAsync(productId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> ExpiryAlerts(bool includeExpired = false, CancellationToken ct = default)
    {
        try { ViewBag.IncludeExpired = includeExpired; return View(await inventory.GetExpiryAlertsAsync(includeExpired, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Sales(CancellationToken ct)
    {
        try { return View(await inventory.GetSalesAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> CreateSale(CancellationToken ct)
    {
        try { return View(await LoadSaleFormAsync(new InventorySaleFormViewModel(), ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateSale(InventorySaleFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(await LoadSaleFormAsync(model, ct));
        try
        {
            var request = new CreateInventorySaleRequest(model.FarmerId, model.InvoiceNumber, model.SaleDate,
                model.PaymentMethod, model.AmountPaid, model.IdempotencyKey, model.Lines.Where(x => x.ProductId != Guid.Empty && x.Quantity > 0).Select(x => new InventorySaleLineInput(
                    x.ProductId, x.UnitCode, x.Quantity, x.UnitPrice, x.BatchId, x.DiscountAmount)).ToArray(), model.Remarks);
            var id = await inventory.CreateSaleAsync(request, ct); TempData["Status"] = "Sale draft saved. Post it to deduct stock and record any farmer credit.";
            return RedirectToAction(nameof(Sale), new { id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(await LoadSaleFormAsync(model, ct)); }
    }

    [HttpGet]
    public async Task<IActionResult> Sale(Guid id, CancellationToken ct)
    {
        try { var sale = await inventory.GetSaleAsync(id, ct); return sale is null ? NotFound() : View(sale); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> PostSale(Guid id, string? expectedRowVersion, CancellationToken ct)
    {
        try { await inventory.PostSaleAsync(id, expectedRowVersion, ct); TempData["Status"] = "Sale posted; stock, WAC cost and farmer credit updated atomically."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Sale), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ReturnSale(Guid id, CreateInventorySalesReturnRequest request, CancellationToken ct)
    {
        try { await inventory.ReturnSaleAsync(id, request with { Lines = request.Lines.Where(x => x.Quantity > 0).ToArray() }, ct); TempData["Status"] = "Sales return recorded. Non-saleable goods remain out of stock."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Sale), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Credit(Guid? farmerId, CancellationToken ct)
    {
        try
        {
            var farmers = await db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantContext.TenantId && x.IsActive).OrderBy(x => x.FullName).ToListAsync(ct);
            var ledger = farmerId.HasValue ? await inventory.GetFarmerCreditAsync(farmerId.Value, ct) : null;
            return View(new InventoryCreditPageViewModel { Farmers = farmers, Ledger = ledger });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> RecordRepayment(Guid farmerId, RecordFarmerCreditRepaymentRequest request, CancellationToken ct)
    {
        try { await inventory.RecordCreditRepaymentAsync(farmerId, request, ct); TempData["Status"] = "Repayment recorded and allocated to the oldest unpaid invoices first."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Credit), new { farmerId });
    }

    [HttpGet]
    public async Task<IActionResult> Reports(int noSaleDays = 90, CancellationToken ct = default)
    {
        try { ViewBag.NoSaleDays = Math.Clamp(noSaleDays, 1, 3650); ViewBag.SlowMoving = await inventory.GetSlowMovingStockAsync(noSaleDays, ct); ViewBag.Purchases = await inventory.GetPurchasesAsync(null, ct); ViewBag.Sales = await inventory.GetSalesReportAsync(ct); ViewBag.Credit = await inventory.GetFarmerCreditReportAsync(ct); return View(await inventory.GetStockReportAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> AdjustStock(InventoryStockAdjustmentRequest request, CancellationToken ct)
    {
        try { await inventory.AdjustStockAsync(request, ct); TempData["Status"] = "Stock adjustment posted."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Stock));
    }

    private async Task SetCategoriesAsync(CancellationToken ct) => ViewBag.Categories = await inventory.GetCategoriesAsync(ct);
    private static IReadOnlyList<InventoryProductUnitInput> ToUnits(IEnumerable<InventoryProductUnitFormViewModel> units) => units
        .Where(x => !string.IsNullOrWhiteSpace(x.UnitCode) && x.BaseUnitsPerUnit.HasValue)
        .Select(x => new InventoryProductUnitInput(x.UnitCode, string.IsNullOrWhiteSpace(x.UnitName) ? x.UnitCode : x.UnitName,
            x.BaseUnitsPerUnit!.Value)).ToArray();
    private async Task<InventoryPurchaseFormViewModel> LoadPurchaseFormAsync(InventoryPurchaseFormViewModel model, CancellationToken ct)
    { model.Suppliers = (await inventory.GetSuppliersAsync(null, ct)).Where(x => x.IsActive).ToArray(); model.Products = await inventory.GetProductsAsync(null, ct); return model; }
    private async Task<InventorySaleFormViewModel> LoadSaleFormAsync(InventorySaleFormViewModel model, CancellationToken ct)
    { model.Products = await inventory.GetProductsAsync(null, ct); model.Farmers = await db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantContext.TenantId && x.IsActive).OrderBy(x => x.FullName).ToListAsync(ct); return model; }
}
