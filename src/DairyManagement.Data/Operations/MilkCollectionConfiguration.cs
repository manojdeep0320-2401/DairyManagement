using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class MilkCollectionConfiguration : IEntityTypeConfiguration<MilkCollection>
{
    public void Configure(EntityTypeBuilder<MilkCollection> builder)
    {
        builder.ToTable("MilkCollections", table => table.UseSqlOutputClause(false));
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });

        builder.Property(x => x.ShiftType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.PricingStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.CollectionStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.SyncStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.LocationCaptureStatus).HasConversion<string>().HasMaxLength(24).IsRequired()
            .HasDefaultValue(GpsCaptureStatus.NotProvided);
        builder.Property(x => x.GpsPolicyRevision).HasDefaultValue(1);
        builder.Property(x => x.QuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.FatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.SNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.RatePerLitre).HasPrecision(18, 2);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.LocationAccuracyMeters).HasPrecision(10, 2);
        builder.Property(x => x.DeviceId).HasMaxLength(128);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450);
        builder.Property(x => x.ReviewReasons).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.TenantId, x.ClientEntryId }).IsUnique()
            .HasDatabaseName("UX_MilkCollections_Tenant_ClientEntryId");
        builder.HasIndex(x => new { x.TenantId, x.CollectionDate, x.ShiftType })
            .HasDatabaseName("IX_MilkCollections_Tenant_Date_Shift");
        builder.HasIndex(x => new { x.TenantId, x.FarmerId, x.CollectionDate })
            .HasDatabaseName("IX_MilkCollections_Tenant_Farmer_Date");
        builder.HasIndex(x => new { x.TenantId, x.CollectorId, x.CollectionDate })
            .HasDatabaseName("IX_MilkCollections_Tenant_Collector_Date");
        builder.HasIndex(x => new { x.TenantId, x.RouteId, x.CollectionDate })
            .HasDatabaseName("IX_MilkCollections_Tenant_Route_Date");
        builder.HasIndex(x => new { x.TenantId, x.CollectionDate, x.MilkType })
            .HasDatabaseName("IX_MilkCollections_Tenant_Date_MilkType");
        builder.HasIndex(x => new { x.TenantId, x.PricingStatus, x.CollectionDate })
            .HasDatabaseName("IX_MilkCollections_Tenant_PricingStatus_Date");
        builder.HasIndex(x => new { x.TenantId, x.SyncStatus, x.CollectionDate })
            .HasDatabaseName("IX_MilkCollections_Tenant_SyncStatus_Date");

        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Farmer>().WithMany()
            .HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Collector>().WithMany()
            .HasForeignKey(x => new { x.CollectorId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CollectionRoute>().WithMany()
            .HasForeignKey(x => new { x.RouteId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkRateChart>().WithMany().HasForeignKey(x => new { x.MilkRateChartId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkRateChartDetail>().WithMany().HasForeignKey(x => new { x.MilkRateChartDetailId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TenantMilkCollectionSettingsConfiguration : IEntityTypeConfiguration<TenantMilkCollectionSettings>
{
    public void Configure(EntityTypeBuilder<TenantMilkCollectionSettings> builder)
    {
        builder.ToTable("TenantMilkCollectionSettings");
        builder.HasKey(x => x.TenantId);
        builder.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.MinimumFatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.MaximumFatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.ReviewMinimumFatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.ReviewMaximumFatPercentage).HasPrecision(5, 2);
        builder.Property(x => x.MinimumSNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.MaximumSNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.ReviewMinimumSNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.ReviewMaximumSNFPercentage).HasPrecision(5, 2);
        builder.Property(x => x.ReviewAboveQuantityLitres).HasPrecision(12, 3);
        builder.Property(x => x.GpsPolicy).HasConversion<string>().HasMaxLength(32).IsRequired()
            .HasDefaultValue(TenantGpsPolicy.Optional);
        builder.Property(x => x.GpsPolicyRevision).HasDefaultValue(1);
        builder.Property(x => x.MaximumGpsAccuracyMeters).HasPrecision(10, 2);
        builder.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TenantUserPermissionGrantConfiguration : IEntityTypeConfiguration<TenantUserPermissionGrant>
{
    public void Configure(EntityTypeBuilder<TenantUserPermissionGrant> builder)
    {
        builder.ToTable("TenantUserPermissionGrants");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        builder.Property(x => x.Permission).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.GrantedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.RevokedBy).HasMaxLength(450);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.UserId, x.Permission }).IsUnique()
            .HasFilter("[RevokedAtUtc] IS NULL").HasDatabaseName("UX_TenantPermissionGrant_Active");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UserId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.GrantedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RevokedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkCollectionAdjustmentConfiguration : IEntityTypeConfiguration<MilkCollectionAdjustment>
{
    public void Configure(EntityTypeBuilder<MilkCollectionAdjustment> builder)
    {
        builder.ToTable("MilkCollectionAdjustments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.OriginalValuesJson).HasMaxLength(20_000).IsRequired();
        builder.Property(x => x.ProposedValuesJson).HasMaxLength(20_000).IsRequired();
        builder.Property(x => x.ExpectedCollectionRowVersion).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(450);
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.Status, x.RequestedAtUtc });
        builder.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.RequestedAtUtc });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkCollectionLocationScrubAuditConfiguration : IEntityTypeConfiguration<MilkCollectionLocationScrubAudit>
{
    public void Configure(EntityTypeBuilder<MilkCollectionLocationScrubAudit> builder)
    {
        builder.ToTable("MilkCollectionLocationScrubAudits");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.ScrubbedAtUtc }).IsUnique();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkCollectionCorrectionConfiguration : IEntityTypeConfiguration<MilkCollectionCorrection>
{
    public void Configure(EntityTypeBuilder<MilkCollectionCorrection> builder)
    {
        builder.ToTable("MilkCollectionCorrections");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.BeforeValuesJson).HasMaxLength(20_000).IsRequired();
        builder.Property(x => x.ProposedValuesJson).HasMaxLength(20_000).IsRequired();
        builder.Property(x => x.ExpectedCollectionRowVersion).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(450);
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TenantId, x.Status, x.RequestedAtUtc })
            .HasDatabaseName("IX_MilkCollectionCorrections_Tenant_Status_Date");
        builder.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.RequestedAtUtc })
            .HasDatabaseName("IX_MilkCollectionCorrections_Tenant_Collection_Date");
        builder.HasIndex(x => new { x.RequestedBy, x.TenantId });
        builder.HasIndex(x => new { x.ReviewedBy, x.TenantId });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MilkCollection>().WithMany()
            .HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
