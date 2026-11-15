using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class TenantCodeCounterConfiguration : IEntityTypeConfiguration<TenantCodeCounter>
{
    public void Configure(EntityTypeBuilder<TenantCodeCounter> builder)
    {
        builder.ToTable("TenantCodeCounters");
        builder.HasKey(x => new { x.TenantId, x.CodeType });
        builder.Property(x => x.CodeType).HasMaxLength(32).IsRequired();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
