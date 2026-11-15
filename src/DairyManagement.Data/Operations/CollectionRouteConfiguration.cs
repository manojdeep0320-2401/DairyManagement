using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class CollectionRouteConfiguration : IEntityTypeConfiguration<CollectionRoute>
{
    public void Configure(EntityTypeBuilder<CollectionRoute> builder)
    {
        builder.ToTable("CollectionRoutes");
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });
        builder.Property(x => x.RouteCode).HasMaxLength(24).IsRequired();
        builder.Property(x => x.RouteName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450);
        builder.HasIndex(x => new { x.TenantId, x.RouteCode }).IsUnique().HasDatabaseName("UX_CollectionRoutes_TenantId_RouteCode");
        builder.HasIndex(x => new { x.TenantId, x.RouteName }).HasDatabaseName("IX_CollectionRoutes_TenantId_RouteName");
        builder.HasIndex(x => new { x.TenantId, x.IsActive, x.RouteName }).HasDatabaseName("IX_CollectionRoutes_TenantId_Status_Name");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
