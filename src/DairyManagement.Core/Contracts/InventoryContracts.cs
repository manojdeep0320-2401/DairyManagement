using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record InventoryCategoryDetails(Guid Id, string Name, string? Description, bool IsMedicine, bool IsActive, string RowVersion);
public sealed record InventoryProductUnitInput([Required, StringLength(24)] string UnitCode, [Required, StringLength(60)] string UnitName,
    [Range(typeof(decimal), "0.000001", "999999999999.999999")] decimal BaseUnitsPerUnit);
public sealed record CreateInventoryCategoryRequest([Required, StringLength(80, MinimumLength = 2)] string Name,
    [StringLength(300)] string? Description, bool IsMedicine);
public sealed record UpdateInventoryCategoryRequest([Required, StringLength(80, MinimumLength = 2)] string Name,
    [StringLength(300)] string? Description, bool IsMedicine, bool IsActive, [Required] string ExpectedRowVersion);
public sealed record CreateInventoryProductRequest(Guid CategoryId, [Required, StringLength(40)] string ProductCode,
    [Required, StringLength(160)] string Name, [Required, StringLength(24)] string BaseUnit,
    [Range(typeof(decimal), "0", "999999999999.9999")] decimal PurchasePricePerBaseUnit,
    [Range(typeof(decimal), "0", "999999999999.9999")] decimal SellingPricePerBaseUnit,
    [Range(typeof(decimal), "0", "100")] decimal TaxRatePercent, bool TracksBatch, bool TracksExpiry,
    [Range(typeof(decimal), "0", "999999999999.999")] decimal MinimumStockBaseUnits,
    IReadOnlyList<InventoryProductUnitInput> Units);
public sealed record UpdateInventoryProductRequest(Guid CategoryId, [Required, StringLength(160)] string Name,
    [Range(typeof(decimal), "0", "999999999999.9999")] decimal PurchasePricePerBaseUnit,
    [Range(typeof(decimal), "0", "999999999999.9999")] decimal SellingPricePerBaseUnit,
    [Range(typeof(decimal), "0", "100")] decimal TaxRatePercent, bool TracksBatch, bool TracksExpiry,
    [Range(typeof(decimal), "0", "999999999999.999")] decimal MinimumStockBaseUnits, bool IsActive,
    IReadOnlyList<InventoryProductUnitInput> Units, [Required] string ExpectedRowVersion);
public sealed record InventoryProductDetails(Guid Id, Guid CategoryId, string CategoryName, string ProductCode,
    string Name, string BaseUnit, decimal PurchasePricePerBaseUnit, decimal SellingPricePerBaseUnit,
    decimal TaxRatePercent, bool TracksBatch, bool TracksExpiry, decimal MinimumStockBaseUnits,
    decimal QuantityOnHand, decimal AverageCostPerBaseUnit, decimal InventoryValue, bool IsActive,
    IReadOnlyList<InventoryProductUnitInput> Units, string RowVersion);
public sealed record CreateInventorySupplierRequest([Required, StringLength(40)] string SupplierCode,
    [Required, StringLength(160)] string Name, [StringLength(32)] string? Phone,
    [StringLength(500)] string? Address, [StringLength(32)] string? TaxRegistrationNumber);
public sealed record InventorySupplierDetails(Guid Id, string SupplierCode, string Name, string? Phone, string? Address,
    string? TaxRegistrationNumber, bool IsActive, string RowVersion);
public sealed record UpdateInventorySupplierRequest([Required, StringLength(160)] string Name,
    [StringLength(32)] string? Phone, [StringLength(500)] string? Address,
    [StringLength(32)] string? TaxRegistrationNumber, bool IsActive, [Required] string ExpectedRowVersion);

public sealed record InventoryPurchaseLineInput(Guid ProductId, [Required, StringLength(24)] string UnitCode,
    [Range(typeof(decimal), "0.001", "999999999999.999")] decimal Quantity,
    [Range(typeof(decimal), "0", "999999999999.9999")] decimal UnitCost,
    [Range(typeof(decimal), "0", "999999999999.99")] decimal DiscountAmount,
    [StringLength(80)] string? BatchNumber, DateOnly? ManufacturingDate, DateOnly? ExpiryDate);
public sealed record CreateInventoryPurchaseRequest(Guid SupplierId, [Required, StringLength(80)] string InvoiceNumber,
    DateOnly PurchaseDate, [Range(typeof(decimal), "0", "999999999999.99")] decimal AmountPaid,
    [Required] Guid IdempotencyKey, IReadOnlyList<InventoryPurchaseLineInput> Lines,
    [StringLength(500)] string? Remarks);
public sealed record InventoryPurchaseReturnLineInput(Guid PurchaseLineId,
    [Range(typeof(decimal), "0.001", "999999999999.999")] decimal Quantity);
public sealed record CreateInventoryPurchaseReturnRequest([Required, StringLength(80)] string ReturnNumber,
    DateOnly ReturnDate, [Required] Guid IdempotencyKey,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, IReadOnlyList<InventoryPurchaseReturnLineInput> Lines);
public sealed record InventoryPurchaseListItem(Guid Id, string InvoiceNumber, string SupplierName, DateOnly PurchaseDate,
    InventoryDocumentStatus Status, decimal TotalAmount, decimal AmountPaid, string PaymentStatus,
    int LineCount, DateTimeOffset CreatedAtUtc);
public sealed record InventoryPurchaseLineDetails(Guid Id, Guid ProductId, string ProductName, Guid? BatchId,
    string? BatchNumber, DateOnly? ExpiryDate, string UnitCode, decimal Quantity, decimal ReturnedQuantity,
    decimal UnitCost, decimal DiscountAmount, decimal TaxAmount, decimal NetCostExcludingTax);
public sealed record InventoryPurchaseDetails(Guid Id, string InvoiceNumber, string SupplierName, DateOnly PurchaseDate,
    InventoryDocumentStatus Status, decimal Subtotal, decimal DiscountAmount, decimal TaxAmount, decimal TotalAmount,
    decimal AmountPaid, string PaymentStatus, string? Remarks, IReadOnlyList<InventoryPurchaseLineDetails> Lines, string RowVersion);
public sealed record PostInventoryDocumentRequest([Required] string ExpectedRowVersion);

public sealed record InventorySaleLineInput(Guid ProductId, [Required, StringLength(24)] string UnitCode,
    [Range(typeof(decimal), "0.001", "999999999999.999")] decimal Quantity,
    [Range(typeof(decimal), "0", "999999999999.9999")] decimal? UnitPrice, Guid? BatchId,
    [Range(typeof(decimal), "0", "999999999999.99")] decimal DiscountAmount);
public sealed record CreateInventorySaleRequest(Guid FarmerId, [Required, StringLength(80)] string InvoiceNumber,
    DateOnly SaleDate, InventorySalePaymentMethod PaymentMethod,
    [Range(typeof(decimal), "0", "999999999999.99")] decimal AmountPaid,
    [Required] Guid IdempotencyKey, IReadOnlyList<InventorySaleLineInput> Lines,
    [StringLength(500)] string? Remarks);
public sealed record InventorySaleListItem(Guid Id, string InvoiceNumber, string FarmerName, DateOnly SaleDate,
    InventoryDocumentStatus Status, InventorySalePaymentMethod PaymentMethod, decimal TotalAmount,
    decimal AmountPaid, decimal CreditAmount, int LineCount);
public sealed record InventorySaleLineDetails(Guid Id, Guid ProductId, string ProductName, Guid? BatchId,
    string UnitCode, decimal Quantity, decimal BaseQuantity, decimal UnitPrice, decimal LineTotal,
    decimal CostAtSale, decimal ReturnedQuantity);
public sealed record InventorySaleDetails(Guid Id, string InvoiceNumber, Guid FarmerId, string FarmerName,
    DateOnly SaleDate, InventoryDocumentStatus Status, InventorySalePaymentMethod PaymentMethod,
    decimal Subtotal, decimal TaxAmount, decimal DiscountAmount, decimal TotalAmount, decimal AmountPaid,
    decimal CreditAmount, IReadOnlyList<InventorySaleLineDetails> Lines, string RowVersion);
public sealed record InventorySalesReturnLineInput(Guid SaleLineId, [Range(typeof(decimal), "0.001", "999999999999.999")] decimal Quantity);
public sealed record CreateInventorySalesReturnRequest([Required, StringLength(80)] string ReturnNumber,
    DateOnly ReturnDate, InventoryReturnDisposition Disposition, [Required] Guid IdempotencyKey,
    [Required, StringLength(500, MinimumLength = 3)] string Reason, IReadOnlyList<InventorySalesReturnLineInput> Lines);
public sealed record InventoryStockAdjustmentRequest(Guid ProductId, Guid? BatchId,
    [Range(typeof(decimal), "0.001", "999999999999.999")] decimal QuantityBaseUnits,
    bool IncreaseStock, [Range(typeof(decimal), "0", "999999999999.9999")] decimal? UnitCost,
    [Required, StringLength(500, MinimumLength = 5)] string Reason, [Required] Guid IdempotencyKey);
public sealed record InventoryStockItem(Guid ProductId, string ProductCode, string ProductName, string CategoryName,
    string BaseUnit, decimal QuantityOnHand, decimal AverageCostPerBaseUnit, decimal InventoryValue,
    decimal MinimumStockBaseUnits, bool IsLowStock);
public sealed record InventoryStockMovementDetails(Guid Id, Guid ProductId, string ProductName, Guid? BatchId,
    InventoryMovementType Type, decimal QuantityInBaseUnits, decimal QuantityOutBaseUnits,
    decimal UnitCost, decimal ExtendedCost, string SourceType, Guid SourceId, DateTimeOffset OccurredAtUtc);
public sealed record InventoryBatchDetails(Guid Id, Guid ProductId, string ProductName, string BatchNumber,
    DateOnly? ManufacturingDate, DateOnly? ExpiryDate, decimal RemainingBaseUnits, bool IsQuarantined);
public sealed record InventoryExpiryAlert(Guid ProductId, string ProductName, Guid BatchId, string BatchNumber,
    DateOnly ExpiryDate, decimal RemainingBaseUnits, bool IsExpired);
public sealed record FarmerCreditInvoice(Guid SaleId, string InvoiceNumber, DateOnly SaleDate, decimal OriginalCredit,
    decimal Outstanding);
public sealed record FarmerCreditLedger(Guid FarmerId, string FarmerName, decimal Outstanding,
    IReadOnlyList<FarmerCreditInvoice> Invoices, IReadOnlyList<FarmerCreditTransactionDetails> Transactions);
public sealed record FarmerCreditTransactionDetails(Guid Id, Guid? InvoiceSaleId, FarmerCreditTransactionType Type,
    DateOnly Date, decimal DebitAmount, decimal CreditAmount, DateTimeOffset PostedAtUtc);
public sealed record RecordFarmerCreditRepaymentRequest([Required] Guid IdempotencyKey,
    [Range(typeof(decimal), "0.01", "999999999999.99")] decimal Amount, DateOnly PaymentDate);
public sealed record FarmerCreditRecoveryPreview(Guid InvoiceSaleId, string InvoiceNumber, DateOnly SaleDate,
    decimal OutstandingBefore, decimal ProposedAmount, decimal OutstandingAfter);
public sealed record FarmerCreditRecoveryDetails(Guid Id, Guid? SettlementId, decimal Amount,
    IReadOnlyList<FarmerCreditRecoveryPreview> Allocations, FarmerCreditTransactionType Type);
public sealed record SettlementDeductionPreview(IReadOnlyList<FarmerAdvanceRecoveryPreview> Advances,
    IReadOnlyList<FarmerCreditRecoveryPreview> FarmerCredit, decimal AdvanceAmount, decimal FarmerCreditAmount,
    decimal NetPayable, string Fingerprint);
public sealed record InventoryStockByUnit(string Unit, decimal Quantity);
public sealed record InventoryDashboardSummary(int ActiveProducts, IReadOnlyList<InventoryStockByUnit> StockByUnit, decimal InventoryValue,
    int LowStockProductCount, int NearExpiryMedicineBatchCount, int ExpiredMedicineBatchCount,
    decimal PurchaseValue, decimal SalesValue, decimal FarmerCreditOutstanding, decimal FarmerCreditRecovered,
    IReadOnlyList<InventoryStockItem> LowStockItems, IReadOnlyList<InventoryExpiryAlert> ExpiryAlerts);
public sealed record InventoryReportRow(string ProductCode, string ProductName, string CategoryName,
    decimal QuantityOnHand, decimal AverageCost, decimal InventoryValue, decimal SoldQuantity, decimal SalesValue);
public sealed record InventorySlowMovingItem(Guid ProductId, string ProductCode, string ProductName, string BaseUnit,
    decimal QuantityOnHand, DateOnly? LastSaleDate, int? DaysSinceLastSale);
public sealed record InventorySalesReportRow(Guid SaleId, string InvoiceNumber, string FarmerName, DateOnly SaleDate,
    decimal GrossAmount, decimal ReturnAmount, decimal NetSales, decimal AmountPaid, decimal CreditCreated);
public sealed record FarmerCreditReportRow(Guid FarmerId, string FarmerCode, string FarmerName,
    decimal Outstanding, int OpenInvoiceCount, DateOnly? OldestOpenInvoiceDate);
