using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class ChillingCentreConfiguration : IEntityTypeConfiguration<ChillingCentre>
{
    public void Configure(EntityTypeBuilder<ChillingCentre> b)
    {
        b.ToTable("ChillingCentres", t =>
        {
            t.HasCheckConstraint("CK_ChillingCentres_Location", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.CentreCode).HasMaxLength(24).IsRequired();
        b.Property(x => x.CentreName).HasMaxLength(160).IsRequired();
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.Village).HasMaxLength(120);
        b.Property(x => x.District).HasMaxLength(120);
        b.Property(x => x.State).HasMaxLength(100);
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.Property(x => x.ContactNumber).HasMaxLength(20);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.UpdatedBy).HasMaxLength(450);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.CentreCode }).IsUnique().HasDatabaseName("UX_ChillingCentres_Tenant_Code");
        b.HasIndex(x => new { x.TenantId, x.IsActive, x.CentreName }).HasDatabaseName("IX_ChillingCentres_Tenant_Status_Name");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ChillingCentreUserAssignmentConfiguration : IEntityTypeConfiguration<ChillingCentreUserAssignment>
{
    public void Configure(EntityTypeBuilder<ChillingCentreUserAssignment> b)
    {
        b.ToTable("ChillingCentreUserAssignments");
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.AssignmentType).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.AssignedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.RevokedBy).HasMaxLength(450);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.ChillingCentreId, x.UserId, x.AssignmentType })
            .IsUnique().HasFilter("[IsActive] = 1").HasDatabaseName("UX_ChillingCentreAssignments_Active_User");
        b.HasIndex(x => new { x.TenantId, x.ChillingCentreId, x.AssignmentType })
            .IsUnique().HasFilter("[IsActive] = 1 AND [AssignmentType] = 'Manager'")
            .HasDatabaseName("UX_ChillingCentreAssignments_Active_Manager");
        b.HasIndex(x => new { x.TenantId, x.UserId, x.IsActive }).HasDatabaseName("IX_ChillingCentreAssignments_Tenant_User");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.ChillingCentreId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UserId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.AssignedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RevokedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkStorageTankConfiguration : IEntityTypeConfiguration<MilkStorageTank>
{
    public void Configure(EntityTypeBuilder<MilkStorageTank> b)
    {
        b.ToTable("MilkStorageTanks", t =>
            t.HasCheckConstraint("CK_MilkStorageTanks_Capacity", "[CapacityLitres] > 0"));
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.TankCode).HasMaxLength(24).IsRequired();
        b.Property(x => x.TankName).HasMaxLength(120).IsRequired();
        b.Property(x => x.CapacityLitres).HasPrecision(14, 3);
        b.Property(x => x.CompatibilityPolicy).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.StockRevision).IsConcurrencyToken();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.UpdatedBy).HasMaxLength(450);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.ChillingCentreId, x.TankCode }).IsUnique()
            .HasDatabaseName("UX_MilkStorageTanks_Tenant_Centre_Code");
        b.HasIndex(x => new { x.TenantId, x.ChillingCentreId, x.IsActive, x.TankName })
            .HasDatabaseName("IX_MilkStorageTanks_Tenant_Centre_Status_Name");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.ChillingCentreId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
