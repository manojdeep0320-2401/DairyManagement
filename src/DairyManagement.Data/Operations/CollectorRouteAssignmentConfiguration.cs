using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class CollectorRouteAssignmentConfiguration : IEntityTypeConfiguration<CollectorRouteAssignment>
{
    public void Configure(EntityTypeBuilder<CollectorRouteAssignment> builder)
    {
        builder.ToTable("CollectorRouteAssignments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ShiftType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.EndedBy).HasMaxLength(450);
        builder.HasIndex(x => new { x.TenantId, x.CollectorId, x.ShiftType, x.EffectiveFrom, x.EffectiveTo }).HasDatabaseName("IX_Assignments_Tenant_Collector_Shift_Dates");
        builder.HasIndex(x => new { x.TenantId, x.RouteId, x.ShiftType, x.IsActive, x.EffectiveFrom }).HasDatabaseName("IX_Assignments_Tenant_Route_Shift_Status_Date");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Collector>().WithMany().HasForeignKey(x => new { x.CollectorId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CollectionRoute>().WithMany().HasForeignKey(x => new { x.RouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.EndedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
