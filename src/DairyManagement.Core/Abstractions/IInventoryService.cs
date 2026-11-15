using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IInventoryService
{
    Task<InventoryDashboardSummary> GetDashboardAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryCategoryDetails>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<InventoryCategoryDetails> CreateCategoryAsync(CreateInventoryCategoryRequest request, CancellationToken cancellationToken);
    Task<InventoryCategoryDetails> UpdateCategoryAsync(Guid categoryId, UpdateInventoryCategoryRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryProductDetails>> GetProductsAsync(string? search, CancellationToken cancellationToken);
    Task<InventoryProductDetails?> GetProductAsync(Guid productId, CancellationToken cancellationToken);
    Task<InventoryProductDetails> CreateProductAsync(CreateInventoryProductRequest request, CancellationToken cancellationToken);
    Task<InventoryProductDetails> UpdateProductAsync(Guid productId, UpdateInventoryProductRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventorySupplierDetails>> GetSuppliersAsync(string? search, CancellationToken cancellationToken);
    Task<InventorySupplierDetails> CreateSupplierAsync(CreateInventorySupplierRequest request, CancellationToken cancellationToken);
    Task<InventorySupplierDetails> UpdateSupplierAsync(Guid supplierId, UpdateInventorySupplierRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryPurchaseListItem>> GetPurchasesAsync(Guid? supplierId, CancellationToken cancellationToken);
    Task<InventoryPurchaseDetails?> GetPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken);
    Task<Guid> CreatePurchaseAsync(CreateInventoryPurchaseRequest request, CancellationToken cancellationToken);
    Task PostPurchaseAsync(Guid purchaseId, string? expectedRowVersion, CancellationToken cancellationToken);
    Task<Guid> ReturnPurchaseAsync(Guid purchaseId, CreateInventoryPurchaseReturnRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryStockItem>> GetStockAsync(string? search, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryStockMovementDetails>> GetMovementsAsync(Guid? productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryBatchDetails>> GetBatchesAsync(Guid? productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryExpiryAlert>> GetExpiryAlertsAsync(bool includeExpired, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventorySaleListItem>> GetSalesAsync(CancellationToken cancellationToken);
    Task<Guid> CreateSaleAsync(CreateInventorySaleRequest request, CancellationToken cancellationToken);
    Task PostSaleAsync(Guid saleId, string? expectedRowVersion, CancellationToken cancellationToken);
    Task<InventorySaleDetails?> GetSaleAsync(Guid saleId, CancellationToken cancellationToken);
    Task<Guid> ReturnSaleAsync(Guid saleId, CreateInventorySalesReturnRequest request, CancellationToken cancellationToken);
    Task AdjustStockAsync(InventoryStockAdjustmentRequest request, CancellationToken cancellationToken);
    Task<FarmerCreditLedger?> GetFarmerCreditAsync(Guid farmerId, CancellationToken cancellationToken);
    Task<FarmerCreditRecoveryDetails> RecordCreditRepaymentAsync(Guid farmerId, RecordFarmerCreditRepaymentRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryReportRow>> GetStockReportAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<InventorySlowMovingItem>> GetSlowMovingStockAsync(int noSaleDays, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventorySalesReportRow>> GetSalesReportAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerCreditReportRow>> GetFarmerCreditReportAsync(CancellationToken cancellationToken);
    /// <summary>Append the inventory issue for one recorded animal treatment dose in the caller's unit of work.</summary>
    Task AddAnimalTreatmentDoseIssueAsync(Guid treatmentMedicineId, Guid administrationId, CancellationToken cancellationToken);
}

public interface IFarmerCreditRecoveryService
{
    Task<IReadOnlyList<Contracts.FarmerCreditRecoveryPreview>> PreviewSettlementAsync(Guid farmerId, decimal availablePayable, CancellationToken cancellationToken);
    Task<decimal> GetSettlementRecoveryAmountAsync(Guid settlementId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Contracts.FarmerCreditRecoveryPreview>> PostSettlementRecoveryAsync(Guid settlementId, Guid farmerId, DateOnly date, decimal availablePayable, string actorId, CancellationToken cancellationToken);
    Task ReverseSettlementRecoveryAsync(Guid settlementId, string actorId, CancellationToken cancellationToken);
}

public interface ISettlementDeductionCoordinator
{
    Task<Contracts.SettlementDeductionPreview> PreviewAsync(Guid farmerId, DateOnly cycleStart, decimal grossPayable, CancellationToken cancellationToken);
    Task<Contracts.SettlementDeductionPreview> PostAsync(Guid settlementId, Guid farmerId, DateOnly cycleStart, decimal grossPayable, string actorId, CancellationToken cancellationToken);
    Task ReverseCreditRecoveryAsync(Guid settlementId, string actorId, CancellationToken cancellationToken);
}
