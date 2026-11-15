using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class FarmerAdvanceConfiguration : IEntityTypeConfiguration<FarmerAdvance>
{
    public void Configure(EntityTypeBuilder<FarmerAdvance> builder)
    {
        builder.ToTable("FarmerAdvances", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerAdvances_Amounts", "[RequestedAmount] > 0 AND ([ApprovedAmount] IS NULL OR ([ApprovedAmount] > 0 AND [ApprovedAmount] <= [RequestedAmount]))");
            table.HasCheckConstraint("CK_FarmerAdvances_InterestFree", "1 = 1");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });
        builder.Property(x => x.AdvanceNumber).HasMaxLength(32).IsRequired();
        builder.Property(x => x.AdvanceTypeCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.AdvanceTypeName).HasMaxLength(80);
        builder.Property(x => x.RequestedAmount).HasPrecision(18, 2);
        builder.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
        builder.Property(x => x.Purpose).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ApprovalReason).HasMaxLength(500);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.AdvanceNumber }).IsUnique().HasDatabaseName("UX_FarmerAdvances_Tenant_Number");
        builder.HasIndex(x => new { x.TenantId, x.FarmerId, x.Status, x.RequestDate }).HasDatabaseName("IX_FarmerAdvances_Tenant_Farmer_Status_Date");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ApprovedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RejectedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CancelledBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerAdvanceDisbursementConfiguration : IEntityTypeConfiguration<FarmerAdvanceDisbursement>
{
    public void Configure(EntityTypeBuilder<FarmerAdvanceDisbursement> builder)
    {
        builder.ToTable("FarmerAdvanceDisbursements", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerAdvanceDisbursements_Amount", "[Amount] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId });
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.TransactionReference).HasMaxLength(120);
        builder.Property(x => x.ConfirmedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_AdvanceDisbursements_Tenant_Idempotency");
        builder.HasIndex(x => new { x.TenantId, x.FarmerAdvanceId, x.ConfirmedAtUtc }).HasDatabaseName("IX_AdvanceDisbursements_Tenant_Advance_Confirmed");
        builder.HasIndex(x => new { x.TenantId, x.FarmerLedgerEntryId }).IsUnique().HasDatabaseName("UX_AdvanceDisbursements_Tenant_LedgerEntry");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvance>().WithMany().HasForeignKey(x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany().HasForeignKey(x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ConfirmedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerAdvanceRecoveryPlanConfiguration : IEntityTypeConfiguration<FarmerAdvanceRecoveryPlan>
{
    public void Configure(EntityTypeBuilder<FarmerAdvanceRecoveryPlan> builder)
    {
        builder.ToTable("FarmerAdvanceRecoveryPlans", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_AdvanceRecoveryPlans_Amount", "[FixedRecoveryAmountPerCycle] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId });
        builder.Property(x => x.FixedRecoveryAmountPerCycle).HasPrecision(18, 2);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.FarmerAdvanceId, x.EffectiveCycleStart }).IsUnique()
            .HasDatabaseName("UX_AdvanceRecoveryPlans_Tenant_Advance_EffectiveCycle");
        builder.HasIndex(x => new { x.TenantId, x.EffectiveCycleStart }).HasDatabaseName("IX_AdvanceRecoveryPlans_Tenant_EffectiveCycle");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvance>().WithMany().HasForeignKey(x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerAdvanceRecoveryConfiguration : IEntityTypeConfiguration<FarmerAdvanceRecovery>
{
    public void Configure(EntityTypeBuilder<FarmerAdvanceRecovery> builder)
    {
        builder.ToTable("FarmerAdvanceRecoveries", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerAdvanceRecoveries_Amount", "[Amount] > 0");
            table.HasCheckConstraint("CK_FarmerAdvanceRecoveries_Source",
                "([Source] = 'SettlementDeduction' AND [FarmerSettlementId] IS NOT NULL AND [ReversalOfRecoveryId] IS NULL) OR ([Source] = 'ManualRepayment' AND [FarmerSettlementId] IS NULL AND [ReversalOfRecoveryId] IS NULL) OR ([Source] = 'Reversal' AND [ReversalOfRecoveryId] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId });
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Source).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.TransactionReference).HasMaxLength(120);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_AdvanceRecoveries_Tenant_Idempotency");
        builder.HasIndex(x => new { x.TenantId, x.FarmerAdvanceId, x.RecoveryDate }).HasDatabaseName("IX_AdvanceRecoveries_Tenant_Advance_Date");
        builder.HasIndex(x => new { x.TenantId, x.FarmerSettlementId, x.FarmerAdvanceId }).IsUnique()
            .HasFilter("[Source] = 'SettlementDeduction'").HasDatabaseName("UX_AdvanceRecoveries_Tenant_Settlement_Advance");
        builder.HasIndex(x => new { x.TenantId, x.FarmerLedgerEntryId }).IsUnique()
            .HasFilter("[FarmerLedgerEntryId] IS NOT NULL").HasDatabaseName("UX_AdvanceRecoveries_Tenant_LedgerEntry");
        builder.HasIndex(x => new { x.TenantId, x.ReversalOfRecoveryId }).HasFilter("[ReversalOfRecoveryId] IS NOT NULL")
            .HasDatabaseName("IX_AdvanceRecoveries_Tenant_ReversalOf");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvance>().WithMany().HasForeignKey(x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerSettlement>().WithMany().HasForeignKey(x => new { x.FarmerSettlementId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvanceRecovery>().WithMany().HasForeignKey(x => new { x.ReversalOfRecoveryId, x.TenantId, x.FarmerAdvanceId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany().HasForeignKey(x => new { x.FarmerLedgerEntryId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerAdvanceReversalRequestConfiguration : IEntityTypeConfiguration<FarmerAdvanceReversalRequest>
{
    public void Configure(EntityTypeBuilder<FarmerAdvanceReversalRequest> builder)
    {
        builder.ToTable("FarmerAdvanceReversalRequests", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_AdvanceReversalRequests_Amount", "[Amount] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(450);
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_AdvanceReversals_Tenant_Idempotency");
        builder.HasIndex(x => new { x.TenantId, x.FarmerAdvanceId, x.OriginalRecoveryId, x.Status })
            .HasDatabaseName("IX_AdvanceReversals_Tenant_Recovery_Status");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvance>().WithMany().HasForeignKey(x => new { x.FarmerAdvanceId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvanceRecovery>().WithMany().HasForeignKey(x => new { x.OriginalRecoveryId, x.TenantId, x.FarmerAdvanceId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerAdvanceRecovery>().WithMany().HasForeignKey(x => new { x.ReversalRecoveryId, x.TenantId, x.FarmerAdvanceId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerAdvanceId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
