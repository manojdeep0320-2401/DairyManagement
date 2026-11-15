using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class ChillingModel
{
    public static void Tenant<T>(EntityTypeBuilder<T> b) where T : class, ITenantOwnedEntity
    {
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }

    public static void Quantity(PropertyBuilder<decimal> p) => p.HasPrecision(18, 3);
    public static void Quantity(PropertyBuilder<decimal?> p) => p.HasPrecision(18, 3);
}

public sealed class TenantChillingSettingsConfiguration : IEntityTypeConfiguration<TenantChillingSettings>
{
    public void Configure(EntityTypeBuilder<TenantChillingSettings> b)
    {
        b.ToTable("TenantChillingSettings"); b.HasKey(x => x.TenantId);
        foreach (var name in new[] { nameof(TenantChillingSettings.WarningMinimumCelsius), nameof(TenantChillingSettings.WarningMaximumCelsius),
                     nameof(TenantChillingSettings.CriticalMinimumCelsius), nameof(TenantChillingSettings.CriticalMaximumCelsius) })
            b.Property<decimal?>(name).HasPrecision(8, 3);
        b.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).IsRowVersion();
        b.ToTable(t => t.HasCheckConstraint("CK_TenantChillingSettings_TemperatureLimits",
            "([WarningMinimumCelsius] IS NULL OR [WarningMaximumCelsius] IS NULL OR [WarningMinimumCelsius] <= [WarningMaximumCelsius]) AND ([CriticalMinimumCelsius] IS NULL OR [CriticalMaximumCelsius] IS NULL OR [CriticalMinimumCelsius] <= [CriticalMaximumCelsius])"));
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkReceiptConfiguration : IEntityTypeConfiguration<MilkReceipt>
{
    public void Configure(EntityTypeBuilder<MilkReceipt> b)
    {
        b.ToTable("MilkReceipts", t => t.HasCheckConstraint("CK_MilkReceipts_Quantity", "[ReceivedQuantityLitres] > 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.ReceiptNumber).HasMaxLength(32).IsRequired(); b.Property(x => x.Remarks).HasMaxLength(1000);
        b.Property(x => x.ReceivedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).IsRowVersion();
        ChillingModel.Quantity(b.Property(x => x.ReceivedQuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.ReceiptNumber }).IsUnique().HasDatabaseName("UX_MilkReceipts_Tenant_Number");
        b.HasIndex(x => new { x.TenantId, x.CentreId, x.ReceivedAtUtc }).HasDatabaseName("IX_MilkReceipts_Centre_Date");
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_MilkReceipts_Idempotency");
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Sources).WithOne().HasForeignKey(x => new { x.ReceiptId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkReceiptSourceConfiguration : IEntityTypeConfiguration<MilkReceiptSource>
{
    public void Configure(EntityTypeBuilder<MilkReceiptSource> b)
    {
        b.ToTable("MilkReceiptSources", t => t.HasCheckConstraint("CK_MilkReceiptSources_Allocation",
            "[ReceivedQuantityLitres] > 0 AND [AcceptedQuantityLitres] >= 0 AND [HeldQuantityLitres] >= 0 AND [RejectedQuantityLitres] >= 0 AND [ReceivedQuantityLitres] = [AcceptedQuantityLitres] + [HeldQuantityLitres] + [RejectedQuantityLitres]"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.SourceType).HasMaxLength(32).IsRequired(); b.Property(x => x.DiscrepancyReason).HasMaxLength(500);
        foreach (var p in new[] { b.Property(x => x.ReceivedQuantityLitres), b.Property(x => x.AcceptedQuantityLitres),
                     b.Property(x => x.HeldQuantityLitres), b.Property(x => x.RejectedQuantityLitres) }) ChillingModel.Quantity(p);
        b.HasIndex(x => new { x.TenantId, x.MilkCollectionId });
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkBatchConfiguration : IEntityTypeConfiguration<MilkBatch>
{
    public void Configure(EntityTypeBuilder<MilkBatch> b)
    {
        b.ToTable("MilkBatches", t => t.HasCheckConstraint("CK_MilkBatches_Quantity", "[OriginalQuantityLitres] > 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.BatchNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        ChillingModel.Quantity(b.Property(x => x.OriginalQuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.BatchNumber }).IsUnique().HasDatabaseName("UX_MilkBatches_Tenant_Number");
        b.HasIndex(x => new { x.TenantId, x.CentreId, x.CreatedAtUtc });
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Sources).WithOne().HasForeignKey(x => new { x.BatchId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkBatchSourceConfiguration : IEntityTypeConfiguration<MilkBatchSource>
{
    public void Configure(EntityTypeBuilder<MilkBatchSource> b)
    {
        b.ToTable("MilkBatchSources", t => t.HasCheckConstraint("CK_MilkBatchSources_Quantity", "[OriginalQuantityLitres] > 0"));
        b.HasKey(x => x.Id); b.Property(x => x.SourceType).HasMaxLength(32).IsRequired();
        ChillingModel.Quantity(b.Property(x => x.OriginalQuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.MilkCollectionId });
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkBatchMixingEventConfiguration : IEntityTypeConfiguration<MilkBatchMixingEvent>
{
    public void Configure(EntityTypeBuilder<MilkBatchMixingEvent> b)
    {
        b.ToTable("MilkBatchMixingEvents", t => t.HasCheckConstraint("CK_MilkBatchMixingEvents_Quantity", "[QuantityLitres] > 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.EventNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.MixedBy).HasMaxLength(450).IsRequired(); ChillingModel.Quantity(b.Property(x => x.QuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.EventNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.OutputBatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Inputs).WithOne().HasForeignKey(x => new { x.MixingEventId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkBatchMixingInputConfiguration : IEntityTypeConfiguration<MilkBatchMixingInput>
{
    public void Configure(EntityTypeBuilder<MilkBatchMixingInput> b)
    {
        b.ToTable("MilkBatchMixingInputs", t => t.HasCheckConstraint("CK_MilkBatchMixingInputs_Quantity", "[QuantityLitres] > 0"));
        b.HasKey(x => x.Id); ChillingModel.Quantity(b.Property(x => x.QuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.MixingEventId, x.BatchId }).IsUnique();
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkStockMovementConfiguration : IEntityTypeConfiguration<MilkStockMovement>
{
    public void Configure(EntityTypeBuilder<MilkStockMovement> b)
    {
        b.ToTable("MilkStockMovements", t =>
        {
            t.HasCheckConstraint("CK_MilkStockMovements_OneDirection", "(CAST([QuantityInLitres] AS DECIMAL(18,3)) > 0 AND CAST([QuantityOutLitres] AS DECIMAL(18,3)) = 0) OR (CAST([QuantityOutLitres] AS DECIMAL(18,3)) > 0 AND CAST([QuantityInLitres] AS DECIMAL(18,3)) = 0)");
            t.HasTrigger("TR_MilkStockMovements_Immutable");
            t.UseSqlOutputClause(false);
        });
        b.HasKey(x => x.Id); b.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
        b.Property(x => x.PostedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.AuditReference).HasMaxLength(200);
        ChillingModel.Quantity(b.Property(x => x.QuantityInLitres)); ChillingModel.Quantity(b.Property(x => x.QuantityOutLitres));
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_MilkStockMovements_Idempotency");
        b.HasIndex(x => new { x.TenantId, x.TankId, x.LocationType, x.IsQuarantined, x.BatchId }).HasDatabaseName("IX_MilkStockMovements_TankBalance");
        b.HasIndex(x => new { x.TenantId, x.TransferId, x.LocationType }).HasDatabaseName("IX_MilkStockMovements_TransitBalance");
        b.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceReferenceId, x.SourceLineId, x.MovementType }).IsUnique()
            .HasDatabaseName("UX_MilkStockMovements_Source");
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkTransferConfiguration : IEntityTypeConfiguration<MilkTransfer>
{
    public void Configure(EntityTypeBuilder<MilkTransfer> b)
    {
        b.ToTable("MilkTransfers", t => t.HasCheckConstraint("CK_MilkTransfers_Quantity", "[RequestedQuantityLitres] > 0 AND [DispatchedQuantityLitres] >= 0 AND [ReceivedQuantityLitres] >= 0 AND [DiscrepancyQuantityLitres] >= 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.TransferNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450);
        b.Property(x => x.DispatchedBy).HasMaxLength(450); b.Property(x => x.ReceivedBy).HasMaxLength(450);
        b.Property(x => x.DiscrepancyResolvedBy).HasMaxLength(450); b.Property(x => x.Remarks).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        foreach (var p in new[] { b.Property(x => x.RequestedQuantityLitres), b.Property(x => x.DispatchedQuantityLitres),
                     b.Property(x => x.ReceivedQuantityLitres), b.Property(x => x.DiscrepancyQuantityLitres) }) ChillingModel.Quantity(p);
        b.HasIndex(x => new { x.TenantId, x.TransferNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.Status, x.RequestedAtUtc });
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.SourceCentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.DestinationCentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.SourceTankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.DestinationTankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => new { x.TransferId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkTransferLineConfiguration : IEntityTypeConfiguration<MilkTransferLine>
{
    public void Configure(EntityTypeBuilder<MilkTransferLine> b)
    {
        b.ToTable("MilkTransferLines", t => t.HasCheckConstraint("CK_MilkTransferLines_Quantity", "[DispatchedQuantityLitres] > 0 AND [ReceivedQuantityLitres] >= 0 AND [ReconciledLossQuantityLitres] >= 0 AND [ReceivedQuantityLitres] + [ReconciledLossQuantityLitres] <= [DispatchedQuantityLitres]"));
        b.HasKey(x => x.Id);
        foreach (var p in new[] { b.Property(x => x.DispatchedQuantityLitres), b.Property(x => x.ReceivedQuantityLitres), b.Property(x => x.ReconciledLossQuantityLitres) }) ChillingModel.Quantity(p);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkDispatchConfiguration : IEntityTypeConfiguration<MilkDispatch>
{
    public void Configure(EntityTypeBuilder<MilkDispatch> b)
    {
        b.ToTable("MilkDispatches", t => t.HasCheckConstraint("CK_MilkDispatches_Quantity", "[QuantityLitres] > 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.DispatchNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.DestinationType).HasMaxLength(48).IsRequired(); b.Property(x => x.DestinationReference).HasMaxLength(160);
        b.Property(x => x.VehicleNumber).HasMaxLength(32); b.Property(x => x.DriverName).HasMaxLength(120);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.DispatchedBy).HasMaxLength(450); b.Property(x => x.RowVersion).IsRowVersion();
        ChillingModel.Quantity(b.Property(x => x.QuantityLitres)); b.HasIndex(x => new { x.TenantId, x.DispatchNumber }).IsUnique();
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => new { x.DispatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkDispatchLineConfiguration : IEntityTypeConfiguration<MilkDispatchLine>
{
    public void Configure(EntityTypeBuilder<MilkDispatchLine> b)
    {
        b.ToTable("MilkDispatchLines", t => t.HasCheckConstraint("CK_MilkDispatchLines_Quantity", "[QuantityLitres] > 0"));
        b.HasKey(x => x.Id); ChillingModel.Quantity(b.Property(x => x.QuantityLitres));
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class TankTemperatureReadingConfiguration : IEntityTypeConfiguration<TankTemperatureReading>
{
    public void Configure(EntityTypeBuilder<TankTemperatureReading> b)
    {
        b.ToTable("TankTemperatureReadings", t => t.HasCheckConstraint("CK_TankTemperatureReadings_Range", "[TemperatureCelsius] BETWEEN -100 AND 100"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.TemperatureCelsius).HasPrecision(8, 3); b.Property(x => x.EnteredBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.DeviceId).HasMaxLength(100); b.Property(x => x.Remarks).HasMaxLength(1000); b.Property(x => x.CorrectionReason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.TankId, x.MeasuredAtUtc }); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TankTemperatureReading>().WithMany().HasForeignKey(x => new { x.CorrectsReadingId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        ChillingModel.Tenant(b);
    }
}

public sealed class TankMaintenanceConfiguration : IEntityTypeConfiguration<TankMaintenanceRecord>
{
    public void Configure(EntityTypeBuilder<TankMaintenanceRecord> b)
    {
        b.ToTable("TankMaintenanceRecords"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.RequiredReason).HasMaxLength(500).IsRequired(); b.Property(x => x.StartedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.CompletedBy).HasMaxLength(450); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.TankId }).HasFilter("[Status] IN (1, 3)").IsUnique();
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class TankCleaningConfiguration : IEntityTypeConfiguration<TankCleaningRecord>
{
    public void Configure(EntityTypeBuilder<TankCleaningRecord> b)
    {
        b.ToTable("TankCleaningRecords"); b.HasKey(x => x.Id); b.Property(x => x.OperatorUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.Remarks).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.TankId, x.StartedAtUtc });
        b.HasOne<TankMaintenanceRecord>().WithMany().HasForeignKey(x => new { x.MaintenanceRecordId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        ChillingModel.Tenant(b);
    }
}

public sealed class MilkStockAdjustmentConfiguration : IEntityTypeConfiguration<MilkStockAdjustment>
{
    public void Configure(EntityTypeBuilder<MilkStockAdjustment> b)
    {
        b.ToTable("MilkStockAdjustments", t => t.HasCheckConstraint("CK_MilkStockAdjustments_Quantity", "[QuantityLitres] > 0 AND [ExpectedQuantityLitres] >= 0 AND ([CountedQuantityLitres] IS NULL OR [CountedQuantityLitres] >= 0)"));
        b.HasKey(x => x.Id); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ApprovedBy).HasMaxLength(450); b.Property(x => x.ReviewReason).HasMaxLength(500); b.Property(x => x.RowVersion).IsRowVersion();
        ChillingModel.Quantity(b.Property(x => x.ExpectedQuantityLitres));
        ChillingModel.Quantity(b.Property(x => x.CountedQuantityLitres));
        ChillingModel.Quantity(b.Property(x => x.QuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.Status, x.RequestedAtUtc });
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        ChillingModel.Tenant(b);
    }
}
