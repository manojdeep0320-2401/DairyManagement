using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Farmers;

public sealed class FarmerConfiguration : IEntityTypeConfiguration<Farmer>
{
    public void Configure(EntityTypeBuilder<Farmer> builder)
    {
        builder.ToTable("Farmers");
        builder.HasKey(farmer => farmer.Id);
        builder.HasAlternateKey(farmer => new { farmer.Id, farmer.TenantId });
        builder.Property(farmer => farmer.FarmerCode).HasMaxLength(24).IsRequired();
        builder.Property(farmer => farmer.FullName).HasMaxLength(160).IsRequired();
        builder.Property(farmer => farmer.FatherName).HasMaxLength(160);
        builder.Property(farmer => farmer.MobileNumber).HasMaxLength(13).IsRequired();
        builder.Property(farmer => farmer.AlternateMobileNumber).HasMaxLength(13);
        builder.Property(farmer => farmer.Address).HasMaxLength(500);
        builder.Property(farmer => farmer.Village).HasMaxLength(120).IsRequired();
        builder.Property(farmer => farmer.District).HasMaxLength(120).IsRequired();
        builder.Property(farmer => farmer.State).HasMaxLength(100).IsRequired();
        builder.Property(farmer => farmer.Pincode).HasMaxLength(6).IsRequired();
        builder.Property(farmer => farmer.RegistrationDate).HasColumnType("date");
        builder.Property(farmer => farmer.Remarks).HasMaxLength(1000);
        builder.Property(farmer => farmer.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(farmer => farmer.UpdatedBy).HasMaxLength(450);

        builder.HasIndex(farmer => new { farmer.TenantId, farmer.FarmerCode })
            .IsUnique()
            .HasDatabaseName("UX_Farmers_TenantId_FarmerCode");
        builder.HasIndex(farmer => new { farmer.TenantId, farmer.MobileNumber })
            .IsUnique()
            .HasFilter("[IsActive] = 1")
            .HasDatabaseName("UX_Farmers_TenantId_MobileNumber_Active");
        builder.HasIndex(farmer => new { farmer.TenantId, farmer.Village, farmer.FullName })
            .HasDatabaseName("IX_Farmers_TenantId_Village_FullName");
        builder.HasIndex(farmer => new { farmer.TenantId, farmer.IsActive, farmer.RegistrationDate })
            .HasDatabaseName("IX_Farmers_TenantId_Status_RegistrationDate");

        builder.HasOne<Tenant>().WithMany().HasForeignKey(farmer => farmer.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(farmer => farmer.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(farmer => farmer.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
