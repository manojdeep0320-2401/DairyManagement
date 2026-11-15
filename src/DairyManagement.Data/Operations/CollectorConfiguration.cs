using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class CollectorConfiguration : IEntityTypeConfiguration<Collector>
{
    public void Configure(EntityTypeBuilder<Collector> builder)
    {
        builder.ToTable("Collectors");
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.CollectorCode).HasMaxLength(24).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(160).IsRequired();
        builder.Property(x => x.FatherName).HasMaxLength(160);
        builder.Property(x => x.MobileNumber).HasMaxLength(13).IsRequired();
        builder.Property(x => x.AlternateMobileNumber).HasMaxLength(13);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.Village).HasMaxLength(120);
        builder.Property(x => x.District).HasMaxLength(120);
        builder.Property(x => x.State).HasMaxLength(100);
        builder.Property(x => x.Pincode).HasMaxLength(6);
        builder.Property(x => x.EmploymentType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(1000);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450);

        builder.HasIndex(x => new { x.TenantId, x.CollectorCode }).IsUnique().HasDatabaseName("UX_Collectors_TenantId_CollectorCode");
        builder.HasIndex(x => new { x.TenantId, x.MobileNumber }).IsUnique().HasFilter("[IsActive] = 1").HasDatabaseName("UX_Collectors_TenantId_MobileNumber_Active");
        builder.HasIndex(x => x.ApplicationUserId).IsUnique().HasFilter("[ApplicationUserId] IS NOT NULL").HasDatabaseName("UX_Collectors_ApplicationUserId");
        builder.HasIndex(x => new { x.TenantId, x.FullName }).HasDatabaseName("IX_Collectors_TenantId_FullName");
        builder.HasIndex(x => new { x.TenantId, x.IsActive, x.JoiningDate }).HasDatabaseName("IX_Collectors_TenantId_Status_JoiningDate");
        builder.HasIndex(x => new { x.TenantId, x.Village, x.FullName }).HasDatabaseName("IX_Collectors_TenantId_Village_FullName");

        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { x.ApplicationUserId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
