using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class FarmerLedgerEntryConfiguration : IEntityTypeConfiguration<FarmerLedgerEntry>
{
    public void Configure(EntityTypeBuilder<FarmerLedgerEntry> builder)
    {
        builder.ToTable("FarmerLedgerEntries", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_FarmerLedgerEntries_Amounts",
                "[DebitAmount] >= 0 AND [CreditAmount] >= 0 AND (([DebitAmount] = 0 AND [CreditAmount] > 0) OR ([DebitAmount] > 0 AND [CreditAmount] = 0) OR ([EntryType] = 'OpeningBalance' AND [DebitAmount] = 0 AND [CreditAmount] = 0))");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });
        builder.Property(x => x.EntryType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.DebitAmount).HasPrecision(18, 2);
        builder.Property(x => x.CreditAmount).HasPrecision(18, 2);
        builder.Property(x => x.Description).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.PostedBy).HasMaxLength(450).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.FarmerId, x.EntryDate, x.PostedAtUtc, x.Id })
            .HasDatabaseName("IX_FarmerLedgerEntries_Tenant_Farmer_Date");
        builder.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceId }).IsUnique()
            .HasFilter("[SourceId] IS NOT NULL").HasDatabaseName("UX_FarmerLedgerEntries_Tenant_Source");
        builder.HasIndex(x => new { x.TenantId, x.FarmerId }).IsUnique()
            .HasFilter("[EntryType] = 'OpeningBalance'").HasDatabaseName("UX_FarmerLedgerEntries_OpeningBalance");
        builder.HasIndex(x => new { x.TenantId, x.ReversalOfEntryId })
            .HasFilter("[ReversalOfEntryId] IS NOT NULL").HasDatabaseName("IX_FarmerLedgerEntries_ReversalOfEntry");

        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.PostedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FarmerLedgerEntry>().WithMany().HasForeignKey(x => new { x.ReversalOfEntryId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}
