using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

/// <summary>Tenant scoped inventory operations. Posting and stock balances are committed in one serializable transaction.</summary>
public sealed class InventoryService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions)
    : TenantOperationsServiceBase(db, tenantContext), IInventoryService
{
    private const decimal MoneyPrecision = 2m;

    public async Task AddAnimalTreatmentDoseIssueAsync(Guid treatmentMedicineId, Guid administrationId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        var medicine = await Db.AnimalTreatmentMedicines.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == treatmentMedicineId, ct)
            ?? throw new OperationalOperationException("Treatment medicine was not found in this dairy.");
        if (!medicine.InventoryProductId.HasValue) return;
        var quantity = medicine.InventoryQuantityBaseUnits
            ?? throw new OperationalOperationException("Enter the inventory base-unit quantity for this administration before issuing stock.");
        if (quantity <= 0) throw new OperationalOperationException("Inventory issue quantity must be positive.");
        var duplicate = await Db.InventoryStockMovements.AnyAsync(x => x.TenantId == tenant
            && x.SourceType == "AnimalTreatmentAdministration" && x.SourceId == administrationId
            && x.SourceLineId == medicine.Id, ct);
        if (duplicate) return;
        var product = await Db.InventoryProducts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == medicine.InventoryProductId.Value && x.IsActive, ct)
            ?? throw new OperationalOperationException("The linked inventory medicine is inactive or unavailable.");
        if (!await Db.InventoryCategories.AnyAsync(x => x.TenantId == tenant && x.Id == product.CategoryId && x.IsMedicine, ct))
            throw new OperationalOperationException("Only a medicine-category inventory product can be issued to an animal treatment.");
        var today = await GetBusinessDateAsync(tenant, ct);
        var balance = await GetBalanceAsync(tenant, product.Id, ct);
        if (balance.QuantityBaseUnits < quantity) throw new OperationalOperationException($"Insufficient stock for {product.Name}; available {balance.QuantityBaseUnits:0.###} {product.BaseUnit}.");
        var line = new InventorySaleLine { TenantId = tenant, ProductId = product.Id, BatchId = medicine.InventoryBatchId,
            BaseQuantity = quantity, Quantity = quantity, UnitCode = product.BaseUnit };
        var allocations = await AllocateSaleBatchesAsync(tenant, product, line, today, ct);
        foreach (var allocation in allocations)
        {
            Issue(balance, allocation.Quantity, out var unitCost, out var extended);
            AddMovement(tenant, actor, product.Id, allocation.BatchId, InventoryMovementType.AnimalTreatmentIssue,
                0, allocation.Quantity, unitCost, extended, "AnimalTreatmentAdministration", administrationId,
                medicine.Id, DeterministicTreatmentMovementKey(administrationId, allocation.BatchId));
        }
    }

    private static Guid DeterministicTreatmentMovementKey(Guid administrationId, Guid? batchId)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"animal-treatment:{administrationId:N}:{batchId?.ToString("N") ?? "none"}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    public async Task<IReadOnlyList<InventoryCategoryDetails>> GetCategoriesAsync(CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var rows = await Db.InventoryCategories.AsNoTracking().Where(x => x.TenantId == tenant).OrderBy(x => x.Name).ToListAsync(ct);
        return rows.Select(ToCategoryDetails).ToArray();
    }

    public async Task<InventoryCategoryDetails> CreateCategoryAsync(CreateInventoryCategoryRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        var name = request.Name.Trim();
        if (await Db.InventoryCategories.AnyAsync(x => x.TenantId == tenant && x.Name == name, ct))
            throw new OperationalOperationException("A category with this name already exists.");
        var item = new InventoryCategory { TenantId = tenant, Name = name, Description = CleanOptional(request.Description), IsMedicine = request.IsMedicine, CreatedBy = actor };
        Touch(item); Db.InventoryCategories.Add(item); AddAudit(tenant, "InventoryCategory", item.Id, "Created", actor, $"Category {name}.");
        await Db.SaveChangesAsync(ct); return ToCategoryDetails(item);
    }

    public async Task<InventoryCategoryDetails> UpdateCategoryAsync(Guid categoryId, UpdateInventoryCategoryRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        var item = await Db.InventoryCategories.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == categoryId, ct)
            ?? throw new OperationalOperationException("Category not found in this dairy.");
        CheckVersion(request.ExpectedRowVersion, item.RowVersion);
        var name = request.Name.Trim();
        if (await Db.InventoryCategories.AnyAsync(x => x.TenantId == tenant && x.Id != item.Id && x.Name == name, ct))
            throw new OperationalOperationException("A category with this name already exists.");
        if (!request.IsMedicine && await Db.InventoryProducts.AnyAsync(x => x.TenantId == tenant && x.CategoryId == item.Id && x.TracksExpiry, ct))
            throw new OperationalOperationException("This category has expiry-tracked products. Keep it marked as medicine or reconfigure those products first.");
        item.Name = name; item.Description = CleanOptional(request.Description); item.IsMedicine = request.IsMedicine; item.IsActive = request.IsActive;
        Touch(item); AddAudit(tenant, "InventoryCategory", item.Id, "Updated", actor, $"Category {name}; medicine={item.IsMedicine}; active={item.IsActive}.");
        await Db.SaveChangesAsync(ct); return ToCategoryDetails(item);
    }

    public async Task<IReadOnlyList<InventoryProductDetails>> GetProductsAsync(string? search, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var q = Db.InventoryProducts.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!string.IsNullOrWhiteSpace(search)) { var value = search.Trim(); q = q.Where(x => x.ProductCode.Contains(value) || x.Name.Contains(value)); }
        var rows = await q.OrderBy(x => x.Name).Take(500).ToListAsync(ct);
        return await Task.WhenAll(rows.Select(x => ToProductDetailsAsync(x, ct)));
    }

    public async Task<InventoryProductDetails?> GetProductAsync(Guid productId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var item = await Db.InventoryProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == productId, ct);
        return item is null ? null : await ToProductDetailsAsync(item, ct);
    }

    public async Task<InventoryProductDetails> CreateProductAsync(CreateInventoryProductRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        ValidateProduct(request);
        var code = request.ProductCode.Trim(); var name = request.Name.Trim(); var baseUnit = NormalizeUnit(request.BaseUnit);
        if (!await Db.InventoryCategories.AnyAsync(x => x.TenantId == tenant && x.Id == request.CategoryId && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active category in this dairy.");
        if (await Db.InventoryProducts.AnyAsync(x => x.TenantId == tenant && x.ProductCode == code, ct))
            throw new OperationalOperationException("A product with this code already exists.");
        var unitInputs = NormalizeUnits(request.Units, baseUnit);
        var item = new InventoryProduct
        {
            TenantId = tenant, CategoryId = request.CategoryId, ProductCode = code, Name = name, BaseUnit = baseUnit,
            PurchasePricePerBaseUnit = request.PurchasePricePerBaseUnit, SellingPricePerBaseUnit = request.SellingPricePerBaseUnit,
            TaxRatePercent = request.TaxRatePercent, TracksBatch = request.TracksBatch, TracksExpiry = request.TracksExpiry,
            MinimumStockBaseUnits = request.MinimumStockBaseUnits, CreatedBy = actor,
            Units = unitInputs.Select(x => new InventoryProductUnit { TenantId = tenant, UnitCode = x.UnitCode, UnitName = x.UnitName, BaseUnitsPerUnit = x.BaseUnitsPerUnit }).ToList()
        };
        Touch(item); Db.InventoryProducts.Add(item); AddAudit(tenant, "InventoryProduct", item.Id, "Created", actor, $"Product {code} · {name}.");
        await Db.SaveChangesAsync(ct); return await ToProductDetailsAsync(item, ct);
    }

    public async Task<InventoryProductDetails> UpdateProductAsync(Guid productId, UpdateInventoryProductRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.TracksExpiry && !request.TracksBatch) throw new OperationalOperationException("Expiry tracking requires batch tracking.");
        var product = await Db.InventoryProducts.Include(x => x.Units).SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == productId, ct)
            ?? throw new OperationalOperationException("Product not found in this dairy.");
        CheckVersion(request.ExpectedRowVersion, product.RowVersion);
        var hasMovements = await Db.InventoryStockMovements.AnyAsync(x => x.TenantId == tenant && x.ProductId == productId, ct);
        var units = NormalizeUnits(request.Units, product.BaseUnit);
        var oldUnits = product.Units.OrderBy(x => x.UnitCode).Select(x => (x.UnitCode, x.BaseUnitsPerUnit)).ToArray();
        var newUnits = units.OrderBy(x => x.UnitCode).Select(x => (x.UnitCode, x.BaseUnitsPerUnit)).ToArray();
        if (hasMovements && (product.TracksBatch != request.TracksBatch || product.TracksExpiry != request.TracksExpiry || !oldUnits.SequenceEqual(newUnits)))
            throw new OperationalOperationException("Batch tracking and unit conversions are locked after the first stock movement. Create a new product to change its stock basis.");
        if (product.CategoryId != request.CategoryId && !await Db.InventoryCategories.AnyAsync(x => x.TenantId == tenant && x.Id == request.CategoryId && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active category in this dairy.");
        product.CategoryId = request.CategoryId; product.Name = request.Name.Trim(); product.PurchasePricePerBaseUnit = request.PurchasePricePerBaseUnit;
        product.SellingPricePerBaseUnit = request.SellingPricePerBaseUnit; product.TaxRatePercent = request.TaxRatePercent;
        product.TracksBatch = request.TracksBatch; product.TracksExpiry = request.TracksExpiry; product.MinimumStockBaseUnits = request.MinimumStockBaseUnits;
        product.IsActive = request.IsActive; product.UpdatedAtUtc = DateTimeOffset.UtcNow; product.UpdatedBy = actor;
        if (!hasMovements)
        {
            Db.InventoryProductUnits.RemoveRange(product.Units);
            product.Units = units.Select(x => new InventoryProductUnit { TenantId = tenant, UnitCode = x.UnitCode, UnitName = x.UnitName, BaseUnitsPerUnit = x.BaseUnitsPerUnit }).ToList();
        }
        Touch(product); AddAudit(tenant, "InventoryProduct", product.Id, "Updated", actor, $"Product {product.ProductCode} updated.");
        await Db.SaveChangesAsync(ct); return await ToProductDetailsAsync(product, ct);
    }

    public async Task<IReadOnlyList<InventorySupplierDetails>> GetSuppliersAsync(string? search, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var q = Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!string.IsNullOrWhiteSpace(search)) { var value = search.Trim(); q = q.Where(x => x.SupplierCode.Contains(value) || x.Name.Contains(value)); }
        var rows = await q.OrderBy(x => x.Name).Take(500).ToListAsync(ct);
        return rows.Select(ToSupplierDetails).ToArray();
    }

    public async Task<InventorySupplierDetails> CreateSupplierAsync(CreateInventorySupplierRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        var code = request.SupplierCode.Trim(); var name = request.Name.Trim();
        if (await Db.InventorySuppliers.AnyAsync(x => x.TenantId == tenant && x.SupplierCode == code, ct))
            throw new OperationalOperationException("A supplier with this code already exists.");
        var item = new InventorySupplier { TenantId = tenant, SupplierCode = code, Name = name, Phone = CleanOptional(request.Phone),
            Address = CleanOptional(request.Address), TaxRegistrationNumber = CleanOptional(request.TaxRegistrationNumber), CreatedBy = actor };
        Touch(item); Db.InventorySuppliers.Add(item); AddAudit(tenant, "InventorySupplier", item.Id, "Created", actor, $"Supplier {code} · {name}.");
        await Db.SaveChangesAsync(ct); return ToSupplierDetails(item);
    }

    public async Task<InventorySupplierDetails> UpdateSupplierAsync(Guid supplierId, UpdateInventorySupplierRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        var item = await Db.InventorySuppliers.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == supplierId, ct)
            ?? throw new OperationalOperationException("Supplier not found in this dairy.");
        CheckVersion(request.ExpectedRowVersion, item.RowVersion);
        item.Name = request.Name.Trim(); item.Phone = CleanOptional(request.Phone); item.Address = CleanOptional(request.Address);
        item.TaxRegistrationNumber = CleanOptional(request.TaxRegistrationNumber); item.IsActive = request.IsActive;
        Touch(item); AddAudit(tenant, "InventorySupplier", item.Id, "Updated", actor, $"Supplier {item.SupplierCode}; active={item.IsActive}.");
        await Db.SaveChangesAsync(ct); return ToSupplierDetails(item);
    }

    public async Task<IReadOnlyList<InventoryPurchaseListItem>> GetPurchasesAsync(Guid? supplierId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var query = Db.InventoryPurchases.AsNoTracking().Where(x => x.TenantId == tenant);
        if (supplierId.HasValue) query = query.Where(x => x.SupplierId == supplierId.Value);
        return await query
            .OrderByDescending(x => x.PurchaseDate).ThenByDescending(x => x.CreatedAtUtc).Take(250)
            .Select(x => new InventoryPurchaseListItem(x.Id, x.InvoiceNumber,
                Db.InventorySuppliers.Where(s => s.TenantId == tenant && s.Id == x.SupplierId).Select(s => s.Name).FirstOrDefault() ?? "",
                x.PurchaseDate, x.Status, x.TotalAmount, x.AmountPaid, x.PaymentStatus,
                Db.InventoryPurchaseLines.Count(l => l.TenantId == tenant && l.PurchaseId == x.Id), x.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<InventoryPurchaseDetails?> GetPurchaseAsync(Guid purchaseId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var purchase = await Db.InventoryPurchases.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == purchaseId, ct);
        if (purchase is null) return null;
        var supplier = await Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == purchase.SupplierId).Select(x => x.Name).SingleAsync(ct);
        var productIds = purchase.Lines.Select(x => x.ProductId).ToArray();
        var products = await Db.InventoryProducts.AsNoTracking().Where(x => x.TenantId == tenant && productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var batchIds = purchase.Lines.Where(x => x.BatchId.HasValue).Select(x => x.BatchId!.Value).Distinct().ToArray();
        var batches = batchIds.Length == 0 ? new Dictionary<Guid, InventoryBatch>() : await Db.InventoryBatches.AsNoTracking().Where(x => x.TenantId == tenant && batchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var lineIds = purchase.Lines.Select(x => x.Id).ToArray();
        var returned = await Db.InventoryPurchaseReturnLines.AsNoTracking().Where(x => x.TenantId == tenant && lineIds.Contains(x.PurchaseLineId))
            .GroupBy(x => x.PurchaseLineId).Select(g => new { Id = g.Key, Qty = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        var lines = purchase.Lines.Select(x => new InventoryPurchaseLineDetails(x.Id, x.ProductId, products.GetValueOrDefault(x.ProductId)?.Name ?? "",
            x.BatchId, x.BatchId.HasValue ? batches.GetValueOrDefault(x.BatchId.Value)?.BatchNumber : x.BatchNumber,
            x.BatchId.HasValue ? batches.GetValueOrDefault(x.BatchId.Value)?.ExpiryDate : x.ExpiryDate,
            x.UnitCode, x.Quantity, returned.GetValueOrDefault(x.Id), x.UnitCost, x.DiscountAmount, x.TaxAmount, x.NetCostExcludingTax)).ToArray();
        return new(purchase.Id, purchase.InvoiceNumber, supplier, purchase.PurchaseDate, purchase.Status, purchase.Subtotal,
            purchase.DiscountAmount, purchase.TaxAmount, purchase.TotalAmount, purchase.AmountPaid, purchase.PaymentStatus,
            purchase.Remarks, lines, Convert.ToBase64String(purchase.RowVersion));
    }

    public async Task<Guid> CreatePurchaseAsync(CreateInventoryPurchaseRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.Lines is null || request.Lines.Count == 0) throw new OperationalOperationException("Add at least one purchase line and a valid request key.");
        if (request.Lines.GroupBy(x => x.ProductId.ToString("N") + ":" + (x.BatchNumber ?? "").Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new OperationalOperationException("Combine duplicate product and batch lines into one purchase line.");
        if (request.PurchaseDate == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid purchase date.");
        if (await Db.InventoryPurchases.AnyAsync(x => x.TenantId == tenant && (x.InvoiceNumber == request.InvoiceNumber.Trim() || x.IdempotencyKey == request.IdempotencyKey), ct))
            throw new OperationalOperationException("This purchase invoice number or request key has already been used.");
        if (!await Db.InventorySuppliers.AnyAsync(x => x.TenantId == tenant && x.Id == request.SupplierId && x.IsActive, ct)) throw new OperationalOperationException("Choose an active supplier in this dairy.");
        var purchase = new InventoryPurchase { TenantId = tenant, SupplierId = request.SupplierId, InvoiceNumber = request.InvoiceNumber.Trim(),
            PurchaseDate = request.PurchaseDate, IdempotencyKey = request.IdempotencyKey, Remarks = CleanOptional(request.Remarks), CreatedBy = actor };
        var productCache = new Dictionary<Guid, InventoryProduct>();
        foreach (var line in request.Lines)
        {
            if (!productCache.TryGetValue(line.ProductId, out var product))
                product = productCache[line.ProductId] = await Db.InventoryProducts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == line.ProductId && x.IsActive, ct)
                    ?? throw new OperationalOperationException("A purchase line contains an inactive or foreign product.");
            var factor = await GetUnitFactorAsync(product, line.UnitCode, ct);
            ValidateBatchDates(product, line.BatchNumber, line.ManufacturingDate, line.ExpiryDate);
            var baseQty = ToBaseQuantity(line.Quantity, factor);
            if (line.UnitCost < 0 || line.DiscountAmount < 0) throw new OperationalOperationException("Purchase cost and discount cannot be negative.");
            var gross = RoundMoney(line.Quantity * line.UnitCost);
            var discount = RoundMoney(line.DiscountAmount);
            if (discount > gross) throw new OperationalOperationException($"Discount exceeds the line cost for {product.Name}.");
            var taxable = gross - discount;
            var tax = RoundMoney(taxable * product.TaxRatePercent / 100m);
            purchase.Lines.Add(new InventoryPurchaseLine { TenantId = tenant, ProductId = product.Id, UnitCode = NormalizeUnit(line.UnitCode),
                Quantity = line.Quantity, BaseQuantity = baseQty, UnitCost = line.UnitCost, DiscountAmount = discount,
                TaxRatePercent = product.TaxRatePercent, TaxAmount = tax, NetCostExcludingTax = taxable,
                BatchNumber = CleanOptional(line.BatchNumber), ManufacturingDate = line.ManufacturingDate, ExpiryDate = line.ExpiryDate });
            purchase.Subtotal += gross; purchase.DiscountAmount += discount; purchase.TaxAmount += tax;
        }
        purchase.TotalAmount = RoundMoney(purchase.Subtotal - purchase.DiscountAmount + purchase.TaxAmount);
        var amountPaid = RoundMoney(request.AmountPaid);
        if (amountPaid < 0 || amountPaid > purchase.TotalAmount)
            throw new OperationalOperationException("Amount paid must be between zero and the purchase invoice total.");
        purchase.AmountPaid = amountPaid;
        purchase.PaymentStatus = purchase.AmountPaid == 0 ? "Unpaid" :
            purchase.AmountPaid == purchase.TotalAmount ? "Paid" : "PartiallyPaid";
        Touch(purchase); Db.InventoryPurchases.Add(purchase); AddAudit(tenant, "InventoryPurchase", purchase.Id, "DraftCreated", actor, $"Invoice {purchase.InvoiceNumber}; {purchase.Lines.Count} lines.");
        await Db.SaveChangesAsync(ct); return purchase.Id;
    }

    public async Task PostPurchaseAsync(Guid purchaseId, string? expectedRowVersion, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var purchase = await Db.InventoryPurchases.Include(x => x.Lines).SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == purchaseId, ct)
            ?? throw new OperationalOperationException("Purchase invoice not found in this dairy.");
        if (purchase.Status == InventoryDocumentStatus.Posted) { await tx.CommitAsync(ct); return; }
        if (purchase.Status != InventoryDocumentStatus.Draft) throw new OperationalOperationException("Only a draft purchase can be posted.");
        if (!string.IsNullOrWhiteSpace(expectedRowVersion)) CheckVersion(expectedRowVersion, purchase.RowVersion);
        var productIds = purchase.Lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await Db.InventoryProducts.Where(x => x.TenantId == tenant && productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (purchase.Lines.Count == 0) throw new OperationalOperationException("Cannot post a purchase without lines.");
        foreach (var line in purchase.Lines)
        {
            var product = products[line.ProductId];
            InventoryBatch? batch = null;
            if (product.TracksBatch)
            {
                if (string.IsNullOrWhiteSpace(line.BatchNumber)) throw new OperationalOperationException($"{product.Name} requires a batch number.");
                batch = await Db.InventoryBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.ProductId == product.Id && x.BatchNumber == line.BatchNumber, ct);
                if (batch is not null && (batch.ExpiryDate != line.ExpiryDate || batch.ManufacturingDate != line.ManufacturingDate))
                    throw new OperationalOperationException($"Batch {line.BatchNumber} already exists with different manufacturing or expiry dates.");
                if (batch is null)
                {
                    batch = new InventoryBatch { TenantId = tenant, ProductId = product.Id,
                        BatchNumber = line.BatchNumber, ManufacturingDate = line.ManufacturingDate, ExpiryDate = line.ExpiryDate };
                    Db.InventoryBatches.Add(batch);
                }
                line.BatchId = batch.Id;
            }
            else if (line.BatchId.HasValue || line.BatchNumber is not null) throw new OperationalOperationException($"{product.Name} is not configured for batch tracking.");
            var balance = await GetBalanceAsync(tenant, product.Id, ct);
            var unitCost = line.BaseQuantity == 0 ? 0m : line.NetCostExcludingTax / line.BaseQuantity;
            Receive(balance, line.BaseQuantity, unitCost, out var cost);
            AddMovement(tenant, actor, product.Id, batch?.Id, InventoryMovementType.PurchaseReceipt, line.BaseQuantity, 0,
                unitCost, cost, "Purchase", purchase.Id, line.Id);
        }
        purchase.Status = InventoryDocumentStatus.Posted; purchase.PostedAtUtc = DateTimeOffset.UtcNow; purchase.PostedBy = actor; Touch(purchase);
        AddAudit(tenant, "InventoryPurchase", purchase.Id, "Posted", actor, $"Invoice {purchase.InvoiceNumber}; {purchase.TotalAmount:0.00} INR; stock receipt and WAC updated; purchase tax excluded from valuation.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task<Guid> ReturnPurchaseAsync(Guid purchaseId, CreateInventoryPurchaseReturnRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.Lines is null || request.Lines.Count == 0) throw new OperationalOperationException("Add at least one line and a valid request key.");
        if (request.Lines.GroupBy(x => x.PurchaseLineId).Any(g => g.Count() > 1)) throw new OperationalOperationException("A purchase line can appear only once in one return.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await Db.InventoryPurchaseReturns.AnyAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct))
        {
            var duplicate = await Db.InventoryPurchaseReturns.SingleAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
            if (duplicate.PurchaseId != purchaseId || duplicate.ReturnNumber != request.ReturnNumber.Trim()) throw new OperationalOperationException("Request key already belongs to a different purchase return.");
            await tx.CommitAsync(ct); return duplicate.Id;
        }
        var purchase = await Db.InventoryPurchases.Include(x => x.Lines).SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == purchaseId && x.Status == InventoryDocumentStatus.Posted, ct)
            ?? throw new OperationalOperationException("Only a posted purchase can be returned.");
        if (await Db.InventoryPurchaseReturns.AnyAsync(x => x.TenantId == tenant && x.ReturnNumber == request.ReturnNumber.Trim(), ct)) throw new OperationalOperationException("Return number already exists.");
        var ret = new InventoryPurchaseReturn { TenantId = tenant, PurchaseId = purchaseId, ReturnNumber = request.ReturnNumber.Trim(), ReturnDate = request.ReturnDate,
            IdempotencyKey = request.IdempotencyKey, Reason = request.Reason.Trim(), CreatedBy = actor };
        foreach (var item in request.Lines)
        {
            var line = purchase.Lines.SingleOrDefault(x => x.Id == item.PurchaseLineId) ?? throw new OperationalOperationException("Return line does not belong to this purchase.");
            var already = await Db.InventoryPurchaseReturnLines.Where(x => x.TenantId == tenant && x.PurchaseLineId == line.Id).SumAsync(x => x.BaseQuantity, ct);
            var factor = await GetUnitFactorByCodeAsync(line.ProductId, line.UnitCode, ct);
            var baseQty = ToBaseQuantity(item.Quantity, factor);
            if (baseQty > line.BaseQuantity - already) throw new OperationalOperationException("Purchase return exceeds the unreturned quantity on the invoice.");
            var balance = await GetBalanceAsync(tenant, line.ProductId, ct);
            if (balance.QuantityBaseUnits < baseQty) throw new OperationalOperationException("Insufficient current stock to return this quantity to the supplier.");
            if (line.BatchId.HasValue)
            {
                var batchQty = await Db.InventoryStockMovements.Where(x => x.TenantId == tenant && x.BatchId == line.BatchId
                        && x.Type != InventoryMovementType.QuarantineReceipt)
                    .SumAsync(x => x.QuantityInBaseUnits - x.QuantityOutBaseUnits, ct);
                if (batchQty < baseQty) throw new OperationalOperationException("Insufficient quantity remains in the original batch for this supplier return.");
            }
            var proportion = baseQty / line.BaseQuantity;
            var amount = RoundMoney(line.NetCostExcludingTax * proportion + line.TaxAmount * proportion);
            ret.Lines.Add(new InventoryPurchaseReturnLine { TenantId = tenant, PurchaseLineId = line.Id, BatchId = line.BatchId,
                Quantity = item.Quantity, BaseQuantity = baseQty, Amount = amount }); ret.TotalAmount += amount;
            Issue(balance, baseQty, out var unitCost, out var cost);
            AddMovement(tenant, actor, line.ProductId, line.BatchId, InventoryMovementType.PurchaseReturn, 0, baseQty,
                unitCost, cost, "PurchaseReturn", ret.Id, line.Id);
        }
        if (ret.Lines.Count != request.Lines.Count) throw new OperationalOperationException("Duplicate purchase return lines are not supported.");
        Db.InventoryPurchaseReturns.Add(ret); AddAudit(tenant, "InventoryPurchaseReturn", ret.Id, "Posted", actor, $"Purchase {purchase.InvoiceNumber}; return {ret.ReturnNumber}; {ret.TotalAmount:0.00} INR.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return ret.Id;
    }

    public async Task<IReadOnlyList<InventoryStockItem>> GetStockAsync(string? search, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var q = Db.InventoryProducts.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!string.IsNullOrWhiteSpace(search)) { var value = search.Trim(); q = q.Where(x => x.Name.Contains(value) || x.ProductCode.Contains(value)); }
        var products = await q.OrderBy(x => x.Name).Take(500).ToListAsync(ct);
        var categories = await Db.InventoryCategories.AsNoTracking().Where(x => x.TenantId == tenant).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var balances = await Db.InventoryStockBalances.AsNoTracking().Where(x => x.TenantId == tenant)
            .ToDictionaryAsync(x => x.ProductId, ct);
        return products.Select(p => { balances.TryGetValue(p.Id, out var b); var qty = b?.QuantityBaseUnits ?? 0m;
            return new InventoryStockItem(p.Id, p.ProductCode, p.Name, categories.GetValueOrDefault(p.CategoryId, ""), p.BaseUnit,
                qty, b?.AverageCostPerBaseUnit ?? 0m, b?.InventoryValue ?? 0m, p.MinimumStockBaseUnits, qty <= p.MinimumStockBaseUnits); }).ToArray();
    }

    public async Task<IReadOnlyList<InventoryStockMovementDetails>> GetMovementsAsync(Guid? productId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var q = Db.InventoryStockMovements.AsNoTracking().Where(x => x.TenantId == tenant);
        if (productId.HasValue) q = q.Where(x => x.ProductId == productId.Value);
        return await q.OrderByDescending(x => x.OccurredAtUtc).Take(500)
            .Select(x => new InventoryStockMovementDetails(x.Id, x.ProductId,
                Db.InventoryProducts.Where(p => p.TenantId == tenant && p.Id == x.ProductId).Select(p => p.Name).FirstOrDefault() ?? "",
                x.BatchId, x.Type, x.QuantityInBaseUnits, x.QuantityOutBaseUnits, x.UnitCost, x.ExtendedCost,
                x.SourceType, x.SourceId, x.OccurredAtUtc)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<InventoryBatchDetails>> GetBatchesAsync(Guid? productId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var query = Db.InventoryBatches.AsNoTracking().Where(x => x.TenantId == tenant);
        if (productId.HasValue) query = query.Where(x => x.ProductId == productId.Value);
        var batches = await query.OrderBy(x => x.ProductId).ThenBy(x => x.ExpiryDate).ThenBy(x => x.BatchNumber)
            .Select(x => new { x.Id, x.ProductId, x.BatchNumber, x.ManufacturingDate, x.ExpiryDate, x.IsQuarantined,
                ProductName = Db.InventoryProducts.Where(p => p.TenantId == tenant && p.Id == x.ProductId).Select(p => p.Name).FirstOrDefault() ?? "" })
            .ToListAsync(ct);
        var ids = batches.Select(x => x.Id).ToArray();
        var quantities = ids.Length == 0 ? new Dictionary<Guid, decimal>() : await Db.InventoryStockMovements.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.BatchId.HasValue && ids.Contains(x.BatchId.Value) && x.Type != InventoryMovementType.QuarantineReceipt)
            .GroupBy(x => x.BatchId!.Value).Select(g => new { Id = g.Key, Qty = g.Sum(x => x.QuantityInBaseUnits - x.QuantityOutBaseUnits) })
            .ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        return batches.Select(x => new InventoryBatchDetails(x.Id, x.ProductId, x.ProductName, x.BatchNumber,
            x.ManufacturingDate, x.ExpiryDate, Math.Max(0m, quantities.GetValueOrDefault(x.Id)), x.IsQuarantined)).ToArray();
    }

    public async Task<IReadOnlyList<InventoryExpiryAlert>> GetExpiryAlertsAsync(bool includeExpired, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var businessDate = await GetBusinessDateAsync(tenant, ct);
        var categoryIds = await Db.InventoryCategories.AsNoTracking().Where(x => x.TenantId == tenant && x.IsMedicine).Select(x => x.Id).ToArrayAsync(ct);
        var batches = await Db.InventoryBatches.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpiryDate.HasValue
            && !x.IsQuarantined && categoryIds.Contains(Db.InventoryProducts.Where(p => p.TenantId == tenant && p.Id == x.ProductId).Select(p => p.CategoryId).FirstOrDefault()))
            .Select(x => new { x.Id, x.ProductId, x.BatchNumber, Expiry = x.ExpiryDate!.Value,
                Product = Db.InventoryProducts.Where(p => p.TenantId == tenant && p.Id == x.ProductId).Select(p => p.Name).FirstOrDefault() ?? "" })
            .ToListAsync(ct);
        var movementTotals = await Db.InventoryStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId.HasValue && x.Type != InventoryMovementType.QuarantineReceipt)
            .GroupBy(x => x.BatchId!.Value).Select(g => new { BatchId = g.Key, In = g.Sum(x => x.QuantityInBaseUnits), Out = g.Sum(x => x.QuantityOutBaseUnits) })
            .ToDictionaryAsync(x => x.BatchId, ct);
        return batches.Where(b => (includeExpired ? b.Expiry <= businessDate.AddDays(60) : b.Expiry >= businessDate && b.Expiry <= businessDate.AddDays(60)))
            .Select(b => new InventoryExpiryAlert(b.ProductId, b.Product, b.Id, b.BatchNumber, b.Expiry,
                Math.Max(0m, movementTotals.GetValueOrDefault(b.Id)?.In - movementTotals.GetValueOrDefault(b.Id)?.Out ?? 0m), b.Expiry < businessDate))
            .Where(x => x.RemainingBaseUnits > 0 && (includeExpired || !x.IsExpired)).OrderBy(x => x.ExpiryDate).ToArray();
    }

    public async Task<IReadOnlyList<InventorySaleListItem>> GetSalesAsync(CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        return await Db.InventorySales.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.SaleDate).Take(250)
            .Select(x => new InventorySaleListItem(x.Id, x.InvoiceNumber,
                Db.Farmers.Where(f => f.TenantId == tenant && f.Id == x.FarmerId).Select(f => f.FullName).FirstOrDefault() ?? "",
                x.SaleDate, x.Status, x.PaymentMethod, x.TotalAmount, x.AmountPaid, x.CreditAmount,
                Db.InventorySaleLines.Count(l => l.TenantId == tenant && l.SaleId == x.Id))).ToListAsync(ct);
    }

    public async Task<Guid> CreateSaleAsync(CreateInventorySaleRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.Lines is null || request.Lines.Count == 0) throw new OperationalOperationException("Add at least one sale line and a valid request key.");
        if (await Db.InventorySales.AnyAsync(x => x.TenantId == tenant && (x.InvoiceNumber == request.InvoiceNumber.Trim() || x.IdempotencyKey == request.IdempotencyKey), ct))
            throw new OperationalOperationException("This sales invoice number or request key has already been used.");
        if (!await Db.Farmers.AnyAsync(x => x.TenantId == tenant && x.Id == request.FarmerId && x.IsActive, ct)) throw new OperationalOperationException("Choose an active farmer in this dairy.");
        var sale = new InventorySale { TenantId = tenant, FarmerId = request.FarmerId, InvoiceNumber = request.InvoiceNumber.Trim(), SaleDate = request.SaleDate,
            PaymentMethod = request.PaymentMethod, IdempotencyKey = request.IdempotencyKey, Remarks = CleanOptional(request.Remarks), CreatedBy = actor };
        var products = await Db.InventoryProducts.Where(x => x.TenantId == tenant && request.Lines.Select(l => l.ProductId).Distinct().Contains(x.Id) && x.IsActive).ToDictionaryAsync(x => x.Id, ct);
        foreach (var input in request.Lines)
        {
            if (!products.TryGetValue(input.ProductId, out var product)) throw new OperationalOperationException("A sale line contains an inactive or foreign product.");
            var factor = await GetUnitFactorAsync(product, input.UnitCode, ct); var baseQty = ToBaseQuantity(input.Quantity, factor);
            if (input.BatchId.HasValue && !product.TracksBatch) throw new OperationalOperationException($"{product.Name} does not track batches.");
            var price = input.UnitPrice ?? product.SellingPricePerBaseUnit * factor;
            if (price < 0 || input.DiscountAmount < 0) throw new OperationalOperationException("Sale price and discount cannot be negative.");
            var gross = RoundMoney(input.Quantity * price); var discount = RoundMoney(input.DiscountAmount);
            if (discount > gross) throw new OperationalOperationException($"Discount exceeds sale line amount for {product.Name}.");
            var taxable = gross - discount; var tax = RoundMoney(taxable * product.TaxRatePercent / 100m); var total = RoundMoney(taxable + tax);
            sale.Lines.Add(new InventorySaleLine { TenantId = tenant, ProductId = product.Id, BatchId = input.BatchId,
                UnitCode = NormalizeUnit(input.UnitCode), Quantity = input.Quantity, BaseQuantity = baseQty,
                UnitPrice = price, DiscountAmount = discount, TaxRatePercent = product.TaxRatePercent, TaxAmount = tax, LineTotal = total });
            sale.Subtotal += gross; sale.DiscountAmount += discount; sale.TaxAmount += tax;
        }
        sale.TotalAmount = RoundMoney(sale.Subtotal - sale.DiscountAmount + sale.TaxAmount);
        var saleAmountPaid = RoundMoney(request.AmountPaid);
        if (saleAmountPaid < 0 || saleAmountPaid > sale.TotalAmount) throw new OperationalOperationException("Amount paid must be between zero and the invoice total.");
        if (request.PaymentMethod == InventorySalePaymentMethod.Credit && saleAmountPaid != 0) throw new OperationalOperationException("Credit sales cannot record an immediate payment; choose Partial for a mixed payment.");
        if (request.PaymentMethod != InventorySalePaymentMethod.Credit && request.PaymentMethod != InventorySalePaymentMethod.Partial && saleAmountPaid != sale.TotalAmount)
            throw new OperationalOperationException("Choose Partial when the customer pays only part of the invoice.");
        if (request.PaymentMethod == InventorySalePaymentMethod.Partial && (saleAmountPaid <= 0 || saleAmountPaid >= sale.TotalAmount))
            throw new OperationalOperationException("Partial payments must be greater than zero and less than the invoice total.");
        sale.AmountPaid = saleAmountPaid; sale.CreditAmount = sale.TotalAmount - saleAmountPaid;
        Touch(sale); Db.InventorySales.Add(sale); AddAudit(tenant, "InventorySale", sale.Id, "DraftCreated", actor, $"Invoice {sale.InvoiceNumber}; {sale.Lines.Count} lines.");
        await Db.SaveChangesAsync(ct); return sale.Id;
    }

    public async Task PostSaleAsync(Guid saleId, string? expectedRowVersion, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var sale = await Db.InventorySales.Include(x => x.Lines).SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == saleId, ct)
            ?? throw new OperationalOperationException("Sales invoice not found in this dairy.");
        if (sale.Status == InventoryDocumentStatus.Posted) { await tx.CommitAsync(ct); return; }
        if (sale.Status != InventoryDocumentStatus.Draft) throw new OperationalOperationException("Only a draft sale can be posted.");
        CheckVersion(expectedRowVersion, sale.RowVersion);
        if (!await Db.Farmers.AnyAsync(x => x.TenantId == tenant && x.Id == sale.FarmerId && x.IsActive, ct)) throw new OperationalOperationException("Farmer is no longer active in this dairy.");
        var today = await GetBusinessDateAsync(tenant, ct);
        var productIds = sale.Lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await Db.InventoryProducts.Where(x => x.TenantId == tenant && productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (sale.Lines.Count == 0) throw new OperationalOperationException("Cannot post a sale without lines.");
        foreach (var line in sale.Lines)
        {
            var product = products[line.ProductId]; var balance = await GetBalanceAsync(tenant, product.Id, ct);
            if (balance.QuantityBaseUnits < line.BaseQuantity) throw new OperationalOperationException($"Insufficient stock for {product.Name}. Available {balance.QuantityBaseUnits:0.###} {product.BaseUnit}, requested {line.BaseQuantity:0.###}.");
            var allocations = await AllocateSaleBatchesAsync(tenant, product, line, today, ct);
            var unitCost = balance.AverageCostPerBaseUnit; var totalCost = 0m;
            foreach (var allocation in allocations)
            {
                Issue(balance, allocation.Quantity, out var movementUnitCost, out var movementCost); totalCost += movementCost;
                AddMovement(tenant, actor, product.Id, allocation.BatchId, InventoryMovementType.SaleIssue, 0, allocation.Quantity,
                    movementUnitCost, movementCost, "Sale", sale.Id, line.Id);
            }
            line.CostAtSale = totalCost;
            if (unitCost < 0) throw new InvalidOperationException("Inventory average cost cannot be negative.");
        }
        sale.Status = InventoryDocumentStatus.Posted; sale.PostedAtUtc = DateTimeOffset.UtcNow; sale.PostedBy = actor; Touch(sale);
        if (sale.CreditAmount > 0)
        {
            var credit = new FarmerCreditTransaction { TenantId = tenant, FarmerId = sale.FarmerId, InvoiceSaleId = sale.Id,
                Type = FarmerCreditTransactionType.CreditSale, DebitAmount = sale.CreditAmount, SourceId = sale.Id,
                IdempotencyKey = Guid.NewGuid(), TransactionDate = sale.SaleDate, CreatedBy = actor };
            Db.FarmerCreditTransactions.Add(credit);
            Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry { TenantId = tenant, FarmerId = sale.FarmerId, EntryDate = sale.SaleDate,
                EntryType = FarmerLedgerEntryType.DebitAdjustment, SourceType = FarmerLedgerSourceType.Adjustment, SourceId = sale.Id,
                DebitAmount = sale.CreditAmount, Description = $"Inventory credit sale · {sale.InvoiceNumber}", PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor });
        }
        AddAudit(tenant, "InventorySale", sale.Id, "Posted", actor, $"Invoice {sale.InvoiceNumber}; total {sale.TotalAmount:0.00}; credit {sale.CreditAmount:0.00}; stock and farmer credit posted atomically.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task<InventorySaleDetails?> GetSaleAsync(Guid saleId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var sale = await Db.InventorySales.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == saleId, ct); if (sale is null) return null;
        var farmerName = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == sale.FarmerId).Select(x => x.FullName).SingleAsync(ct);
        var productNames = await Db.InventoryProducts.AsNoTracking().Where(x => x.TenantId == tenant && sale.Lines.Select(l => l.ProductId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var returnTotals = await Db.InventorySalesReturnLines.AsNoTracking().Where(x => x.TenantId == tenant && sale.Lines.Select(l => l.Id).Contains(x.SaleLineId))
            .GroupBy(x => x.SaleLineId).Select(g => new { Id = g.Key, Qty = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        var lines = sale.Lines.Select(x => new InventorySaleLineDetails(x.Id, x.ProductId, productNames.GetValueOrDefault(x.ProductId, ""), x.BatchId,
            x.UnitCode, x.Quantity, x.BaseQuantity, x.UnitPrice, x.LineTotal, x.CostAtSale, returnTotals.GetValueOrDefault(x.Id))).ToArray();
        return new(sale.Id, sale.InvoiceNumber, sale.FarmerId, farmerName, sale.SaleDate, sale.Status, sale.PaymentMethod,
            sale.Subtotal, sale.TaxAmount, sale.DiscountAmount, sale.TotalAmount, sale.AmountPaid, sale.CreditAmount, lines, Convert.ToBase64String(sale.RowVersion));
    }

    public async Task<Guid> ReturnSaleAsync(Guid saleId, CreateInventorySalesReturnRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.Lines is null || request.Lines.Count == 0) throw new OperationalOperationException("Add at least one return line and a valid request key.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var prior = await Db.InventorySalesReturns.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null) { if (prior.SaleId != saleId || prior.ReturnNumber != request.ReturnNumber.Trim()) throw new OperationalOperationException("Request key already belongs to a different return."); await tx.CommitAsync(ct); return prior.Id; }
        var sale = await Db.InventorySales.Include(x => x.Lines).SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == saleId && x.Status == InventoryDocumentStatus.Posted, ct)
            ?? throw new OperationalOperationException("Only a posted sale can be returned.");
        if (await Db.InventorySalesReturns.AnyAsync(x => x.TenantId == tenant && x.ReturnNumber == request.ReturnNumber.Trim(), ct)) throw new OperationalOperationException("Return number already exists.");
        var ret = new InventorySalesReturn { TenantId = tenant, SaleId = sale.Id, ReturnNumber = request.ReturnNumber.Trim(), ReturnDate = request.ReturnDate,
            Disposition = request.Disposition, IdempotencyKey = request.IdempotencyKey, Reason = request.Reason.Trim(), CreatedBy = actor };
        var productCache = new Dictionary<Guid, InventoryProduct>();
        foreach (var input in request.Lines)
        {
            var line = sale.Lines.SingleOrDefault(x => x.Id == input.SaleLineId) ?? throw new OperationalOperationException("A return line does not belong to this invoice.");
            var already = await Db.InventorySalesReturnLines.Where(x => x.TenantId == tenant && x.SaleLineId == line.Id).SumAsync(x => x.Quantity, ct);
            if (input.Quantity > line.Quantity - already) throw new OperationalOperationException("Returned quantity exceeds the unreturned quantity on this invoice.");
            var product = productCache.TryGetValue(line.ProductId, out var cached) ? cached : productCache[line.ProductId] = await Db.InventoryProducts.SingleAsync(x => x.TenantId == tenant && x.Id == line.ProductId, ct);
            var requestedBase = ToBaseQuantity(input.Quantity, await GetUnitFactorByCodeAsync(line.ProductId, line.UnitCode, ct));
            var movements = await Db.InventoryStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.SourceType == "Sale" && x.SourceId == sale.Id && x.SourceLineId == line.Id && x.QuantityOutBaseUnits > 0)
                .OrderBy(x => x.OccurredAtUtc).ToListAsync(ct);
            var remaining = requestedBase;
            foreach (var original in movements)
            {
                if (remaining <= 0) break;
                var priorBatchReturns = await Db.InventorySalesReturnLines.Where(x => x.TenantId == tenant && x.SaleLineId == line.Id && x.BatchId == original.BatchId).SumAsync(x => (decimal?)x.BaseQuantity, ct) ?? 0m;
                var availableForReturn = original.QuantityOutBaseUnits - priorBatchReturns;
                var take = Math.Min(remaining, availableForReturn); if (take <= 0) continue;
                var ratio = take / line.BaseQuantity; var creditAmount = RoundMoney(line.LineTotal * ratio);
                var returnLine = new InventorySalesReturnLine { TenantId = tenant, ReturnId = ret.Id, SaleLineId = line.Id, BatchId = original.BatchId,
                    Quantity = input.Quantity * take / requestedBase, BaseQuantity = take, CreditAmount = creditAmount };
                ret.Lines.Add(returnLine); ret.TotalCredit += creditAmount; remaining -= take;
                if (request.Disposition == InventoryReturnDisposition.Saleable)
                {
                    if (product.TracksExpiry && original.BatchId.HasValue)
                    {
                        var batch = await Db.InventoryBatches.SingleAsync(x => x.TenantId == tenant && x.Id == original.BatchId, ct);
                        var today = await GetBusinessDateAsync(tenant, ct);
                        if (batch.ExpiryDate.HasValue && batch.ExpiryDate.Value < today) throw new OperationalOperationException("Expired goods cannot be returned to saleable stock; choose Quarantine.");
                    }
                    var balance = await GetBalanceAsync(tenant, product.Id, ct); Receive(balance, take, original.UnitCost, out var wacCost);
                    AddMovement(tenant, actor, product.Id, original.BatchId, InventoryMovementType.SalesReturn, take, 0, original.UnitCost, wacCost, "SalesReturn", ret.Id, returnLine.Id);
                }
                else
                {
                    AddMovement(tenant, actor, product.Id, original.BatchId, InventoryMovementType.QuarantineReceipt,
                        take, 0, original.UnitCost, RoundMoney(original.UnitCost * take), "SalesReturn", ret.Id, returnLine.Id);
                }
            }
            if (remaining > 0.0001m) throw new OperationalOperationException("Sale return exceeds the quantity originally issued from stock.");
        }
        if (ret.Lines.Count == 0) throw new OperationalOperationException("No returnable quantity was selected.");
        Db.InventorySalesReturns.Add(ret);
        if (ret.TotalCredit > 0)
        {
            Db.FarmerCreditTransactions.Add(new FarmerCreditTransaction { TenantId = tenant, FarmerId = sale.FarmerId, InvoiceSaleId = sale.Id,
                Type = FarmerCreditTransactionType.SalesReturn, CreditAmount = ret.TotalCredit, SourceId = ret.Id, IdempotencyKey = Guid.NewGuid(), TransactionDate = ret.ReturnDate, CreatedBy = actor });
            Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry { TenantId = tenant, FarmerId = sale.FarmerId, EntryDate = ret.ReturnDate,
                EntryType = FarmerLedgerEntryType.CreditAdjustment, SourceType = FarmerLedgerSourceType.Adjustment, SourceId = ret.Id,
                CreditAmount = ret.TotalCredit, Description = $"Sales return · {sale.InvoiceNumber}", PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor });
        }
        AddAudit(tenant, "InventorySalesReturn", ret.Id, "Posted", actor, $"Sale {sale.InvoiceNumber}; {request.Disposition}; return credit {ret.TotalCredit:0.00} INR.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return ret.Id;
    }

    public async Task AdjustStockAsync(InventoryStockAdjustmentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A valid idempotency key is required.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await Db.InventoryStockMovements.AnyAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct)) { await tx.CommitAsync(ct); return; }
        var product = await Db.InventoryProducts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.ProductId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active product in this dairy.");
        if (product.TracksBatch && !request.BatchId.HasValue) throw new OperationalOperationException("A batch-tracked adjustment must reference a batch.");
        if (request.BatchId.HasValue && !await Db.InventoryBatches.AnyAsync(x => x.TenantId == tenant && x.Id == request.BatchId && x.ProductId == product.Id, ct)) throw new OperationalOperationException("Batch does not belong to this product and dairy.");
        var balance = await GetBalanceAsync(tenant, product.Id, ct);
        if (!request.IncreaseStock && request.QuantityBaseUnits > balance.QuantityBaseUnits) throw new OperationalOperationException("Adjustment would make stock negative; negative stock is never permitted.");
        decimal unitCost, extended;
        if (request.IncreaseStock)
        {
            if (balance.QuantityBaseUnits == 0 && !request.UnitCost.HasValue)
                throw new OperationalOperationException("Enter a unit cost when adding stock to an empty balance.");
            unitCost = request.UnitCost ?? balance.AverageCostPerBaseUnit;
            if (unitCost < 0) throw new OperationalOperationException("Adjustment cost cannot be negative.");
            Receive(balance, request.QuantityBaseUnits, unitCost, out extended);
        }
        else Issue(balance, request.QuantityBaseUnits, out unitCost, out extended);
        AddMovement(tenant, actor, product.Id, request.BatchId, request.IncreaseStock ? InventoryMovementType.AdjustmentIn : InventoryMovementType.AdjustmentOut,
            request.IncreaseStock ? request.QuantityBaseUnits : 0, request.IncreaseStock ? 0 : request.QuantityBaseUnits,
            unitCost, extended, "Adjustment", request.IdempotencyKey, request.IdempotencyKey, request.IdempotencyKey);
        AddAudit(tenant, "InventoryStockMovement", request.IdempotencyKey, "Adjusted", actor, $"{product.Name}; {(request.IncreaseStock ? "increase" : "decrease")} {request.QuantityBaseUnits:0.###} {product.BaseUnit}; {request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task<FarmerCreditLedger?> GetFarmerCreditAsync(Guid farmerId, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var farmer = await Db.Farmers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == farmerId, ct);
        if (farmer is null) return null;
        var rows = await Db.FarmerCreditTransactions.AsNoTracking().Where(x => x.TenantId == tenant && x.FarmerId == farmerId)
            .OrderBy(x => x.TransactionDate).ThenBy(x => x.PostedAtUtc).ToListAsync(ct);
        var invoices = await Db.InventorySales.AsNoTracking().Where(x => x.TenantId == tenant && x.FarmerId == farmerId && x.Status == InventoryDocumentStatus.Posted)
            .OrderBy(x => x.SaleDate).ThenBy(x => x.InvoiceNumber).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.InvoiceNumber, x.SaleDate }).ToListAsync(ct);
        var balances = rows.Where(x => x.InvoiceSaleId.HasValue).GroupBy(x => x.InvoiceSaleId!.Value)
            .ToDictionary(x => x.Key, x => x.Sum(t => t.DebitAmount - t.CreditAmount));
        var openInvoices = FarmerCreditAccounting.ApplyStoreCredits(invoices.Select(x => new OutstandingFarmerInvoice(
            x.Id, x.InvoiceNumber, x.SaleDate, balances.GetValueOrDefault(x.Id))));
        var openByInvoice = openInvoices.ToDictionary(x => x.SaleId, x => x.Outstanding);
        var invoiceDetails = invoices.Select(x => new FarmerCreditInvoice(x.Id, x.InvoiceNumber, x.SaleDate,
            Math.Max(0m, balances.GetValueOrDefault(x.Id)), openByInvoice.GetValueOrDefault(x.Id))).ToArray();
        var txDetails = rows.Select(x => new FarmerCreditTransactionDetails(x.Id, x.InvoiceSaleId, x.Type, x.TransactionDate, x.DebitAmount, x.CreditAmount, x.PostedAtUtc)).ToArray();
        return new FarmerCreditLedger(farmerId, farmer.FullName, Math.Max(0m, invoiceDetails.Sum(x => x.Outstanding)), invoiceDetails, txDetails);
    }

    public async Task<FarmerCreditRecoveryDetails> RecordCreditRepaymentAsync(Guid farmerId, RecordFarmerCreditRepaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = await RequireAccessAsync(ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.Amount <= 0) throw new OperationalOperationException("Enter a positive repayment amount and request key.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var duplicate = await Db.FarmerCreditRecoveries.Include(x => x.Allocations).SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (duplicate is not null) { if (duplicate.FarmerId != farmerId || duplicate.Amount != request.Amount || duplicate.Type != FarmerCreditTransactionType.ManualRepayment) throw new OperationalOperationException("Request key already belongs to a different repayment."); var replay = await GetRecoveryDetailsAsync(duplicate, ct); await tx.CommitAsync(ct); return replay; }
        if (!await Db.Farmers.AnyAsync(x => x.TenantId == tenant && x.Id == farmerId && x.IsActive, ct)) throw new OperationalOperationException("Choose an active farmer in this dairy.");
        var invoices = await FarmerCreditAccounting.GetOutstandingInvoicesAsync(Db, tenant, farmerId, ct); var outstanding = invoices.Sum(x => x.Outstanding);
        if (request.Amount > outstanding) throw new OperationalOperationException($"Repayment exceeds outstanding farmer credit of {outstanding:0.00}.");
        var recovery = new FarmerCreditRecovery { TenantId = tenant, FarmerId = farmerId, Amount = request.Amount, Type = FarmerCreditTransactionType.ManualRepayment,
            IdempotencyKey = request.IdempotencyKey, RecoveryDate = request.PaymentDate, CreatedBy = actor };
        var allocations = FarmerCreditAccounting.Allocate(invoices, request.Amount);
        foreach (var item in allocations)
        {
            var credit = new FarmerCreditTransaction { TenantId = tenant, FarmerId = farmerId, InvoiceSaleId = item.InvoiceSaleId, Type = FarmerCreditTransactionType.ManualRepayment,
                CreditAmount = item.ProposedAmount, SourceId = recovery.Id, IdempotencyKey = Guid.NewGuid(), TransactionDate = request.PaymentDate, CreatedBy = actor };
            recovery.Allocations.Add(new FarmerCreditRecoveryAllocation { TenantId = tenant, InvoiceSaleId = item.InvoiceSaleId, Amount = item.ProposedAmount, FarmerCreditTransactionId = credit.Id });
            Db.FarmerCreditTransactions.Add(credit);
        }
        Db.FarmerCreditRecoveries.Add(recovery);
        Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry { TenantId = tenant, FarmerId = farmerId, EntryDate = request.PaymentDate,
            EntryType = FarmerLedgerEntryType.CreditAdjustment, SourceType = FarmerLedgerSourceType.Adjustment, SourceId = recovery.Id,
            CreditAmount = request.Amount, Description = "Farmer inventory credit repayment", PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor });
        AddAudit(tenant, "FarmerCreditRecovery", recovery.Id, "ManualRepaymentPosted", actor, $"Farmer {farmerId}; {request.Amount:0.00} INR; oldest invoice first.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(recovery.Id, null, recovery.Amount, allocations, recovery.Type);
    }

    public async Task<InventoryDashboardSummary> GetDashboardAsync(CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var stock = await GetStockAsync(null, ct);
        var alerts = await GetExpiryAlertsAsync(false, ct); var expired = await GetExpiredAlertsAsync(ct);
        var active = await Db.InventoryProducts.CountAsync(x => x.TenantId == tenant && x.IsActive, ct);
        var purchasesGross = await Db.InventoryPurchases.Where(x => x.TenantId == tenant && x.Status == InventoryDocumentStatus.Posted).SumAsync(x => (decimal?)x.TotalAmount, ct) ?? 0m;
        var purchasesReturned = await Db.InventoryPurchaseReturns.Where(x => x.TenantId == tenant).SumAsync(x => (decimal?)x.TotalAmount, ct) ?? 0m;
        var salesGross = await Db.InventorySales.Where(x => x.TenantId == tenant && x.Status == InventoryDocumentStatus.Posted).SumAsync(x => (decimal?)x.TotalAmount, ct) ?? 0m;
        var salesReturned = await Db.InventorySalesReturns.Where(x => x.TenantId == tenant).SumAsync(x => (decimal?)x.TotalCredit, ct) ?? 0m;
        var credit = (await GetFarmerCreditReportAsync(ct)).Sum(x => x.Outstanding);
        var recovered = await Db.FarmerCreditRecoveries.Where(x => x.TenantId == tenant && x.Type != FarmerCreditTransactionType.Reversal)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var reversed = await Db.FarmerCreditRecoveries.Where(x => x.TenantId == tenant && x.Type == FarmerCreditTransactionType.Reversal)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var low = stock.Where(x => x.IsLowStock).ToArray();
        var stockByUnit = stock.Where(x => x.QuantityOnHand > 0).GroupBy(x => x.BaseUnit, StringComparer.OrdinalIgnoreCase)
            .Select(g => new InventoryStockByUnit(g.Key, g.Sum(x => x.QuantityOnHand))).OrderBy(x => x.Unit).ToArray();
        return new(active, stockByUnit, stock.Sum(x => x.InventoryValue), low.Length, alerts.Count, expired.Count,
            Math.Max(0m, purchasesGross - purchasesReturned), Math.Max(0m, salesGross - salesReturned), credit,
            Math.Max(0m, recovered - reversed), low,
            alerts.Concat(expired).OrderBy(x => x.ExpiryDate).ToArray());
    }

    public async Task<IReadOnlyList<InventoryReportRow>> GetStockReportAsync(CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct); var stocks = await GetStockAsync(null, ct);
        var lines = await Db.InventorySaleLines.AsNoTracking().Where(x => x.TenantId == tenant
            && Db.InventorySales.Any(s => s.TenantId == tenant && s.Id == x.SaleId && s.Status == InventoryDocumentStatus.Posted)).ToListAsync(ct);
        var lineIds = lines.Select(x => x.Id).ToArray();
        var returned = lineIds.Length == 0 ? new Dictionary<Guid, (decimal Qty, decimal Credit)>()
            : await Db.InventorySalesReturnLines.AsNoTracking().Where(x => x.TenantId == tenant && lineIds.Contains(x.SaleLineId))
                .GroupBy(x => x.SaleLineId).Select(g => new { Id = g.Key, Qty = g.Sum(x => x.BaseQuantity), Credit = g.Sum(x => x.CreditAmount) })
                .ToDictionaryAsync(x => x.Id, x => (x.Qty, x.Credit), ct);
        var sold = lines.GroupBy(x => x.ProductId).ToDictionary(g => g.Key,
            g => (Qty: g.Sum(x => Math.Max(0m, x.BaseQuantity - returned.GetValueOrDefault(x.Id).Qty)),
                Total: g.Sum(x => Math.Max(0m, x.LineTotal - returned.GetValueOrDefault(x.Id).Credit))));
        return stocks.Select(x => new InventoryReportRow(x.ProductCode, x.ProductName, x.CategoryName, x.QuantityOnHand,
            x.AverageCostPerBaseUnit, x.InventoryValue, sold.GetValueOrDefault(x.ProductId).Qty,
            sold.GetValueOrDefault(x.ProductId).Total)).ToArray();
    }

    public async Task<IReadOnlyList<InventorySlowMovingItem>> GetSlowMovingStockAsync(int noSaleDays, CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var thresholdDays = Math.Clamp(noSaleDays, 1, 3650);
        var today = await GetBusinessDateAsync(tenant, ct);
        var cutoff = today.AddDays(-thresholdDays);
        var stock = (await GetStockAsync(null, ct)).Where(x => x.QuantityOnHand > 0).ToArray();
        if (stock.Length == 0) return [];
        var productIds = stock.Select(x => x.ProductId).ToArray();
        var lastSales = await (from line in Db.InventorySaleLines.AsNoTracking()
            join sale in Db.InventorySales.AsNoTracking() on new { line.SaleId, line.TenantId } equals new { SaleId = sale.Id, sale.TenantId }
            where line.TenantId == tenant && productIds.Contains(line.ProductId) && sale.Status == InventoryDocumentStatus.Posted
            group sale by line.ProductId into rows
            select new { ProductId = rows.Key, LastSaleDate = rows.Max(x => x.SaleDate) })
            .ToDictionaryAsync(x => x.ProductId, x => x.LastSaleDate, ct);
        return stock.Select(item =>
            {
                var hasSale = lastSales.TryGetValue(item.ProductId, out var lastSaleDate);
                return new { Item = item, HasSale = hasSale, LastSaleDate = hasSale ? lastSaleDate : (DateOnly?)null };
            })
            .Where(x => !x.LastSaleDate.HasValue || x.LastSaleDate.Value <= cutoff)
            .Select(x => new InventorySlowMovingItem(x.Item.ProductId, x.Item.ProductCode, x.Item.ProductName,
                x.Item.BaseUnit, x.Item.QuantityOnHand, x.LastSaleDate,
                x.LastSaleDate.HasValue ? today.DayNumber - x.LastSaleDate.Value.DayNumber : null))
            .OrderByDescending(x => x.DaysSinceLastSale ?? int.MaxValue).ThenBy(x => x.ProductName).ToArray();
    }

    public async Task<IReadOnlyList<InventorySalesReportRow>> GetSalesReportAsync(CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var sales = await Db.InventorySales.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == InventoryDocumentStatus.Posted)
            .OrderByDescending(x => x.SaleDate).ThenBy(x => x.InvoiceNumber).ToListAsync(ct);
        var ids = sales.Select(x => x.Id).ToArray();
        var returns = ids.Length == 0 ? new Dictionary<Guid, decimal>() : await Db.InventorySalesReturns.AsNoTracking()
            .Where(x => x.TenantId == tenant && ids.Contains(x.SaleId)).GroupBy(x => x.SaleId)
            .Select(g => new { Id = g.Key, Total = g.Sum(x => x.TotalCredit) }).ToDictionaryAsync(x => x.Id, x => x.Total, ct);
        var farmers = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && sales.Select(s => s.FarmerId).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        return sales.Select(x => { var returned = returns.GetValueOrDefault(x.Id); return new InventorySalesReportRow(x.Id, x.InvoiceNumber,
            farmers.GetValueOrDefault(x.FarmerId, ""), x.SaleDate, x.TotalAmount, returned, Math.Max(0m, x.TotalAmount - returned), x.AmountPaid, x.CreditAmount); }).ToArray();
    }

    public async Task<IReadOnlyList<FarmerCreditReportRow>> GetFarmerCreditReportAsync(CancellationToken ct)
    {
        var tenant = await RequireAccessAsync(ct);
        var invoices = await Db.InventorySales.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == InventoryDocumentStatus.Posted)
            .OrderBy(x => x.SaleDate).ThenBy(x => x.InvoiceNumber).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.FarmerId, x.InvoiceNumber, x.SaleDate }).ToListAsync(ct);
        if (invoices.Count == 0) return [];
        var ids = invoices.Select(x => x.Id).ToArray();
        var transactions = await Db.FarmerCreditTransactions.AsNoTracking().Where(x => x.TenantId == tenant && x.InvoiceSaleId.HasValue && ids.Contains(x.InvoiceSaleId.Value))
            .GroupBy(x => x.InvoiceSaleId!.Value).Select(g => new { Id = g.Key, Balance = g.Sum(x => x.DebitAmount - x.CreditAmount) }).ToDictionaryAsync(x => x.Id, x => x.Balance, ct);
        var openByFarmer = invoices.GroupBy(x => x.FarmerId).ToDictionary(group => group.Key,
            group => FarmerCreditAccounting.ApplyStoreCredits(group.Select(x => new OutstandingFarmerInvoice(x.Id,
                x.InvoiceNumber, x.SaleDate, transactions.GetValueOrDefault(x.Id)))));
        var open = openByFarmer.SelectMany(group => group.Value.Select(invoice => new
            { FarmerId = group.Key, invoice.SaleDate, invoice.Outstanding })).Where(x => x.Outstanding > 0).ToArray();
        var farmerIds = open.Select(i => i.FarmerId).Distinct().ToArray();
        if (farmerIds.Length == 0) return [];
        var farmers = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && farmerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);
        return open.GroupBy(x => x.FarmerId).Select(g =>
        {
            var farmer = farmers[g.Key]; return new FarmerCreditReportRow(g.Key, farmer.FarmerCode, farmer.FullName,
                g.Sum(x => x.Outstanding), g.Count(), g.Min(x => x.SaleDate));
        }).OrderByDescending(x => x.Outstanding).ToArray();
    }

    internal async Task<Guid> RequireAccessAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.InventoryManage, ct))
            throw new UnauthorizedAccessException("Owner access or the Inventory.Manage permission is required.");
        return tenant;
    }

    private static InventoryCategoryDetails ToCategoryDetails(InventoryCategory item) =>
        new(item.Id, item.Name, item.Description, item.IsMedicine, item.IsActive, Convert.ToBase64String(item.RowVersion));

    private static InventorySupplierDetails ToSupplierDetails(InventorySupplier item) =>
        new(item.Id, item.SupplierCode, item.Name, item.Phone, item.Address, item.TaxRegistrationNumber,
            item.IsActive, Convert.ToBase64String(item.RowVersion));

    private async Task<IReadOnlyList<InventoryExpiryAlert>> GetExpiredAlertsAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId(); var today = await GetBusinessDateAsync(tenant, ct);
        var ids = await Db.InventoryCategories.AsNoTracking().Where(x => x.TenantId == tenant && x.IsMedicine).Select(x => x.Id).ToArrayAsync(ct);
        var batches = await Db.InventoryBatches.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpiryDate.HasValue && x.ExpiryDate < today)
            .Join(Db.InventoryProducts.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.CategoryId)), b => new { b.ProductId, b.TenantId }, p => new { ProductId = p.Id, p.TenantId }, (b, p) => new { b.Id, b.ProductId, b.BatchNumber, Expiry = b.ExpiryDate!.Value, Product = p.Name }).ToListAsync(ct);
        var totals = await Db.InventoryStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId.HasValue && x.Type != InventoryMovementType.QuarantineReceipt)
            .GroupBy(x => x.BatchId!.Value).Select(g => new { Id = g.Key, Qty = g.Sum(x => x.QuantityInBaseUnits - x.QuantityOutBaseUnits) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        return batches.Select(x => new InventoryExpiryAlert(x.ProductId, x.Product, x.Id, x.BatchNumber, x.Expiry, Math.Max(0m, totals.GetValueOrDefault(x.Id)), true))
            .Where(x => x.RemainingBaseUnits > 0).ToArray();
    }

    private async Task<InventoryProductDetails> ToProductDetailsAsync(InventoryProduct item, CancellationToken ct)
    {
        var tenant = item.TenantId;
        var category = await Db.InventoryCategories.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == item.CategoryId).Select(x => x.Name).SingleAsync(ct);
        var units = await Db.InventoryProductUnits.AsNoTracking().Where(x => x.TenantId == tenant && x.ProductId == item.Id)
            .OrderBy(x => x.UnitName).Select(x => new InventoryProductUnitInput(x.UnitCode, x.UnitName, x.BaseUnitsPerUnit)).ToArrayAsync(ct);
        var balance = await Db.InventoryStockBalances.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.ProductId == item.Id, ct);
        return new(item.Id, item.CategoryId, category, item.ProductCode, item.Name, item.BaseUnit, item.PurchasePricePerBaseUnit,
            item.SellingPricePerBaseUnit, item.TaxRatePercent, item.TracksBatch, item.TracksExpiry, item.MinimumStockBaseUnits,
            balance?.QuantityBaseUnits ?? 0m, balance?.AverageCostPerBaseUnit ?? 0m, balance?.InventoryValue ?? 0m,
            item.IsActive, units, Convert.ToBase64String(item.RowVersion));
    }

    private async Task<InventoryStockBalance> GetBalanceAsync(Guid tenant, Guid productId, CancellationToken ct)
    {
        var balance = await Db.InventoryStockBalances.SingleOrDefaultAsync(x => x.TenantId == tenant && x.ProductId == productId, ct);
        if (balance is not null) return balance;
        balance = new InventoryStockBalance { TenantId = tenant, ProductId = productId };
        Touch(balance); Db.InventoryStockBalances.Add(balance); return balance;
    }

    private async Task<decimal> GetUnitFactorAsync(InventoryProduct product, string code, CancellationToken ct)
    {
        var normalized = NormalizeUnit(code);
        if (normalized == product.BaseUnit) return 1m;
        return await Db.InventoryProductUnits.Where(x => x.TenantId == product.TenantId && x.ProductId == product.Id && x.UnitCode == normalized)
            .Select(x => (decimal?)x.BaseUnitsPerUnit).SingleOrDefaultAsync(ct)
            ?? throw new OperationalOperationException($"Unit '{normalized}' is not configured for {product.Name}.");
    }

    private async Task<decimal> GetUnitFactorByCodeAsync(Guid productId, string code, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var product = await Db.InventoryProducts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == productId, ct)
            ?? throw new OperationalOperationException("Product not found."); return await GetUnitFactorAsync(product, code, ct);
    }

    private async Task<IReadOnlyList<BatchAllocation>> AllocateSaleBatchesAsync(Guid tenant, InventoryProduct product, InventorySaleLine line, DateOnly today, CancellationToken ct)
    {
        if (!product.TracksBatch && !product.TracksExpiry)
        {
            if (line.BatchId.HasValue) throw new OperationalOperationException($"{product.Name} does not track batches.");
            return [new BatchAllocation(null, line.BaseQuantity)];
        }
        var batches = Db.InventoryBatches.AsNoTracking().Where(x => x.TenantId == tenant && x.ProductId == product.Id && !x.IsQuarantined);
        if (line.BatchId.HasValue) batches = batches.Where(x => x.Id == line.BatchId.Value);
        if (product.TracksExpiry) batches = batches.Where(x => x.ExpiryDate.HasValue && x.ExpiryDate >= today);
        var rows = await batches.OrderBy(x => x.ExpiryDate ?? DateOnly.MaxValue).ThenBy(x => x.ReceivedAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        if (line.BatchId.HasValue && rows.Count == 0) throw new OperationalOperationException("The selected batch is expired, quarantined, or does not belong to this product.");
        var ids = rows.Select(x => x.Id).ToArray();
        var stock = await Db.InventoryStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.BatchId.HasValue && ids.Contains(x.BatchId.Value) && x.Type != InventoryMovementType.QuarantineReceipt)
            .GroupBy(x => x.BatchId!.Value).Select(g => new { Id = g.Key, Qty = g.Sum(x => x.QuantityInBaseUnits - x.QuantityOutBaseUnits) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        var remaining = line.BaseQuantity; var result = new List<BatchAllocation>();
        foreach (var batch in rows)
        {
            var qty = Math.Min(remaining, Math.Max(0m, stock.GetValueOrDefault(batch.Id)));
            if (qty <= 0) continue; result.Add(new BatchAllocation(batch.Id, qty)); remaining -= qty; if (remaining <= 0) break;
        }
        if (remaining > 0.0001m) throw new OperationalOperationException($"Insufficient unexpired batch stock for {product.Name}; {remaining:0.###} {product.BaseUnit} is unavailable.");
        return result;
    }

    private async Task<DateOnly> GetBusinessDateAsync(Guid tenant, CancellationToken ct)
    {
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenant).Select(x => x.TimeZoneId).SingleOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(zoneId)) return DateOnly.FromDateTime(DateTime.UtcNow);
        try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zoneId)).DateTime); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The dairy time zone is invalid; update its collection rules before reviewing medicine expiry."); }
    }

    private void AddMovement(Guid tenant, string actor, Guid productId, Guid? batchId, InventoryMovementType type,
        decimal qtyIn, decimal qtyOut, decimal unitCost, decimal extended, string sourceType, Guid sourceId, Guid sourceLineId, Guid? idempotency = null)
    {
        Db.InventoryStockMovements.Add(new InventoryStockMovement { TenantId = tenant, ProductId = productId, BatchId = batchId,
            Type = type, QuantityInBaseUnits = qtyIn, QuantityOutBaseUnits = qtyOut, UnitCost = unitCost, ExtendedCost = extended,
            SourceType = sourceType, SourceId = sourceId, SourceLineId = sourceLineId, IdempotencyKey = idempotency ?? Guid.NewGuid(), CreatedBy = actor });
    }

    private void Touch(InventoryCategory x) { if (!Db.Database.IsSqlServer()) x.RowVersion = NewVersion(); }
    private void Touch(InventoryProduct x) { if (!Db.Database.IsSqlServer()) x.RowVersion = NewVersion(); }
    private void Touch(InventorySupplier x) { if (!Db.Database.IsSqlServer()) x.RowVersion = NewVersion(); }
    private void Touch(InventoryPurchase x) { if (!Db.Database.IsSqlServer()) x.RowVersion = NewVersion(); }
    private void Touch(InventorySale x) { if (!Db.Database.IsSqlServer()) x.RowVersion = NewVersion(); }
    private void Touch(InventoryStockBalance x) { if (!Db.Database.IsSqlServer()) x.RowVersion = NewVersion(); }
    private static byte[] NewVersion() => RandomNumberGenerator.GetBytes(8);
    private static decimal RoundMoney(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string NormalizeUnit(string value) => value.Trim().ToUpperInvariant();
    private static decimal ToBaseQuantity(decimal qty, decimal factor)
    {
        var value = decimal.Round(qty * factor, 3, MidpointRounding.AwayFromZero);
        if (qty <= 0 || factor <= 0 || value <= 0) throw new OperationalOperationException("Quantity and unit conversion must produce a positive base quantity.");
        return value;
    }
    private static void ValidateProduct(CreateInventoryProductRequest r)
    {
        if (r.TracksExpiry && !r.TracksBatch) throw new OperationalOperationException("Expiry tracking requires batch tracking.");
        if (r.TaxRatePercent is < 0 or > 100 || r.PurchasePricePerBaseUnit < 0 || r.SellingPricePerBaseUnit < 0 || r.MinimumStockBaseUnits < 0)
            throw new OperationalOperationException("Prices, tax and minimum stock must be non-negative; tax cannot exceed 100%.");
    }
    private static IReadOnlyList<InventoryProductUnitInput> NormalizeUnits(IReadOnlyList<InventoryProductUnitInput>? inputs, string baseUnit)
    {
        var rows = new Dictionary<string, InventoryProductUnitInput>(StringComparer.OrdinalIgnoreCase)
        { [baseUnit] = new(baseUnit, baseUnit, 1m) };
        foreach (var row in inputs ?? [])
        {
            var code = NormalizeUnit(row.UnitCode); if (row.BaseUnitsPerUnit <= 0) throw new OperationalOperationException("Unit conversion factors must be positive.");
            if (rows.TryGetValue(code, out var existing))
            { if (code != baseUnit || row.BaseUnitsPerUnit != 1m) throw new OperationalOperationException($"Unit code {code} is duplicated or conflicts with the base unit."); continue; }
            rows.Add(code, new(code, row.UnitName.Trim(), row.BaseUnitsPerUnit));
        }
        return rows.Values.ToArray();
    }
    private static void ValidateBatchDates(InventoryProduct product, string? batchNumber, DateOnly? manufacture, DateOnly? expiry)
    {
        if (product.TracksBatch && string.IsNullOrWhiteSpace(batchNumber)) throw new OperationalOperationException($"{product.Name} requires a batch number on every purchase.");
        if (product.TracksExpiry && !expiry.HasValue) throw new OperationalOperationException($"{product.Name} requires an expiry date on every purchase.");
        if (!product.TracksExpiry && expiry.HasValue) throw new OperationalOperationException($"{product.Name} is not configured to track expiry.");
        if (manufacture.HasValue && expiry.HasValue && manufacture > expiry) throw new OperationalOperationException("Manufacturing date cannot be after expiry date.");
    }
    private void Receive(InventoryStockBalance b, decimal qty, decimal unitCost, out decimal extended)
    {
        extended = RoundMoney(qty * unitCost); b.QuantityBaseUnits += qty; b.InventoryValue = RoundMoney(b.InventoryValue + extended);
        b.AverageCostPerBaseUnit = b.QuantityBaseUnits == 0 ? 0 : decimal.Round(b.InventoryValue / b.QuantityBaseUnits, 6, MidpointRounding.AwayFromZero);
        if (b.QuantityBaseUnits < 0 || b.InventoryValue < 0) throw new InvalidOperationException("Inventory balance invariant failed during receipt.");
        Touch(b);
    }
    private void Issue(InventoryStockBalance b, decimal qty, out decimal unitCost, out decimal extended)
    {
        if (qty <= 0 || qty > b.QuantityBaseUnits) throw new OperationalOperationException("Insufficient stock; negative stock is prohibited.");
        unitCost = b.AverageCostPerBaseUnit; extended = RoundMoney(qty * unitCost); b.QuantityBaseUnits -= qty;
        b.InventoryValue = b.QuantityBaseUnits == 0 ? 0m : Math.Max(0m, RoundMoney(b.InventoryValue - extended));
        b.AverageCostPerBaseUnit = b.QuantityBaseUnits == 0 ? 0m : decimal.Round(b.InventoryValue / b.QuantityBaseUnits, 6, MidpointRounding.AwayFromZero);
        Touch(b);
    }
    private static void CheckVersion(string? expected, byte[] actual)
    {
        if (string.IsNullOrWhiteSpace(expected)) throw new OperationalOperationException("Refresh this document before posting.");
        try { if (!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(expected), actual)) throw new OperationalOperationException("This document changed. Refresh it and review before posting."); }
        catch (FormatException) { throw new OperationalOperationException("Document version is invalid; refresh before posting."); }
    }
    private async Task<FarmerCreditRecoveryDetails> GetRecoveryDetailsAsync(FarmerCreditRecovery recovery, CancellationToken ct)
    {
        var rows = await (from allocation in Db.FarmerCreditRecoveryAllocations.AsNoTracking()
            join sale in Db.InventorySales.AsNoTracking() on new { allocation.InvoiceSaleId, allocation.TenantId } equals new { InvoiceSaleId = sale.Id, sale.TenantId }
            where allocation.TenantId == recovery.TenantId && allocation.RecoveryId == recovery.Id
            orderby sale.SaleDate, sale.InvoiceNumber
            select new FarmerCreditRecoveryPreview(sale.Id, sale.InvoiceNumber, sale.SaleDate, allocation.Amount, allocation.Amount, 0m)).ToListAsync(ct);
        return new(recovery.Id, recovery.FarmerSettlementId, recovery.Amount, rows, recovery.Type);
    }
    private sealed record BatchAllocation(Guid? BatchId, decimal Quantity);
}
