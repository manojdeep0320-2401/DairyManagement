using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class InventoryCategoryPageViewModel
{
    public IReadOnlyList<InventoryCategoryDetails> Items { get; set; } = [];
    [Required, StringLength(80, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(300)] public string? Description { get; set; }
    public bool IsMedicine { get; set; }
}

public sealed class InventoryCategoryEditViewModel
{
    [Required, StringLength(80, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(300)] public string? Description { get; set; }
    public bool IsMedicine { get; set; }
    public bool IsActive { get; set; } = true;
    public string ExpectedRowVersion { get; set; } = "";
}

public sealed class InventoryProductFormViewModel
{
    public Guid? Id { get; set; }
    public Guid CategoryId { get; set; }
    [Required, StringLength(40)] public string ProductCode { get; set; } = "";
    [Required, StringLength(160)] public string Name { get; set; } = "";
    [Required, StringLength(24)] public string BaseUnit { get; set; } = "Kg";
    [Range(typeof(decimal), "0", "999999999999.9999")] public decimal PurchasePricePerBaseUnit { get; set; }
    [Range(typeof(decimal), "0", "999999999999.9999")] public decimal SellingPricePerBaseUnit { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal TaxRatePercent { get; set; }
    public bool TracksBatch { get; set; }
    public bool TracksExpiry { get; set; }
    [Range(typeof(decimal), "0", "999999999999.999")] public decimal MinimumStockBaseUnits { get; set; }
    public bool IsActive { get; set; } = true;
    public List<InventoryProductUnitFormViewModel> Units { get; set; } = [];
    public string? ExpectedRowVersion { get; set; }
}
public sealed class InventoryProductUnitFormViewModel
{
    public string UnitCode { get; set; } = "";
    public string UnitName { get; set; } = "";
    [Range(typeof(decimal), "0.000001", "999999999999.999999")]
    public decimal? BaseUnitsPerUnit { get; set; }
}

public sealed class InventorySupplierFormViewModel
{
    public Guid? Id { get; set; }
    [Required, StringLength(40)] public string SupplierCode { get; set; } = "";
    [Required, StringLength(160)] public string Name { get; set; } = "";
    [StringLength(32)] public string? Phone { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    [StringLength(32)] public string? TaxRegistrationNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ExpectedRowVersion { get; set; }
}

public sealed class InventoryPurchaseFormViewModel
{
    public Guid SupplierId { get; set; }
    [Required, StringLength(80)] public string InvoiceNumber { get; set; } = "";
    public DateOnly PurchaseDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Range(typeof(decimal), "0", "999999999999.99")] public decimal AmountPaid { get; set; }
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public string? Remarks { get; set; }
    public List<InventoryPurchaseLineFormViewModel> Lines { get; set; } = [new()];
    public IReadOnlyList<InventorySupplierDetails> Suppliers { get; set; } = [];
    public IReadOnlyList<InventoryProductDetails> Products { get; set; } = [];
}
public sealed class InventoryPurchaseLineFormViewModel
{
    public Guid ProductId { get; set; }
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ManufacturingDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
}

public sealed class InventorySaleFormViewModel
{
    public Guid FarmerId { get; set; }
    [Required, StringLength(80)] public string InvoiceNumber { get; set; } = "";
    public DateOnly SaleDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public InventorySalePaymentMethod PaymentMethod { get; set; } = InventorySalePaymentMethod.Cash;
    public decimal AmountPaid { get; set; }
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public string? Remarks { get; set; }
    public List<InventorySaleLineFormViewModel> Lines { get; set; } = [new()];
    public IReadOnlyList<InventoryProductDetails> Products { get; set; } = [];
    public IReadOnlyList<Farmer> Farmers { get; set; } = [];
}
public sealed class InventorySaleLineFormViewModel
{
    public Guid ProductId { get; set; }
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public Guid? BatchId { get; set; }
    public decimal DiscountAmount { get; set; }
}
public sealed class InventoryCreditPageViewModel
{
    public IReadOnlyList<Farmer> Farmers { get; init; } = [];
    public FarmerCreditLedger? Ledger { get; init; }
    public RecordFarmerCreditRepaymentRequest? Repayment { get; set; }
}
