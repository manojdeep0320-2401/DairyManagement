namespace DairyManagement.Core.Entities;

public enum InventoryDocumentStatus { Draft = 1, Posted = 2, Cancelled = 3 }
public enum InventoryMovementType { PurchaseReceipt = 1, SaleIssue = 2, PurchaseReturn = 3, SalesReturn = 4, AdjustmentIn = 5, AdjustmentOut = 6, Reversal = 7, QuarantineReceipt = 8, AnimalTreatmentIssue = 9 }
public enum InventorySalePaymentMethod { Cash = 1, Upi = 2, BankTransfer = 3, Other = 4, Credit = 5, Partial = 6 }
public enum InventoryReturnDisposition { Saleable = 1, Quarantine = 2, Damaged = 3 }
public enum FarmerCreditTransactionType { CreditSale = 1, ManualRepayment = 2, SalesReturn = 3, SettlementRecovery = 4, Reversal = 5 }

public sealed class InventoryCategory : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Description { get; set; }
    public bool IsMedicine { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InventoryProduct : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CategoryId { get; set; }
    public required string ProductCode { get; set; }
    public required string Name { get; set; }
    public required string BaseUnit { get; set; }
    public decimal PurchasePricePerBaseUnit { get; set; }
    public decimal SellingPricePerBaseUnit { get; set; }
    public decimal TaxRatePercent { get; set; }
    public bool TracksBatch { get; set; }
    public bool TracksExpiry { get; set; }
    public decimal MinimumStockBaseUnits { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<InventoryProductUnit> Units { get; set; } = [];
}

/// <summary>Each conversion factor is the amount of base unit in one named unit, e.g. one configured bag = 25 kg.</summary>
public sealed class InventoryProductUnit : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public required string UnitCode { get; set; }
    public required string UnitName { get; set; }
    public decimal BaseUnitsPerUnit { get; set; }
}

public sealed class InventorySupplier : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string SupplierCode { get; set; }
    public required string Name { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InventoryPurchase : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SupplierId { get; set; }
    public required string InvoiceNumber { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public InventoryDocumentStatus Status { get; set; } = InventoryDocumentStatus.Draft;
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public string PaymentStatus { get; set; } = "Unpaid";
    public string? Remarks { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PostedAtUtc { get; set; }
    public string? PostedBy { get; set; }
    public Guid IdempotencyKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<InventoryPurchaseLine> Lines { get; set; } = [];
}

public sealed class InventoryPurchaseLine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? BatchId { get; set; }
    public required string UnitCode { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetCostExcludingTax { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ManufacturingDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
}

public sealed class InventoryPurchaseReturn : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseId { get; set; }
    public required string ReturnNumber { get; set; }
    public DateOnly ReturnDate { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string Reason { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<InventoryPurchaseReturnLine> Lines { get; set; } = [];
}

public sealed class InventoryPurchaseReturnLine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseReturnId { get; set; }
    public Guid PurchaseLineId { get; set; }
    public Guid? BatchId { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantity { get; set; }
    public decimal Amount { get; set; }
}

public sealed class InventoryBatch : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public required string BatchNumber { get; set; }
    public DateOnly? ManufacturingDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool IsQuarantined { get; set; }
}

/// <summary>Transactionally maintained product-level balance; WAC is inventory value divided by base quantity.</summary>
public sealed class InventoryStockBalance : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public decimal QuantityBaseUnits { get; set; }
    public decimal InventoryValue { get; set; }
    public decimal AverageCostPerBaseUnit { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Append-only stock ledger. Posted source documents create movements exactly once.</summary>
public sealed class InventoryStockMovement : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid? BatchId { get; set; }
    public InventoryMovementType Type { get; set; }
    public decimal QuantityInBaseUnits { get; set; }
    public decimal QuantityOutBaseUnits { get; set; }
    public decimal UnitCost { get; set; }
    public decimal ExtendedCost { get; set; }
    public required string SourceType { get; set; }
    public Guid SourceId { get; set; }
    public Guid SourceLineId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public Guid? ReversalOfMovementId { get; set; }
}

public sealed class InventorySale : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public required string InvoiceNumber { get; set; }
    public DateOnly SaleDate { get; set; }
    public InventoryDocumentStatus Status { get; set; } = InventoryDocumentStatus.Draft;
    public InventorySalePaymentMethod PaymentMethod { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Remarks { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PostedAtUtc { get; set; }
    public string? PostedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<InventorySaleLine> Lines { get; set; } = [];
}

public sealed class InventorySaleLine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? BatchId { get; set; }
    public required string UnitCode { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal CostAtSale { get; set; }
}

public sealed class InventorySalesReturn : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public required string ReturnNumber { get; set; }
    public DateOnly ReturnDate { get; set; }
    public InventoryReturnDisposition Disposition { get; set; }
    public decimal TotalCredit { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string Reason { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<InventorySalesReturnLine> Lines { get; set; } = [];
}

public sealed class InventorySalesReturnLine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReturnId { get; set; }
    public Guid SaleLineId { get; set; }
    public Guid? BatchId { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantity { get; set; }
    public decimal CreditAmount { get; set; }
}

public sealed class FarmerCreditTransaction : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public Guid? InvoiceSaleId { get; set; }
    public FarmerCreditTransactionType Type { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public Guid SourceId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateOnly TransactionDate { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public string? ReversalReason { get; set; }
}

/// <summary>One recovery event per manual payment or settlement; allocations preserve invoice traceability.</summary>
public sealed class FarmerCreditRecovery : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public Guid? FarmerSettlementId { get; set; }
    public decimal Amount { get; set; }
    public FarmerCreditTransactionType Type { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateOnly RecoveryDate { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? ReversalOfRecoveryId { get; set; }
    public List<FarmerCreditRecoveryAllocation> Allocations { get; set; } = [];
}

public sealed class FarmerCreditRecoveryAllocation : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecoveryId { get; set; }
    public Guid InvoiceSaleId { get; set; }
    public decimal Amount { get; set; }
    public Guid FarmerCreditTransactionId { get; set; }
}
