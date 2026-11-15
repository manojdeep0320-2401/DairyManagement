using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class TenantMilkPricingSettingsConfiguration : IEntityTypeConfiguration<TenantMilkPricingSettings>
{
    public void Configure(EntityTypeBuilder<TenantMilkPricingSettings> builder)
    {
        builder.ToTable("TenantMilkPricingSettings", table => table.HasCheckConstraint(
            "CK_TenantMilkPricingSettings_Precision", "[AmountDecimalPlaces] = 2 AND [RateDecimalPlaces] = 2"));
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.CowPricingMethod).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.BuffaloPricingMethod).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.MidpointRoundingMode).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.TenantId).IsUnique().HasDatabaseName("UX_TenantMilkPricingSettings_Tenant");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkRateChartConfiguration : IEntityTypeConfiguration<MilkRateChart>
{
    public void Configure(EntityTypeBuilder<MilkRateChart> builder)
    {
        builder.ToTable("MilkRateCharts", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_MilkRateCharts_EffectivePeriod", "[EffectiveToUtc] IS NULL OR [EffectiveFromUtc] < [EffectiveToUtc]");
            table.HasCheckConstraint("CK_MilkRateCharts_Version", "[VersionNumber] >= 1");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.ChartCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ChartName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.PricingMethod).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ApprovedBy).HasMaxLength(450);
        builder.Property(x => x.ActivatedBy).HasMaxLength(450);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.ChartCode }).IsUnique()
            .HasDatabaseName("UX_MilkRateCharts_Tenant_ChartCode");
        builder.HasIndex(x => new { x.TenantId, x.MilkType, x.Status, x.EffectiveFromUtc, x.EffectiveToUtc })
            .HasDatabaseName("IX_MilkRateCharts_Tenant_Type_Status_Effective");
        builder.HasIndex(x => new { x.TenantId, x.PreviousVersionId, x.VersionNumber })
            .HasDatabaseName("IX_MilkRateCharts_Tenant_Previous_Version");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkRateChart>().WithMany().HasForeignKey(x => new { x.PreviousVersionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ApprovedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ActivatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkRateChartDetailConfiguration : IEntityTypeConfiguration<MilkRateChartDetail>
{
    public void Configure(EntityTypeBuilder<MilkRateChartDetail> builder)
    {
        builder.ToTable("MilkRateChartDetails", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_MilkRateChartDetails_PositiveRate", "[RatePerLitre] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.FatValue).HasPrecision(5, 2);
        builder.Property(x => x.FatFrom).HasPrecision(5, 2);
        builder.Property(x => x.FatTo).HasPrecision(5, 2);
        builder.Property(x => x.SNFFrom).HasPrecision(5, 2);
        builder.Property(x => x.SNFTo).HasPrecision(5, 2);
        builder.Property(x => x.RatePerLitre).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.TenantId, x.MilkRateChartId, x.SortOrder }).IsUnique()
            .HasDatabaseName("UX_MilkRateChartDetails_Tenant_Chart_Order");
        builder.HasIndex(x => new { x.TenantId, x.MilkRateChartId, x.FatValue }).IsUnique()
            .HasFilter("[FatValue] IS NOT NULL").HasDatabaseName("UX_MilkRateChartDetails_Tenant_Chart_Fat");
        builder.HasIndex(x => new { x.TenantId, x.MilkRateChartId, x.FatFrom, x.SNFFrom })
            .HasDatabaseName("IX_MilkRateChartDetails_Tenant_Chart_Matrix");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkRateChart>().WithMany(x => x.Details).HasForeignKey(x => new { x.MilkRateChartId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkPricingHistoryConfiguration : IEntityTypeConfiguration<MilkPricingHistory>
{
    public void Configure(EntityTypeBuilder<MilkPricingHistory> builder)
    {
        builder.ToTable("MilkPricingHistories", table => table.UseSqlOutputClause(false));
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.PricingStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.PricingAction).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.AppliedQuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.AppliedFatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.AppliedSNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.AppliedRatePerLitre).HasPrecision(18, 2);
        builder.Property(x => x.CalculatedAmount).HasPrecision(18, 2);
        builder.Property(x => x.PricingReason).HasMaxLength(300);
        builder.Property(x => x.CalculatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.CalculatedAtUtc })
            .HasDatabaseName("IX_MilkPricingHistories_Tenant_Collection_Calculated");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkRateChart>().WithMany().HasForeignKey(x => new { x.MilkRateChartId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkRateChartDetail>().WithMany().HasForeignKey(x => new { x.MilkRateChartDetailId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkPricingHistory>().WithMany().HasForeignKey(x => new { x.PreviousPricingHistoryId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CalculatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
