using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class OperationalAuditLogConfiguration : IEntityTypeConfiguration<OperationalAuditLog>
{
    public void Configure(EntityTypeBuilder<OperationalAuditLog> builder)
    {
        builder.ToTable("OperationalAuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ActionName).HasMaxLength(64).IsRequired();
        builder.Property(x => x.PerformedBy).HasMaxLength(450).IsRequired();
        builder.Property(x => x.Details).HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.Timestamp }).HasDatabaseName("IX_Audit_Tenant_Entity_Timestamp");
        builder.HasIndex(x => new { x.TenantId, x.PerformedBy, x.Timestamp }).HasDatabaseName("IX_Audit_Tenant_PerformedBy_Timestamp");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.PerformedBy, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
