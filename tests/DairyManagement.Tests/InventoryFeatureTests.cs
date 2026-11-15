using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class InventoryFeatureTests
{
    [Fact]
    public async Task Configured_bag_conversion_and_partial_purchase_payment_are_persisted()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture);
        var category = await service.CreateCategoryAsync(new("Feed", null, false), Ct);
        var product = await service.CreateProductAsync(new(category.Id, "FEED-BAG", "Feed bag", "KG", 10m, 15m, 5m,
            false, false, 0m, [new("BAG", "Bag", 25m)]), Ct);
        var supplier = await service.CreateSupplierAsync(new("SUP-BAG", "Bag supplier", null, null, null), Ct);

        var id = await service.CreatePurchaseAsync(new(supplier.Id, "PINV-BAG", Today, 250m, Guid.NewGuid(),
            [new(product.Id, "BAG", 2m, 250m, 0m, null, null, null)], null), Ct);
        var purchase = Assert.IsType<InventoryPurchaseDetails>(await service.GetPurchaseAsync(id, Ct));
        Assert.Equal(525m, purchase.TotalAmount);
        Assert.Equal(250m, purchase.AmountPaid);
        Assert.Equal("PartiallyPaid", purchase.PaymentStatus);
        Assert.Equal("BAG", purchase.Lines.Single().UnitCode);
        await service.PostPurchaseAsync(id, purchase.RowVersion, Ct);

        var stock = Assert.Single(await service.GetStockAsync(null, Ct));
        Assert.Equal(50m, stock.QuantityOnHand);
        Assert.Equal(10m, stock.AverageCostPerBaseUnit);
        Assert.Equal(500m, stock.InventoryValue);
        var slowMoving = Assert.Single(await service.GetSlowMovingStockAsync(90, Ct));
        Assert.Equal(product.Id, slowMoving.ProductId);
        Assert.Null(slowMoving.LastSaleDate);
    }

    [Fact]
    public async Task Category_and_supplier_status_changes_are_versioned_and_inactive_records_cannot_be_used()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture);
        var category = await service.CreateCategoryAsync(new("Feed", null, false), Ct);
        var updatedCategory = await service.UpdateCategoryAsync(category.Id,
            new("Medicine", "Medicine products", true, true, category.RowVersion), Ct);
        Assert.True(updatedCategory.IsMedicine);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.UpdateCategoryAsync(category.Id,
            new("Feed", null, false, true, category.RowVersion), Ct));

        var product = await service.CreateProductAsync(new(updatedCategory.Id, "MED-EDIT", "Medicine", "Piece",
            10m, 12m, 5m, true, true, 0m, []), Ct);
        var supplier = await service.CreateSupplierAsync(new("SUP-EDIT", "Supplier", null, null, null), Ct);
        var inactiveSupplier = await service.UpdateSupplierAsync(supplier.Id,
            new("Supplier", "9000003001", null, null, false, supplier.RowVersion), Ct);
        Assert.False(inactiveSupplier.IsActive);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreatePurchaseAsync(new(inactiveSupplier.Id,
            "PINV-INACTIVE", Today, 0m, Guid.NewGuid(), [new(product.Id, "PIECE", 1m, 10m, 0m, "M1", null, Today.AddDays(120))], null), Ct));
    }

    [Fact]
    public async Task Purchase_receipts_use_weighted_average_cost_and_sale_issue_preserves_balance()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var actor = Assert.IsType<string>(fixture.TenantContext.UserId);
        var service = NewService(fixture);
        var product = await CreateProductAsync(service, "FEED-001", tracksBatch: false, tracksExpiry: false);
        var supplier = await service.CreateSupplierAsync(new("SUP-001", "Feed supplier", null, null, null), Ct);

        var first = await CreateAndPostPurchaseAsync(service, supplier.Id, product.Id, "PINV-001", 10m, 10m);
        var second = await CreateAndPostPurchaseAsync(service, supplier.Id, product.Id, "PINV-002", 10m, 30m);
        await service.PostPurchaseAsync(first.Id, first.RowVersion, Ct); // idempotent retry

        var stock = Assert.Single(await service.GetStockAsync(null, Ct));
        Assert.Equal(20m, stock.QuantityOnHand);
        Assert.Equal(20m, stock.AverageCostPerBaseUnit);
        Assert.Equal(400m, stock.InventoryValue); // purchase tax is excluded from WAC

        var farmer = await AddFarmerAsync(fixture, actor, "INV-F001", "9000001001");
        var saleId = await service.CreateSaleAsync(new(farmer.Id, "SINV-001", Today,
            InventorySalePaymentMethod.Cash, 47.25m, Guid.NewGuid(),
            [new(product.Id, "KG", 3m, null, null, 0m)], null), Ct);
        var sale = Assert.IsType<InventorySaleDetails>(await service.GetSaleAsync(saleId, Ct));
        await service.PostSaleAsync(saleId, sale.RowVersion, Ct);

        stock = Assert.Single(await service.GetStockAsync(null, Ct));
        Assert.Equal(17m, stock.QuantityOnHand);
        Assert.Equal(340m, stock.InventoryValue);
        Assert.Equal(20m, stock.AverageCostPerBaseUnit);
        Assert.Equal(2, await fixture.Db.InventoryStockMovements.CountAsync(x => x.Type == InventoryMovementType.PurchaseReceipt, Ct));
        Assert.Equal(1, await fixture.Db.InventoryStockMovements.CountAsync(x => x.Type == InventoryMovementType.SaleIssue, Ct));
    }

    [Fact]
    public async Task Sale_posting_rejects_insufficient_stock_without_creating_movements()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var actor = Assert.IsType<string>(fixture.TenantContext.UserId);
        var service = NewService(fixture);
        var product = await CreateProductAsync(service, "FEED-002", tracksBatch: false, tracksExpiry: false);
        var farmer = await AddFarmerAsync(fixture, actor, "INV-F002", "9000001002");
        var saleId = await service.CreateSaleAsync(new(farmer.Id, "SINV-002", Today,
            InventorySalePaymentMethod.Credit, 0m, Guid.NewGuid(),
            [new(product.Id, "KG", 1m, null, null, 0m)], null), Ct);
        var sale = Assert.IsType<InventorySaleDetails>(await service.GetSaleAsync(saleId, Ct));

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.PostSaleAsync(saleId, sale.RowVersion, Ct));

        Assert.Empty(await fixture.Db.InventoryStockMovements.ToListAsync(Ct));
        Assert.Equal(InventoryDocumentStatus.Draft, (await fixture.Db.InventorySales.SingleAsync(x => x.Id == saleId, Ct)).Status);
    }

    [Fact]
    public async Task Inventory_service_rejects_foreign_tenant_farmers_and_managers_without_inventory_permission()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var actor = Assert.IsType<string>(fixture.TenantContext.UserId);
        var service = NewService(fixture);
        var product = await CreateProductAsync(service, "FEED-SEC", tracksBatch: false, tracksExpiry: false);
        fixture.TenantContext.IsPlatformAdmin = true; // seed the second tenant in the test fixture
        var tenantB = new Tenant { DairyName = "Other Dairy", TenantCode = "OTHER-01", OwnerName = "Other Owner", MobileNumber = "9000002001" };
        fixture.Db.Tenants.Add(tenantB);
        await fixture.Db.SaveChangesAsync(Ct);
        var ownerB = await fixture.CreateUserAsync("other-owner@example.test", DairyRoles.Owner, tenantB.Id);
        var foreignFarmer = new Farmer { TenantId = tenantB.Id, FarmerCode = "OTHER-F001", FullName = "Other farmer",
            MobileNumber = "9000002002", Village = "Other", District = "Other", State = "Haryana", Pincode = "132001",
            RegistrationDate = Today, CreatedBy = ownerB.Id };
        fixture.Db.Farmers.Add(foreignFarmer);
        await fixture.Db.SaveChangesAsync(Ct);
        fixture.TenantContext.IsPlatformAdmin = false;

        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateSaleAsync(new(foreignFarmer.Id,
            "SINV-FOREIGN", Today, InventorySalePaymentMethod.Credit, 0m, Guid.NewGuid(),
            [new(product.Id, "KG", 1m, null, null, 0m)], null), Ct));

        var manager = await fixture.CreateUserAsync("inventory-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var managerService = NewService(fixture);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.GetStockAsync(null, Ct));
        fixture.TenantContext.UserId = actor;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;
    }

    [Fact]
    public async Task Medicine_expiry_alert_includes_sixty_day_boundary_and_expired_batches_cannot_be_sold()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var actor = Assert.IsType<string>(fixture.TenantContext.UserId);
        var service = NewService(fixture);
        var product = await CreateProductAsync(service, "MED-001", tracksBatch: true, tracksExpiry: true, isMedicine: true);
        var supplier = await service.CreateSupplierAsync(new("SUP-002", "Medicine supplier", null, null, null), Ct);
        var businessDate = DateOnly.FromDateTime(DateTime.UtcNow);
        await CreateAndPostPurchaseAsync(service, supplier.Id, product.Id, "PINV-003", 2m, 10m,
            batchNumber: "B-60", expiry: businessDate.AddDays(60));
        await CreateAndPostPurchaseAsync(service, supplier.Id, product.Id, "PINV-004", 2m, 10m,
            batchNumber: "B-OLD", expiry: businessDate.AddDays(-1));

        Assert.Contains(await service.GetExpiryAlertsAsync(includeExpired: false, Ct), x => x.BatchNumber == "B-60" && x.ExpiryDate == businessDate.AddDays(60));
        Assert.Contains(await service.GetExpiryAlertsAsync(includeExpired: true, Ct), x => x.BatchNumber == "B-OLD" && x.IsExpired);

        var oldBatch = (await service.GetBatchesAsync(product.Id, Ct)).Single(x => x.BatchNumber == "B-OLD");
        var farmer = await AddFarmerAsync(fixture, actor, "INV-F003", "9000001003");
        var saleId = await service.CreateSaleAsync(new(farmer.Id, "SINV-003", businessDate,
            InventorySalePaymentMethod.Partial, 10m, Guid.NewGuid(),
            [new(product.Id, "KG", 1m, null, oldBatch.Id, 0m)], null), Ct);
        var sale = Assert.IsType<InventorySaleDetails>(await service.GetSaleAsync(saleId, Ct));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.PostSaleAsync(saleId, sale.RowVersion, Ct));

        Assert.Equal(InventoryDocumentStatus.Draft, (await fixture.Db.InventorySales.SingleAsync(x => x.Id == saleId, Ct)).Status);
    }

    [Fact]
    public async Task Credit_repayment_allocates_oldest_invoice_first_and_limits_to_outstanding()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var actor = Assert.IsType<string>(fixture.TenantContext.UserId);
        var service = NewService(fixture);
        var product = await CreateProductAsync(service, "FEED-003", tracksBatch: false, tracksExpiry: false);
        var supplier = await service.CreateSupplierAsync(new("SUP-003", "Supplier three", null, null, null), Ct);
        await CreateAndPostPurchaseAsync(service, supplier.Id, product.Id, "PINV-005", 20m, 10m);
        var farmer = await AddFarmerAsync(fixture, actor, "INV-F004", "9000001004");
        var oldest = await CreateAndPostCreditSaleAsync(service, product.Id, farmer.Id, "SINV-004", Today.AddDays(-2), 5m);
        var newest = await CreateAndPostCreditSaleAsync(service, product.Id, farmer.Id, "SINV-005", Today.AddDays(-1), 5m);

        var repayment = await service.RecordCreditRepaymentAsync(farmer.Id,
            new(Guid.NewGuid(), 60m, Today), Ct);

        Assert.Equal(2, repayment.Allocations.Count);
        Assert.Equal(oldest, repayment.Allocations[0].InvoiceSaleId);
        Assert.Equal(52.5m, repayment.Allocations[0].ProposedAmount);
        Assert.Equal(newest, repayment.Allocations[1].InvoiceSaleId);
        Assert.Equal(7.5m, repayment.Allocations[1].ProposedAmount);
        Assert.Equal(45m, (await service.GetFarmerCreditAsync(farmer.Id, Ct))!.Outstanding);
        Assert.Equal(45m, Assert.Single(await service.GetFarmerCreditReportAsync(Ct)).Outstanding);
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var creditRecovery = new FarmerCreditRecoveryService(fixture.Db, fixture.TenantContext, permissions);
        var coordinator = new SettlementDeductionCoordinator(new FixedAdvanceRecoveryService(30m), creditRecovery);
        var settlement = await coordinator.PreviewAsync(farmer.Id, Today, 100m, Ct);
        Assert.Equal(30m, settlement.AdvanceAmount);
        Assert.Equal(45m, settlement.FarmerCreditAmount);
        Assert.Equal(25m, settlement.NetPayable);
        Assert.Equal(60m, (await service.GetDashboardAsync(Ct)).FarmerCreditRecovered);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordCreditRepaymentAsync(farmer.Id,
            new(Guid.NewGuid(), 46m, Today), Ct));
    }

    private static InventoryService NewService(IdentityFixture fixture) =>
        new(fixture.Db, fixture.TenantContext, new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext));

    private static async Task<InventoryProductDetails> CreateProductAsync(InventoryService service, string code,
        bool tracksBatch, bool tracksExpiry, bool isMedicine = false)
    {
        var category = await service.CreateCategoryAsync(new(isMedicine ? "Medicine" : "Feed", null, isMedicine), Ct);
        return await service.CreateProductAsync(new(category.Id, code, code, "KG", 10m, 15m, 5m,
            tracksBatch, tracksExpiry, 0m, []), Ct);
    }

    private static async Task<InventoryPurchaseDetails> CreateAndPostPurchaseAsync(InventoryService service,
        Guid supplierId, Guid productId, string invoice, decimal quantity, decimal unitCost,
        string? batchNumber = null, DateOnly? expiry = null)
    {
        var id = await service.CreatePurchaseAsync(new(supplierId, invoice, Today, 0m, Guid.NewGuid(),
            [new(productId, "KG", quantity, unitCost, 0m, batchNumber, null, expiry)], null), Ct);
        var purchase = Assert.IsType<InventoryPurchaseDetails>(await service.GetPurchaseAsync(id, Ct));
        await service.PostPurchaseAsync(id, purchase.RowVersion, Ct);
        return purchase;
    }

    private static async Task<Guid> CreateAndPostCreditSaleAsync(InventoryService service, Guid productId,
        Guid farmerId, string invoice, DateOnly date, decimal quantity)
    {
        var id = await service.CreateSaleAsync(new(farmerId, invoice, date, InventorySalePaymentMethod.Credit,
            0m, Guid.NewGuid(), [new(productId, "KG", quantity, 10m, null, 0m)], null), Ct);
        var sale = Assert.IsType<InventorySaleDetails>(await service.GetSaleAsync(id, Ct));
        await service.PostSaleAsync(id, sale.RowVersion, Ct);
        return id;
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string actor, string code, string phone)
    {
        var farmer = new Farmer { TenantId = fixture.Tenant.Id, FarmerCode = code, FullName = code, MobileNumber = phone,
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = Today, CreatedBy = actor };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(Ct);
        return farmer;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedAdvanceRecoveryService(decimal amount) : IFarmerAdvanceRecoveryService
    {
        public Task<IReadOnlyList<FarmerAdvanceRecoveryPreview>> PreviewSettlementAsync(Guid farmerId,
            DateOnly cycleStart, decimal availablePayable, CancellationToken cancellationToken)
        {
            var proposed = Math.Min(amount, availablePayable);
            IReadOnlyList<FarmerAdvanceRecoveryPreview> result = proposed <= 0 ? [] :
                [new(Guid.NewGuid(), "ADV-TEST", DateTimeOffset.UtcNow, amount, amount, proposed, amount - proposed)];
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<FarmerAdvanceRecoveryDetails>> PostSettlementRecoveriesAsync(Guid settlementId,
            Guid farmerId, DateOnly cycleStart, decimal availablePayable, string actorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<decimal> GetSettlementRecoveryTotalAsync(Guid settlementId, CancellationToken cancellationToken) => Task.FromResult(0m);
    }
}
