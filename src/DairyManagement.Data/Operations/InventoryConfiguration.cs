using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class InventoryModel
{
    public static void TenantKey<TEntity>(EntityTypeBuilder<TEntity> b) where TEntity : class, ITenantOwnedEntity
    {
        b.HasKey("Id");
        b.HasAlternateKey("Id", "TenantId");
        b.HasOne<Tenant>().WithMany().HasForeignKey("TenantId").OnDelete(DeleteBehavior.Restrict);
    }
    public static void Actor<TEntity>(EntityTypeBuilder<TEntity> b, string property) where TEntity : class, ITenantOwnedEntity =>
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(property, "TenantId")
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
}

public sealed class InventoryCategoryConfiguration : IEntityTypeConfiguration<InventoryCategory>
{
    public void Configure(EntityTypeBuilder<InventoryCategory> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.Name).HasMaxLength(80).IsRequired(); b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique(); InventoryModel.Actor(b, nameof(InventoryCategory.CreatedBy));
    }
}

public sealed class InventoryProductConfiguration : IEntityTypeConfiguration<InventoryProduct>
{
    public void Configure(EntityTypeBuilder<InventoryProduct> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.ProductCode).HasMaxLength(40).IsRequired(); b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.BaseUnit).HasMaxLength(24).IsRequired(); b.Property(x => x.PurchasePricePerBaseUnit).HasPrecision(18, 4);
        b.Property(x => x.SellingPricePerBaseUnit).HasPrecision(18, 4); b.Property(x => x.TaxRatePercent).HasPrecision(6, 3);
        b.Property(x => x.MinimumStockBaseUnits).HasPrecision(18, 3); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.UpdatedBy).HasMaxLength(450); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.ProductCode }).IsUnique();
        b.HasOne<InventoryCategory>().WithMany().HasForeignKey(x => new { x.CategoryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        InventoryModel.Actor(b, nameof(InventoryProduct.CreatedBy));
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryProductUnitConfiguration : IEntityTypeConfiguration<InventoryProductUnit>
{
    public void Configure(EntityTypeBuilder<InventoryProductUnit> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.UnitCode).HasMaxLength(24).IsRequired(); b.Property(x => x.UnitName).HasMaxLength(60).IsRequired();
        b.Property(x => x.BaseUnitsPerUnit).HasPrecision(18, 6);
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.UnitCode }).IsUnique();
        b.HasOne<InventoryProduct>().WithMany(x => x.Units).HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InventorySupplierConfiguration : IEntityTypeConfiguration<InventorySupplier>
{
    public void Configure(EntityTypeBuilder<InventorySupplier> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.SupplierCode).HasMaxLength(40).IsRequired(); b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(32); b.Property(x => x.Address).HasMaxLength(500); b.Property(x => x.TaxRegistrationNumber).HasMaxLength(32);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.SupplierCode }).IsUnique(); InventoryModel.Actor(b, nameof(InventorySupplier.CreatedBy));
    }
}

public sealed class InventoryPurchaseConfiguration : IEntityTypeConfiguration<InventoryPurchase>
{
    public void Configure(EntityTypeBuilder<InventoryPurchase> b)
    {
        b.ToTable("InventoryPurchases", t => { t.UseSqlOutputClause(false); t.HasCheckConstraint("CK_InventoryPurchases_Amounts", "CAST([Subtotal] AS DECIMAL(18,2)) >= 0 AND CAST([TaxAmount] AS DECIMAL(18,2)) >= 0 AND CAST([DiscountAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TotalAmount] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) <= CAST([TotalAmount] AS DECIMAL(18,2))"); });
        InventoryModel.TenantKey(b); b.Property(x => x.InvoiceNumber).HasMaxLength(80).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PaymentStatus).HasMaxLength(20).IsRequired(); b.Property(x => x.Remarks).HasMaxLength(500); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.PostedBy).HasMaxLength(450); b.Property(x => x.Subtotal).HasPrecision(18, 2); b.Property(x => x.TaxAmount).HasPrecision(18, 2);
        b.Property(x => x.DiscountAmount).HasPrecision(18, 2); b.Property(x => x.TotalAmount).HasPrecision(18, 2); b.Property(x => x.AmountPaid).HasPrecision(18, 2); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<InventorySupplier>().WithMany().HasForeignKey(x => new { x.SupplierId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        InventoryModel.Actor(b, nameof(InventoryPurchase.CreatedBy));
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.PostedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryPurchaseLineConfiguration : IEntityTypeConfiguration<InventoryPurchaseLine>
{
    public void Configure(EntityTypeBuilder<InventoryPurchaseLine> b)
    {
        b.ToTable("InventoryPurchaseLines", t => t.HasCheckConstraint("CK_InventoryPurchaseLines_Quantity", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([UnitCost] AS DECIMAL(18,4)) >= 0 AND CAST([NetCostExcludingTax] AS DECIMAL(18,2)) >= 0"));
        InventoryModel.TenantKey(b); b.Property(x => x.UnitCode).HasMaxLength(24).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(18, 3); b.Property(x => x.BaseQuantity).HasPrecision(18, 3); b.Property(x => x.UnitCost).HasPrecision(18, 4);
        b.Property(x => x.DiscountAmount).HasPrecision(18, 2); b.Property(x => x.TaxRatePercent).HasPrecision(6, 3); b.Property(x => x.TaxAmount).HasPrecision(18, 2); b.Property(x => x.NetCostExcludingTax).HasPrecision(18, 2);
        b.Property(x => x.BatchNumber).HasMaxLength(80);
        b.HasOne<InventoryPurchase>().WithMany(x => x.Lines).HasForeignKey(x => new { x.PurchaseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<InventoryProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryPurchaseReturnConfiguration : IEntityTypeConfiguration<InventoryPurchaseReturn>
{
    public void Configure(EntityTypeBuilder<InventoryPurchaseReturn> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.ReturnNumber).HasMaxLength(80).IsRequired(); b.Property(x => x.TotalAmount).HasPrecision(18, 2); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.ReturnNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<InventoryPurchase>().WithMany().HasForeignKey(x => new { x.PurchaseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); InventoryModel.Actor(b, nameof(InventoryPurchaseReturn.CreatedBy));
    }
}

public sealed class InventoryPurchaseReturnLineConfiguration : IEntityTypeConfiguration<InventoryPurchaseReturnLine>
{
    public void Configure(EntityTypeBuilder<InventoryPurchaseReturnLine> b)
    {
        b.ToTable("InventoryPurchaseReturnLines", t => t.HasCheckConstraint("CK_InventoryPurchaseReturnLines_Amounts", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([Amount] AS DECIMAL(18,2)) >= 0")); InventoryModel.TenantKey(b);
        b.Property(x => x.Quantity).HasPrecision(18, 3); b.Property(x => x.BaseQuantity).HasPrecision(18, 3); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.HasOne<InventoryPurchaseReturn>().WithMany(x => x.Lines).HasForeignKey(x => new { x.PurchaseReturnId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<InventoryPurchaseLine>().WithMany().HasForeignKey(x => new { x.PurchaseLineId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryBatchConfiguration : IEntityTypeConfiguration<InventoryBatch>
{
    public void Configure(EntityTypeBuilder<InventoryBatch> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.BatchNumber).HasMaxLength(80).IsRequired(); b.HasIndex(x => new { x.TenantId, x.ProductId, x.BatchNumber }).IsUnique();
        b.HasOne<InventoryProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryStockBalanceConfiguration : IEntityTypeConfiguration<InventoryStockBalance>
{
    public void Configure(EntityTypeBuilder<InventoryStockBalance> b)
    {
        b.ToTable("InventoryStockBalances", t => t.HasCheckConstraint("CK_InventoryStockBalances_NonNegative", "CAST([QuantityBaseUnits] AS DECIMAL(18,3)) >= 0 AND CAST([InventoryValue] AS DECIMAL(18,2)) >= 0 AND CAST([AverageCostPerBaseUnit] AS DECIMAL(18,6)) >= 0"));
        InventoryModel.TenantKey(b); b.Property(x => x.QuantityBaseUnits).HasPrecision(18, 3); b.Property(x => x.InventoryValue).HasPrecision(18, 2);
        b.Property(x => x.AverageCostPerBaseUnit).HasPrecision(18, 6); b.Property(x => x.RowVersion).IsRowVersion(); b.HasIndex(x => new { x.TenantId, x.ProductId }).IsUnique();
        b.HasOne<InventoryProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryStockMovementConfiguration : IEntityTypeConfiguration<InventoryStockMovement>
{
    public void Configure(EntityTypeBuilder<InventoryStockMovement> b)
    {
        b.ToTable("InventoryStockMovements", t => t.HasCheckConstraint("CK_InventoryStockMovements_Direction",
            "CAST([QuantityInBaseUnits] AS DECIMAL(18,3)) >= 0 AND CAST([QuantityOutBaseUnits] AS DECIMAL(18,3)) >= 0 AND ((CAST([QuantityInBaseUnits] AS DECIMAL(18,3)) > 0 AND CAST([QuantityOutBaseUnits] AS DECIMAL(18,3)) = 0) OR (CAST([QuantityOutBaseUnits] AS DECIMAL(18,3)) > 0 AND CAST([QuantityInBaseUnits] AS DECIMAL(18,3)) = 0))"));
        InventoryModel.TenantKey(b); b.Property(x => x.Type).HasConversion<string>().HasMaxLength(24); b.Property(x => x.SourceType).HasMaxLength(32).IsRequired();
        b.Property(x => x.QuantityInBaseUnits).HasPrecision(18, 3); b.Property(x => x.QuantityOutBaseUnits).HasPrecision(18, 3); b.Property(x => x.UnitCost).HasPrecision(18, 6); b.Property(x => x.ExtendedCost).HasPrecision(18, 2); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.ProductId, x.OccurredAtUtc });
        b.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceId, x.SourceLineId });
        b.HasOne<InventoryProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventorySaleConfiguration : IEntityTypeConfiguration<InventorySale>
{
    public void Configure(EntityTypeBuilder<InventorySale> b)
    {
        b.ToTable("InventorySales", t => { t.UseSqlOutputClause(false); t.HasCheckConstraint("CK_InventorySales_Amounts", "CAST([Subtotal] AS DECIMAL(18,2)) >= 0 AND CAST([DiscountAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TaxAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TotalAmount] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) >= 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) >= 0 AND CAST([AmountPaid] AS DECIMAL(18,2)) + CAST([CreditAmount] AS DECIMAL(18,2)) = CAST([TotalAmount] AS DECIMAL(18,2))"); });
        InventoryModel.TenantKey(b); b.Property(x => x.InvoiceNumber).HasMaxLength(80).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Remarks).HasMaxLength(500); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.PostedBy).HasMaxLength(450);
        b.Property(x => x.Subtotal).HasPrecision(18, 2); b.Property(x => x.DiscountAmount).HasPrecision(18, 2); b.Property(x => x.TaxAmount).HasPrecision(18, 2); b.Property(x => x.TotalAmount).HasPrecision(18, 2); b.Property(x => x.AmountPaid).HasPrecision(18, 2); b.Property(x => x.CreditAmount).HasPrecision(18, 2); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        InventoryModel.Actor(b, nameof(InventorySale.CreatedBy)); b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.PostedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventorySaleLineConfiguration : IEntityTypeConfiguration<InventorySaleLine>
{
    public void Configure(EntityTypeBuilder<InventorySaleLine> b)
    {
        b.ToTable("InventorySaleLines", t => t.HasCheckConstraint("CK_InventorySaleLines_Quantity", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([UnitPrice] AS DECIMAL(18,4)) >= 0 AND CAST([LineTotal] AS DECIMAL(18,2)) >= 0"));
        InventoryModel.TenantKey(b); b.Property(x => x.UnitCode).HasMaxLength(24).IsRequired(); b.Property(x => x.Quantity).HasPrecision(18, 3); b.Property(x => x.BaseQuantity).HasPrecision(18, 3); b.Property(x => x.UnitPrice).HasPrecision(18, 4); b.Property(x => x.DiscountAmount).HasPrecision(18, 2); b.Property(x => x.TaxRatePercent).HasPrecision(6, 3); b.Property(x => x.TaxAmount).HasPrecision(18, 2); b.Property(x => x.LineTotal).HasPrecision(18, 2); b.Property(x => x.CostAtSale).HasPrecision(18, 2);
        b.HasOne<InventorySale>().WithMany(x => x.Lines).HasForeignKey(x => new { x.SaleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<InventoryProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventorySalesReturnConfiguration : IEntityTypeConfiguration<InventorySalesReturn>
{
    public void Configure(EntityTypeBuilder<InventorySalesReturn> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.ReturnNumber).HasMaxLength(80).IsRequired(); b.Property(x => x.Disposition).HasConversion<string>().HasMaxLength(20); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.TotalCredit).HasPrecision(18, 2); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.ReturnNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<InventorySale>().WithMany().HasForeignKey(x => new { x.SaleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); InventoryModel.Actor(b, nameof(InventorySalesReturn.CreatedBy));
    }
}

public sealed class InventorySalesReturnLineConfiguration : IEntityTypeConfiguration<InventorySalesReturnLine>
{
    public void Configure(EntityTypeBuilder<InventorySalesReturnLine> b)
    {
        b.ToTable("InventorySalesReturnLines", t => t.HasCheckConstraint("CK_InventorySalesReturnLines_Amounts", "CAST([Quantity] AS DECIMAL(18,3)) > 0 AND CAST([BaseQuantity] AS DECIMAL(18,3)) > 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) >= 0")); InventoryModel.TenantKey(b);
        b.Property(x => x.Quantity).HasPrecision(18, 3); b.Property(x => x.BaseQuantity).HasPrecision(18, 3); b.Property(x => x.CreditAmount).HasPrecision(18, 2);
        b.HasOne<InventorySalesReturn>().WithMany(x => x.Lines).HasForeignKey(x => new { x.ReturnId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<InventorySaleLine>().WithMany().HasForeignKey(x => new { x.SaleLineId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerCreditTransactionConfiguration : IEntityTypeConfiguration<FarmerCreditTransaction>
{
    public void Configure(EntityTypeBuilder<FarmerCreditTransaction> b)
    {
        b.ToTable("FarmerCreditTransactions", t => t.HasCheckConstraint("CK_FarmerCreditTransactions_OneSide", "CAST([DebitAmount] AS DECIMAL(18,2)) >= 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) >= 0 AND ((CAST([DebitAmount] AS DECIMAL(18,2)) > 0 AND CAST([CreditAmount] AS DECIMAL(18,2)) = 0) OR (CAST([CreditAmount] AS DECIMAL(18,2)) > 0 AND CAST([DebitAmount] AS DECIMAL(18,2)) = 0))")); InventoryModel.TenantKey(b);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(24); b.Property(x => x.DebitAmount).HasPrecision(18, 2); b.Property(x => x.CreditAmount).HasPrecision(18, 2); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ReversalReason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.FarmerId, x.InvoiceSaleId, x.TransactionDate });
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventorySale>().WithMany().HasForeignKey(x => new { x.InvoiceSaleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerCreditRecoveryConfiguration : IEntityTypeConfiguration<FarmerCreditRecovery>
{
    public void Configure(EntityTypeBuilder<FarmerCreditRecovery> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.Amount).HasPrecision(18, 2); b.Property(x => x.Type).HasConversion<string>().HasMaxLength(24); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.FarmerSettlementId }).IsUnique().HasFilter("[FarmerSettlementId] IS NOT NULL AND [Type] = 'SettlementRecovery'");
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerSettlement>().WithMany().HasForeignKey(x => new { x.FarmerSettlementId, x.TenantId, x.FarmerId }).HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerCreditRecoveryAllocationConfiguration : IEntityTypeConfiguration<FarmerCreditRecoveryAllocation>
{
    public void Configure(EntityTypeBuilder<FarmerCreditRecoveryAllocation> b)
    {
        InventoryModel.TenantKey(b); b.Property(x => x.Amount).HasPrecision(18, 2); b.HasIndex(x => new { x.TenantId, x.RecoveryId, x.InvoiceSaleId }).IsUnique();
        b.HasOne<FarmerCreditRecovery>().WithMany(x => x.Allocations).HasForeignKey(x => new { x.RecoveryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<InventorySale>().WithMany().HasForeignKey(x => new { x.InvoiceSaleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerCreditTransaction>().WithMany().HasForeignKey(x => new { x.FarmerCreditTransactionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}
