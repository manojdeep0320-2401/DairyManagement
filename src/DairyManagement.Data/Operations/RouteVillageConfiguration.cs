using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class RouteVillageConfiguration : IEntityTypeConfiguration<RouteVillage>
{
    public void Configure(EntityTypeBuilder<RouteVillage> builder)
    {
        builder.ToTable("RouteVillages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(450);
        builder.HasIndex(x => new { x.TenantId, x.RouteId, x.VillageId }).IsUnique().HasFilter("[IsActive] = 1").HasDatabaseName("UX_RouteVillages_Active_Route_Village");
        builder.HasIndex(x => new { x.TenantId, x.RouteId, x.StopOrder }).IsUnique().HasFilter("[IsActive] = 1").HasDatabaseName("UX_RouteVillages_Active_StopOrder");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CollectionRoute>().WithMany().HasForeignKey(x => new { x.RouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Village>().WithMany().HasForeignKey(x => new { x.VillageId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.UpdatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
