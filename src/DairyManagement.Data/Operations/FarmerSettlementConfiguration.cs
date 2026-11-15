using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class FarmerSettlementConfiguration : IEntityTypeConfiguration<FarmerSettlement>
{
    public void Configure(EntityTypeBuilder<FarmerSettlement> builder)
    {
        builder.ToTable("FarmerSettlements", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerSettlements_Cycle", "[CycleStartDate] <= [CycleEndDate]");
            table.HasCheckConstraint("CK_FarmerSettlements_Total", "[TotalMilkAmount] >= 0");
            table.HasCheckConstraint("CK_FarmerSettlements_AdvanceRecovery", "[AdvanceRecoveryAmount] >= 0");
            table.HasCheckConstraint("CK_FarmerSettlements_FarmerCreditRecovery", "[FarmerCreditRecoveryAmount] >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.TotalMilkAmount).HasPrecision(18, 2);
        builder.Property(x => x.AdvanceRecoveryAmount).HasPrecision(18, 2);
        builder.Property(x => x.FarmerCreditRecoveryAmount).HasPrecision(18, 2);
        builder.Property(x => x.AdvanceRecoveryPreviewFingerprint).HasMaxLength(64);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.FinalizedBy).HasMaxLength(450);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.FarmerId, x.CycleStartDate, x.CycleEndDate }).IsUnique()
            .HasFilter("[IsCurrent] = 1").HasDatabaseName("UX_FarmerSettlements_Tenant_Farmer_Cycle_Current");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.FinalizedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerSettlementLineConfiguration : IEntityTypeConfiguration<FarmerSettlementLine>
{
    public void Configure(EntityTypeBuilder<FarmerSettlementLine> builder)
    {
        builder.ToTable("FarmerSettlementLines", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerSettlementLines_Amounts", "[QuantityLitres] > 0 AND [RatePerLitre] >= 0 AND [Amount] >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.ShiftType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.OriginalCollectionStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.QuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.OriginalQuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.RejectedQuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.HeldQuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.FatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.SNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.RatePerLitre).HasPrecision(18, 2);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.TenantId, x.SettlementId, x.MilkCollectionId }).IsUnique()
            .HasDatabaseName("UX_FarmerSettlementLines_Tenant_Settlement_Collection");
        builder.HasIndex(x => new { x.TenantId, x.FarmerLedgerEntryId })
            .HasFilter("[FarmerLedgerEntryId] IS NOT NULL").HasDatabaseName("IX_FarmerSettlementLines_Tenant_LedgerEntry");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerSettlement>().WithMany(x => x.Lines)
            .HasForeignKey(x => new { x.SettlementId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkCollection>().WithMany()
            .HasForeignKey(x => new { x.MilkCollectionId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkQualityDecision>().WithMany()
            .HasForeignKey(x => new { x.MilkQualityDecisionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany()
            .HasForeignKey(x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerPaymentConfiguration : IEntityTypeConfiguration<FarmerPayment>
{
    public void Configure(EntityTypeBuilder<FarmerPayment> builder)
    {
        builder.ToTable("FarmerPayments", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerPayments_Amounts", "[Amount] > 0 AND [ReversedAmount] >= 0 AND [ReversedAmount] <= [Amount]");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });
        builder.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.ReversedAmount).HasPrecision(18, 2);
        builder.Property(x => x.ReferenceNumber).HasMaxLength(120);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.RecordedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_FarmerPayments_Tenant_IdempotencyKey");
        builder.HasIndex(x => new { x.TenantId, x.SettlementId, x.Status })
            .HasDatabaseName("IX_FarmerPayments_Tenant_Settlement_Status");
        builder.HasIndex(x => new { x.TenantId, x.FarmerId, x.PaymentDate })
            .HasDatabaseName("IX_FarmerPayments_Tenant_Farmer_Date");
        builder.HasIndex(x => new { x.TenantId, x.FarmerLedgerEntryId }).IsUnique()
            .HasDatabaseName("UX_FarmerPayments_Tenant_LedgerEntry");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerSettlement>().WithMany()
            .HasForeignKey(x => new { x.SettlementId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany()
            .HasForeignKey(x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RecordedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerPaymentAdjustmentConfiguration : IEntityTypeConfiguration<FarmerPaymentAdjustment>
{
    public void Configure(EntityTypeBuilder<FarmerPaymentAdjustment> builder)
    {
        builder.ToTable("FarmerPaymentAdjustments", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerPaymentAdjustments_Amount", "[Amount] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(450);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_FarmerPaymentAdjustments_Tenant_IdempotencyKey");
        builder.HasIndex(x => new { x.TenantId, x.FarmerPaymentId, x.Status })
            .HasDatabaseName("IX_FarmerPaymentAdjustments_Tenant_Payment_Status");
        builder.HasIndex(x => new { x.TenantId, x.ReversalLedgerEntryId }).IsUnique()
            .HasFilter("[ReversalLedgerEntryId] IS NOT NULL").HasDatabaseName("UX_FarmerPaymentAdjustments_Tenant_ReversalLedgerEntry");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerPayment>().WithMany()
            .HasForeignKey(x => new { x.FarmerPaymentId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany()
            .HasForeignKey(x => new { x.ReversalLedgerEntryId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerSettlementAddendumConfiguration : IEntityTypeConfiguration<FarmerSettlementAddendum>
{
    public void Configure(EntityTypeBuilder<FarmerSettlementAddendum> builder)
    {
        builder.ToTable("FarmerSettlementAddenda", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerSettlementAddenda_Amounts",
                "[QuantityLitres] > 0 AND [RatePerLitre] >= 0 AND [Amount] >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.QuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.FatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.SNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.RatePerLitre).HasPrecision(18, 2);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ExpectedCollectionRowVersion).HasMaxLength(8).IsRequired();
        builder.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(450);
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_FarmerSettlementAddenda_Tenant_IdempotencyKey");
        builder.HasIndex(x => new { x.TenantId, x.MilkCollectionId }).IsUnique()
            .HasDatabaseName("UX_FarmerSettlementAddenda_Tenant_Collection").HasFilter("[Status] <> 'Rejected'");
        builder.HasIndex(x => new { x.TenantId, x.SettlementId, x.Status })
            .HasDatabaseName("IX_FarmerSettlementAddenda_Tenant_Settlement_Status");
        builder.HasIndex(x => new { x.TenantId, x.FarmerLedgerEntryId }).IsUnique()
            .HasFilter("[FarmerLedgerEntryId] IS NOT NULL").HasDatabaseName("UX_FarmerSettlementAddenda_Tenant_LedgerEntry");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerSettlement>().WithMany().HasForeignKey(x => new { x.SettlementId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany().HasForeignKey(x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerSettlementReversalConfiguration : IEntityTypeConfiguration<FarmerSettlementReversal>
{
    public void Configure(EntityTypeBuilder<FarmerSettlementReversal> builder)
    {
        builder.ToTable("FarmerSettlementReversals", table =>
        {
            table.UseSqlOutputClause(false);
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(450);
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_FarmerSettlementReversals_Tenant_Idempotency");
        builder.HasIndex(x => new { x.TenantId, x.SettlementId, x.Status })
            .HasDatabaseName("IX_FarmerSettlementReversals_Tenant_Settlement_Status");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerSettlement>().WithMany().HasForeignKey(x => new { x.SettlementId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
