using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public sealed class TenantQualityConfigurationEntityConfiguration : IEntityTypeConfiguration<TenantQualityConfiguration>
{
    public void Configure(EntityTypeBuilder<TenantQualityConfiguration> b)
    {
        b.ToTable("TenantQualityConfigurations", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_TenantQualityConfigurations_Version", "[VersionNumber] >= 1");
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.CreatedBy).HasMaxLength(450);
        b.HasIndex(x => new { x.TenantId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_TenantQualityConfigurations_Tenant_Version");
        b.HasIndex(x => new { x.TenantId, x.EffectiveFrom }).IsUnique()
            .HasDatabaseName("UX_TenantQualityConfigurations_Tenant_EffectiveFrom");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityStandardConfiguration : IEntityTypeConfiguration<MilkQualityStandard>
{
    public void Configure(EntityTypeBuilder<MilkQualityStandard> b)
    {
        b.ToTable("MilkQualityStandards", table =>
        {
            table.UseSqlOutputClause(false);
            table.HasCheckConstraint("CK_MilkQualityStandards_EffectivePeriod", "[EffectiveTo] IS NULL OR [EffectiveFrom] < [EffectiveTo]");
            table.HasCheckConstraint("CK_MilkQualityStandards_Version", "[VersionNumber] >= 1");
            table.HasCheckConstraint("CK_MilkQualityStandards_FatRange", "[MinimumFatPercentage] IS NULL OR [MaximumFatPercentage] IS NULL OR [MinimumFatPercentage] <= [MaximumFatPercentage]");
            table.HasCheckConstraint("CK_MilkQualityStandards_SNFRange", "[MinimumSNFPercentage] IS NULL OR [MaximumSNFPercentage] IS NULL OR [MinimumSNFPercentage] <= [MaximumSNFPercentage]");
            table.HasCheckConstraint("CK_MilkQualityStandards_TemperatureRange", "[MinimumTemperatureCelsius] IS NULL OR [MaximumTemperatureCelsius] IS NULL OR [MinimumTemperatureCelsius] <= [MaximumTemperatureCelsius]");
            table.HasCheckConstraint("CK_MilkQualityStandards_DensityRange", "[MinimumDensity] IS NULL OR [MaximumDensity] IS NULL OR [MinimumDensity] <= [MaximumDensity]");
            table.HasCheckConstraint("CK_MilkQualityStandards_AcidityRange", "[MinimumAcidity] IS NULL OR [MaximumAcidity] IS NULL OR [MinimumAcidity] <= [MaximumAcidity]");
            table.HasCheckConstraint("CK_MilkQualityStandards_DensityUnit", "([MinimumDensity] IS NULL AND [MaximumDensity] IS NULL AND [DensityUnit] IS NULL) OR ([MinimumDensity] IS NOT NULL OR [MaximumDensity] IS NOT NULL) AND [DensityUnit] IS NOT NULL");
            table.HasCheckConstraint("CK_MilkQualityStandards_AcidityUnit", "([MinimumAcidity] IS NULL AND [MaximumAcidity] IS NULL AND [AcidityUnit] IS NULL AND [AcidityMethod] IS NULL) OR ([MinimumAcidity] IS NOT NULL OR [MaximumAcidity] IS NOT NULL) AND [AcidityUnit] IS NOT NULL AND [AcidityMethod] IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.MinimumFatPercentage).HasPrecision(5, 2);
        b.Property(x => x.MaximumFatPercentage).HasPrecision(5, 2);
        b.Property(x => x.MinimumSNFPercentage).HasPrecision(5, 2);
        b.Property(x => x.MaximumSNFPercentage).HasPrecision(5, 2);
        b.Property(x => x.MinimumTemperatureCelsius).HasPrecision(7, 3);
        b.Property(x => x.MaximumTemperatureCelsius).HasPrecision(7, 3);
        b.Property(x => x.MinimumDensity).HasPrecision(18, 6);
        b.Property(x => x.MaximumDensity).HasPrecision(18, 6);
        b.Property(x => x.DensityUnit).HasMaxLength(32);
        b.Property(x => x.MinimumAcidity).HasPrecision(18, 6);
        b.Property(x => x.MaximumAcidity).HasPrecision(18, 6);
        b.Property(x => x.AcidityUnit).HasMaxLength(32);
        b.Property(x => x.AcidityMethod).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ApprovedBy).HasMaxLength(450);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.MilkType, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_MilkQualityStandards_Tenant_Type_Version");
        b.HasIndex(x => new { x.TenantId, x.MilkType, x.Status, x.EffectiveFrom, x.EffectiveTo })
            .HasDatabaseName("IX_MilkQualityStandards_Tenant_Type_Status_Effective");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ApprovedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualitySampleConfiguration : IEntityTypeConfiguration<MilkQualitySample>
{
    public void Configure(EntityTypeBuilder<MilkQualitySample> b)
    {
        b.ToTable("MilkQualitySamples", t =>
        {
            t.UseSqlOutputClause(false);
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.SampleNumber).HasMaxLength(80).IsRequired();
        b.Property(x => x.SampleType).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.CollectedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.SampleNumber }).IsUnique().HasDatabaseName("UX_MilkQualitySamples_Tenant_SampleNumber");
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_MilkQualitySamples_Tenant_Idempotency");
        b.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.CreatedAtUtc }).HasDatabaseName("IX_MilkQualitySamples_Tenant_Collection_Created");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CollectedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CreatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityTestAttemptConfiguration : IEntityTypeConfiguration<MilkQualityTestAttempt>
{
    public void Configure(EntityTypeBuilder<MilkQualityTestAttempt> b)
    {
        b.ToTable("MilkQualityTestAttempts", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_MilkQualityTestAttempts_AttemptNumber", "[AttemptNumber] >= 1");
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.AssessmentStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.FatPercentage).HasPrecision(5, 2);
        b.Property(x => x.SNFPercentage).HasPrecision(5, 2);
        b.Property(x => x.TemperatureCelsius).HasPrecision(7, 3);
        b.Property(x => x.Density).HasPrecision(18, 6);
        b.Property(x => x.DensityUnit).HasMaxLength(32);
        b.Property(x => x.Acidity).HasPrecision(18, 6);
        b.Property(x => x.AcidityUnit).HasMaxLength(32);
        b.Property(x => x.AcidityMethod).HasMaxLength(100);
        b.Property(x => x.TestMethod).HasMaxLength(100).IsRequired();
        b.Property(x => x.DeviceId).HasMaxLength(100);
        b.Property(x => x.TestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.MilkQualitySampleId, x.AttemptNumber }).IsUnique()
            .HasDatabaseName("UX_MilkQualityTestAttempts_Tenant_Sample_Attempt");
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_MilkQualityTestAttempts_Tenant_Idempotency");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualitySample>().WithMany(x => x.Attempts).HasForeignKey(x => new { x.MilkQualitySampleId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityStandard>().WithMany().HasForeignKey(x => new { x.MilkQualityStandardId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.TestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkAdulterationTestConfiguration : IEntityTypeConfiguration<MilkAdulterationTest>
{
    public void Configure(EntityTypeBuilder<MilkAdulterationTest> b)
    {
        b.ToTable("MilkAdulterationTests", t => t.UseSqlOutputClause(false));
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.TestType).HasConversion<string>().HasMaxLength(32).IsRequired();
        b.Property(x => x.Result).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Method).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.EvidenceReference).HasMaxLength(500);
        b.Property(x => x.TestedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.MilkQualityTestAttemptId, x.TestType }).IsUnique()
            .HasDatabaseName("UX_MilkAdulterationTests_Tenant_Attempt_Type");
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_MilkAdulterationTests_Tenant_Idempotency");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityTestAttempt>().WithMany(x => x.AdulterationTests)
            .HasForeignKey(x => new { x.MilkQualityTestAttemptId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.TestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityDecisionConfiguration : IEntityTypeConfiguration<MilkQualityDecision>
{
    public void Configure(EntityTypeBuilder<MilkQualityDecision> b)
    {
        b.ToTable("MilkQualityDecisions", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_MilkQualityDecisions_Quantities", "[SequenceNumber] >= 1 AND [AcceptedQuantityLitres] >= 0 AND [RejectedQuantityLitres] >= 0 AND [HeldQuantityLitres] >= 0");
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.AcceptedQuantityLitres).HasPrecision(12, 3);
        b.Property(x => x.RejectedQuantityLitres).HasPrecision(12, 3);
        b.Property(x => x.HeldQuantityLitres).HasPrecision(12, 3);
        b.Property(x => x.RequiredReason).HasMaxLength(500).IsRequired();
        b.Property(x => x.DecidedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.SequenceNumber }).IsUnique()
            .HasDatabaseName("UX_MilkQualityDecisions_Tenant_Collection_Sequence");
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_MilkQualityDecisions_Tenant_Idempotency");
        b.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.DecidedAtUtc }).HasDatabaseName("IX_MilkQualityDecisions_Tenant_Collection_Decided");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityRetestRequest>().WithMany().HasForeignKey(x => new { x.RetestRequestId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.DecidedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityDecisionAllocationConfiguration : IEntityTypeConfiguration<MilkQualityDecisionAllocation>
{
    public void Configure(EntityTypeBuilder<MilkQualityDecisionAllocation> b)
    {
        b.ToTable("MilkQualityDecisionAllocations", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_MilkQualityDecisionAllocations_Quantity", "[AcceptedQuantityLitres] > 0");
        });
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.AcceptedQuantityLitres).HasPrecision(12, 3);
        b.HasIndex(x => new { x.TenantId, x.MilkQualityDecisionId, x.MilkQualityTestAttemptId }).IsUnique()
            .HasDatabaseName("UX_MilkQualityDecisionAllocations_Tenant_Decision_Test");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityDecision>().WithMany(x => x.Allocations).HasForeignKey(x => new { x.MilkQualityDecisionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityTestAttempt>().WithMany().HasForeignKey(x => new { x.MilkQualityTestAttemptId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityRetestRequestConfiguration : IEntityTypeConfiguration<MilkQualityRetestRequest>
{
    public void Configure(EntityTypeBuilder<MilkQualityRetestRequest> b)
    {
        b.ToTable("MilkQualityRetestRequests", t => t.UseSqlOutputClause(false));
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.IdempotencyKey).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.RequiredReason).HasMaxLength(500).IsRequired();
        b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(450);
        b.Property(x => x.ReviewReason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_MilkQualityRetestRequests_Tenant_Idempotency");
        b.HasIndex(x => new { x.TenantId, x.MilkQualitySampleId }).IsUnique().HasFilter("[Status] IN ('PendingApproval', 'Approved')")
            .HasDatabaseName("UX_MilkQualityRetestRequests_Tenant_Sample_Active");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualitySample>().WithMany().HasForeignKey(x => new { x.MilkQualitySampleId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityTestAttempt>().WithMany().HasForeignKey(x => new { x.ConsumedTestAttemptId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.RequestedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ReviewedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityRetestHistoryConfiguration : IEntityTypeConfiguration<MilkQualityRetestHistory>
{
    public void Configure(EntityTypeBuilder<MilkQualityRetestHistory> b)
    {
        b.ToTable("MilkQualityRetestHistories", t => t.UseSqlOutputClause(false));
        b.HasKey(x => x.Id);
        b.Property(x => x.Action).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.PerformedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.MilkQualityRetestRequestId, x.PerformedAtUtc })
            .HasDatabaseName("IX_MilkQualityRetestHistories_Tenant_Request_Performed");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityRetestRequest>().WithMany().HasForeignKey(x => new { x.MilkQualityRetestRequestId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityTestAttempt>().WithMany().HasForeignKey(x => new { x.MilkQualityTestAttemptId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.PerformedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkQualityPriceSegmentConfiguration : IEntityTypeConfiguration<MilkQualityPriceSegment>
{
    public void Configure(EntityTypeBuilder<MilkQualityPriceSegment> b)
    {
        b.ToTable("MilkQualityPriceSegments", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_MilkQualityPriceSegments_Quantity", "[AppliedQuantityLitres] > 0");
            t.HasCheckConstraint("CK_MilkQualityPriceSegments_Price", "([Status] = 'Priced' AND [RatePerLitre] IS NOT NULL AND [Amount] IS NOT NULL) OR ([Status] <> 'Priced' AND [RatePerLitre] IS NULL AND [Amount] IS NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.AppliedQuantityLitres).HasPrecision(12, 3);
        b.Property(x => x.AppliedFatPercentage).HasPrecision(5, 2);
        b.Property(x => x.AppliedSNFPercentage).HasPrecision(5, 2);
        b.Property(x => x.RatePerLitre).HasPrecision(18, 2);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.PricingReason).HasMaxLength(300);
        b.Property(x => x.CalculatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.MilkQualityDecisionAllocationId, x.CalculatedAtUtc })
            .HasDatabaseName("IX_MilkQualityPriceSegments_Tenant_Allocation_Calculated");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityDecision>().WithMany().HasForeignKey(x => new { x.MilkQualityDecisionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityDecisionAllocation>().WithMany().HasForeignKey(x => new { x.MilkQualityDecisionAllocationId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkRateChart>().WithMany().HasForeignKey(x => new { x.MilkRateChartId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkRateChartDetail>().WithMany().HasForeignKey(x => new { x.MilkRateChartDetailId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.CalculatedBy, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
    }
}
