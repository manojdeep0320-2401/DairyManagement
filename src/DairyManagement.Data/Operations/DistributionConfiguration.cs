using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class DistributionModel
{
    public static void Tenant<T>(EntityTypeBuilder<T> b) where T : class, ITenantOwnedEntity
        => b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    public static void Key<T>(EntityTypeBuilder<T> b) where T : class, ITenantOwnedEntity
    { b.HasKey("Id"); b.HasAlternateKey("Id", "TenantId"); Tenant(b); }
    public static void Version(PropertyBuilder<byte[]> p) => p.IsRowVersion();
    public static void Quantity(PropertyBuilder<decimal> p) => p.HasPrecision(18, 3);
    public static void Rate(PropertyBuilder<decimal> p) => p.HasPrecision(18, 4);
    public static void Money(PropertyBuilder<decimal> p) => p.HasPrecision(18, 2);
}

public sealed class TenantDistributionSettingsConfiguration : IEntityTypeConfiguration<TenantDistributionSettings>
{
    public void Configure(EntityTypeBuilder<TenantDistributionSettings> b)
    {
        b.HasKey(x => x.TenantId); b.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        b.Property(x => x.UpdatedBy).HasMaxLength(450); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.ToTable(t => t.HasCheckConstraint("CK_TenantDistributionSettings_Retention", "[ReservationExpiryHours] BETWEEN 1 AND 168 AND [ProofRetentionDays] BETWEEN 1 AND 3650"));
        DistributionModel.Tenant(b);
    }
}

public sealed class DistributionCustomerConfiguration : IEntityTypeConfiguration<DistributionCustomer>
{
    public void Configure(EntityTypeBuilder<DistributionCustomer> b)
    {
        b.ToTable("DistributionCustomers", t => t.HasCheckConstraint("CK_DistributionCustomers_Limits", "[CreditLimit] >= 0 AND [PaymentTermsDays] >= 0"));
        DistributionModel.Key(b); b.Property(x => x.CustomerCode).HasMaxLength(32).IsRequired(); b.Property(x => x.CustomerName).HasMaxLength(160).IsRequired();
        b.Property(x => x.CustomerType).HasConversion<string>().HasMaxLength(24); b.Property(x => x.MobileNumber).HasMaxLength(32);
        b.Property(x => x.NormalizedMobileNumber).HasMaxLength(32); b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.BillingAddress).HasMaxLength(800); b.Property(x => x.TaxRegistrationNumber).HasMaxLength(32);
        DistributionModel.Money(b.Property(x => x.CreditLimit)); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.CustomerCode }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IsActive, x.CustomerName });
        b.Property(x => x.CreatedBy).HasMaxLength(450); b.Property(x => x.UpdatedBy).HasMaxLength(450);
    }
}

public sealed class DistributionCustomerAddressConfiguration : IEntityTypeConfiguration<DistributionCustomerAddress>
{
    public void Configure(EntityTypeBuilder<DistributionCustomerAddress> b)
    {
        DistributionModel.Key(b); b.Property(x => x.Label).HasMaxLength(60).IsRequired(); b.Property(x => x.AddressLine).HasMaxLength(800).IsRequired();
        b.Property(x => x.City).HasMaxLength(120); b.Property(x => x.District).HasMaxLength(120); b.Property(x => x.State).HasMaxLength(100); b.Property(x => x.PostalCode).HasMaxLength(16);
        b.Property(x => x.Latitude).HasPrecision(9, 6); b.Property(x => x.Longitude).HasPrecision(9, 6); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.IsDefault });
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkProductConfiguration : IEntityTypeConfiguration<MilkProduct>
{
    public void Configure(EntityTypeBuilder<MilkProduct> b)
    {
        DistributionModel.Key(b); b.Property(x => x.ProductCode).HasMaxLength(32).IsRequired(); b.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        b.Property(x => x.UnitOfMeasure).HasMaxLength(24).IsRequired(); b.Property(x => x.MilkType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ProductCode }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IsActive, x.ProductName });
    }
}

public sealed class CustomerSellingRateConfiguration : IEntityTypeConfiguration<CustomerSellingRate>
{
    public void Configure(EntityTypeBuilder<CustomerSellingRate> b)
    {
        b.ToTable("CustomerSellingRates", t => t.HasCheckConstraint("CK_CustomerSellingRates_Period", "[RatePerLitre] > 0 AND ([EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom])"));
        DistributionModel.Key(b); DistributionModel.Rate(b.Property(x => x.RatePerLitre)); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ApprovalReason).HasMaxLength(500); b.Property(x => x.CreatedBy).HasMaxLength(450); b.Property(x => x.ApprovedBy).HasMaxLength(450);
        DistributionModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.ProductId, x.CustomerId, x.Status, x.EffectiveFrom });
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        b.HasOne<MilkProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SellingRateApprovalHistoryConfiguration : IEntityTypeConfiguration<SellingRateApprovalHistory>
{
    public void Configure(EntityTypeBuilder<SellingRateApprovalHistory> b)
    {
        DistributionModel.Key(b); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); b.Property(x => x.ActorId).HasMaxLength(450).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.CustomerSellingRateId, x.RecordedAtUtc });
        b.HasOne<CustomerSellingRate>().WithMany().HasForeignKey(x => new { x.CustomerSellingRateId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DistributionTaxRuleConfiguration : IEntityTypeConfiguration<DistributionTaxRule>
{
    public void Configure(EntityTypeBuilder<DistributionTaxRule> b)
    {
        b.ToTable("DistributionTaxRules", t => t.HasCheckConstraint("CK_DistributionTaxRules_Period", "([EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom])"));
        DistributionModel.Key(b); b.Property(x => x.TaxCode).HasMaxLength(40).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.Status, x.EffectiveFrom });
        b.HasOne<MilkProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DistributionTaxRuleComponentConfiguration : IEntityTypeConfiguration<DistributionTaxRuleComponent>
{
    public void Configure(EntityTypeBuilder<DistributionTaxRuleComponent> b)
    {
        DistributionModel.Key(b); b.Property(x => x.ComponentCode).HasMaxLength(32).IsRequired(); b.Property(x => x.RatePercent).HasPrecision(6, 3);
        b.HasIndex(x => new { x.TenantId, x.DistributionTaxRuleId, x.ComponentCode }).IsUnique();
        b.HasOne<DistributionTaxRule>().WithMany().HasForeignKey(x => new { x.DistributionTaxRuleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerOrderConfiguration : IEntityTypeConfiguration<CustomerOrder>
{
    public void Configure(EntityTypeBuilder<CustomerOrder> b)
    {
        DistributionModel.Key(b); b.Property(x => x.OrderNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(28);
        b.Property(x => x.CustomerNameSnapshot).HasMaxLength(160).IsRequired(); b.Property(x => x.AddressSnapshot).HasMaxLength(900).IsRequired(); b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ConfirmedBy).HasMaxLength(450); b.Property(x => x.CancellationReason).HasMaxLength(500);
        DistributionModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.OrderNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.DeliveryDate, x.Status });
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionCustomerAddress>().WithMany().HasForeignKey(x => new { x.DeliveryAddressId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerOrderItemConfiguration : IEntityTypeConfiguration<CustomerOrderItem>
{
    public void Configure(EntityTypeBuilder<CustomerOrderItem> b)
    {
        b.ToTable("CustomerOrderItems", t => t.HasCheckConstraint("CK_CustomerOrderItems_Quantities", "[OrderedQuantityLitres] > 0 AND [DispatchedQuantityLitres] >= 0 AND [DeliveredQuantityLitres] >= 0 AND [ReturnedQuantityLitres] >= 0 AND [DeliveredQuantityLitres] + [ReturnedQuantityLitres] <= [DispatchedQuantityLitres] AND [RateSnapshot] >= 0"));
        DistributionModel.Key(b); foreach (var p in new[] { b.Property(x => x.OrderedQuantityLitres), b.Property(x => x.DispatchedQuantityLitres), b.Property(x => x.DeliveredQuantityLitres), b.Property(x => x.ReturnedQuantityLitres) }) DistributionModel.Quantity(p);
        DistributionModel.Rate(b.Property(x => x.RateSnapshot)); b.Property(x => x.ProductNameSnapshot).HasMaxLength(160).IsRequired();
        b.HasOne<CustomerOrder>().WithMany().HasForeignKey(x => new { x.CustomerOrderId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerSellingRate>().WithMany().HasForeignKey(x => new { x.SellingRateId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class RecurringCustomerOrderConfiguration : IEntityTypeConfiguration<RecurringCustomerOrder>
{
    public void Configure(EntityTypeBuilder<RecurringCustomerOrder> b)
    {
        DistributionModel.Key(b); b.Property(x => x.ScheduleCode).HasMaxLength(32).IsRequired(); b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); DistributionModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.ScheduleCode }).IsUnique();
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionCustomerAddress>().WithMany().HasForeignKey(x => new { x.DeliveryAddressId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringCustomerOrderItemConfiguration : IEntityTypeConfiguration<RecurringCustomerOrderItem>
{
    public void Configure(EntityTypeBuilder<RecurringCustomerOrderItem> b)
    {
        DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.QuantityLitres));
        b.HasOne<RecurringCustomerOrder>().WithMany().HasForeignKey(x => new { x.RecurringCustomerOrderId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringOrderGenerationConfiguration : IEntityTypeConfiguration<RecurringOrderGeneration>
{
    public void Configure(EntityTypeBuilder<RecurringOrderGeneration> b)
    {
        DistributionModel.Key(b); b.HasIndex(x => new { x.TenantId, x.RecurringCustomerOrderId, x.BusinessDate }).IsUnique();
        b.HasOne<RecurringCustomerOrder>().WithMany().HasForeignKey(x => new { x.RecurringCustomerOrderId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerOrder>().WithMany().HasForeignKey(x => new { x.CustomerOrderId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryRouteConfiguration : IEntityTypeConfiguration<DeliveryRoute>
{
    public void Configure(EntityTypeBuilder<DeliveryRoute> b)
    {
        DistributionModel.Key(b); b.Property(x => x.RouteCode).HasMaxLength(32).IsRequired(); b.Property(x => x.RouteName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ShiftType).HasConversion<string>().HasMaxLength(16); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.RouteCode }).IsUnique(); b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class DeliveryRouteStopConfiguration : IEntityTypeConfiguration<DeliveryRouteStop>
{
    public void Configure(EntityTypeBuilder<DeliveryRouteStop> b)
    {
        DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.PlannedQuantityLitres)); b.HasIndex(x => new { x.TenantId, x.DeliveryRouteId, x.Sequence }).IsUnique();
        b.HasOne<DeliveryRoute>().WithMany().HasForeignKey(x => new { x.DeliveryRouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionCustomerAddress>().WithMany().HasForeignKey(x => new { x.AddressId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DistributionVehicleProfileConfiguration : IEntityTypeConfiguration<DistributionVehicleProfile>
{
    public void Configure(EntityTypeBuilder<DistributionVehicleProfile> b)
    {
        b.ToTable("DistributionVehicleProfiles", t => t.HasCheckConstraint("CK_DistributionVehicleProfiles_Capacity", "[CapacityLitres] > 0"));
        DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.CapacityLitres)); DistributionModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.ExpenseVehicleId }).IsUnique();
        b.HasOne<ExpenseVehicle>().WithMany().HasForeignKey(x => new { x.ExpenseVehicleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryRouteAssignmentConfiguration : IEntityTypeConfiguration<DeliveryRouteAssignment>
{
    public void Configure(EntityTypeBuilder<DeliveryRouteAssignment> b)
    {
        DistributionModel.Key(b); DistributionModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.DeliveryRouteId, x.BusinessDate, x.IsActive });
        b.HasOne<DeliveryRoute>().WithMany().HasForeignKey(x => new { x.DeliveryRouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.DriverWorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionVehicleProfile>().WithMany().HasForeignKey(x => new { x.VehicleProfileId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DistributionDispatchConfiguration : IEntityTypeConfiguration<DistributionDispatch>
{
    public void Configure(EntityTypeBuilder<DistributionDispatch> b)
    {
        DistributionModel.Key(b); b.Property(x => x.DispatchNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(28);
        b.Property(x => x.CreatedBy).HasMaxLength(450); b.Property(x => x.SubmittedBy).HasMaxLength(450);
        b.Property(x => x.ApprovedBy).HasMaxLength(450); b.Property(x => x.PostedBy).HasMaxLength(450);
        b.Property(x => x.ApprovalReason).HasMaxLength(500); b.Property(x => x.CancelReason).HasMaxLength(500); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.DispatchNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryRoute>().WithMany().HasForeignKey(x => new { x.DeliveryRouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryRouteAssignment>().WithMany().HasForeignKey(x => new { x.RouteAssignmentId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class DistributionDispatchItemConfiguration : IEntityTypeConfiguration<DistributionDispatchItem>
{
    public void Configure(EntityTypeBuilder<DistributionDispatchItem> b)
    {
        b.ToTable("DistributionDispatchItems", t => t.HasCheckConstraint("CK_DistributionDispatchItems_Quantity", "[QuantityLitres] > 0")); DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.QuantityLitres));
        b.HasIndex(x => new { x.TenantId, x.CustomerOrderItemId, x.DistributionDispatchId });
        b.HasOne<DistributionDispatch>().WithMany().HasForeignKey(x => new { x.DistributionDispatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerOrderItem>().WithMany().HasForeignKey(x => new { x.CustomerOrderItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DistributionStockReservationConfiguration : IEntityTypeConfiguration<DistributionStockReservation>
{
    public void Configure(EntityTypeBuilder<DistributionStockReservation> b)
    {
        b.ToTable("DistributionStockReservations", t => t.HasCheckConstraint("CK_DistributionStockReservations_Quantity", "[QuantityLitres] > 0")); DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.QuantityLitres));
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ReleasedBy).HasMaxLength(450); b.Property(x => x.ReleaseReason).HasMaxLength(500); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.TankId, x.BatchId, x.Status, x.ExpiresAtUtc }); b.HasIndex(x => new { x.TenantId, x.DispatchItemId, x.Status });
        b.HasOne<DistributionDispatch>().WithMany().HasForeignKey(x => new { x.DistributionDispatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionDispatchItem>().WithMany().HasForeignKey(x => new { x.DispatchItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryConfirmationConfiguration : IEntityTypeConfiguration<DeliveryConfirmation>
{
    public void Configure(EntityTypeBuilder<DeliveryConfirmation> b)
    {
        b.ToTable("DeliveryConfirmations", t => t.HasCheckConstraint("CK_DeliveryConfirmations_Gps", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)"));
        DistributionModel.Key(b); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.ConfirmedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReceiverName).HasMaxLength(160); b.Property(x => x.ReceiverPhone).HasMaxLength(32); b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.Latitude).HasPrecision(9, 6); b.Property(x => x.Longitude).HasPrecision(9, 6); b.Property(x => x.GpsAccuracyMeters).HasPrecision(9, 2); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.DistributionDispatchId, x.ConfirmedAtUtc });
        b.HasOne<DistributionDispatch>().WithMany().HasForeignKey(x => new { x.DistributionDispatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionCustomerAddress>().WithMany().HasForeignKey(x => new { x.AddressId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryConfirmationItemConfiguration : IEntityTypeConfiguration<DeliveryConfirmationItem>
{
    public void Configure(EntityTypeBuilder<DeliveryConfirmationItem> b)
    {
        b.ToTable("DeliveryConfirmationItems", t => t.HasCheckConstraint("CK_DeliveryConfirmationItems_Quantities", "[DeliveredQuantityLitres] >= 0 AND [ReturnedQuantityLitres] >= 0 AND ([DeliveredQuantityLitres] + [ReturnedQuantityLitres]) > 0"));
        DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.DeliveredQuantityLitres)); DistributionModel.Quantity(b.Property(x => x.ReturnedQuantityLitres)); b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.DeliveryConfirmationId, x.DispatchItemId }).IsUnique();
        b.HasOne<DeliveryConfirmation>().WithMany().HasForeignKey(x => new { x.DeliveryConfirmationId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionDispatchItem>().WithMany().HasForeignKey(x => new { x.DispatchItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryProofConfiguration : IEntityTypeConfiguration<DeliveryProof>
{
    public void Configure(EntityTypeBuilder<DeliveryProof> b)
    {
        DistributionModel.Key(b); b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired(); b.Property(x => x.ContentType).HasMaxLength(100).IsRequired(); b.Property(x => x.Sha256).HasMaxLength(64).IsRequired(); b.Property(x => x.UploadedBy).HasMaxLength(450).IsRequired();
        b.HasOne<DeliveryConfirmation>().WithMany().HasForeignKey(x => new { x.DeliveryConfirmationId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryStatusHistoryConfiguration : IEntityTypeConfiguration<DeliveryStatusHistory>
{
    public void Configure(EntityTypeBuilder<DeliveryStatusHistory> b)
    {
        DistributionModel.Key(b); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.ActorId).HasMaxLength(450).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500);
        b.HasOne<DistributionDispatch>().WithMany().HasForeignKey(x => new { x.DistributionDispatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkReturnConfiguration : IEntityTypeConfiguration<MilkReturn>
{
    public void Configure(EntityTypeBuilder<MilkReturn> b)
    {
        DistributionModel.Key(b); b.Property(x => x.ReturnNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.TemperatureCelsius).HasPrecision(8, 3); b.Property(x => x.ReceivedBy).HasMaxLength(450).IsRequired(); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ReturnNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<DistributionDispatch>().WithMany().HasForeignKey(x => new { x.DistributionDispatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryConfirmation>().WithMany().HasForeignKey(x => new { x.DeliveryConfirmationId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.QuarantineTankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilkReturnItemConfiguration : IEntityTypeConfiguration<MilkReturnItem>
{
    public void Configure(EntityTypeBuilder<MilkReturnItem> b)
    {
        b.ToTable("MilkReturnItems", t => t.HasCheckConstraint("CK_MilkReturnItems_Quantity", "[QuantityLitres] > 0 AND [ReleasedQuantityLitres] >= 0 AND [WastedQuantityLitres] >= 0 AND [ReleasedQuantityLitres] + [WastedQuantityLitres] <= [QuantityLitres]")); DistributionModel.Key(b); DistributionModel.Quantity(b.Property(x => x.QuantityLitres)); DistributionModel.Quantity(b.Property(x => x.ReleasedQuantityLitres)); DistributionModel.Quantity(b.Property(x => x.WastedQuantityLitres));
        b.Property(x => x.QualityStatus).HasConversion<string>().HasMaxLength(20); b.Property(x => x.ApprovedDisposition).HasConversion<string>().HasMaxLength(20); b.Property(x => x.DispositionReason).HasMaxLength(500); b.Property(x => x.DispositionApprovedBy).HasMaxLength(450);
        b.HasOne<MilkReturn>().WithMany().HasForeignKey(x => new { x.MilkReturnId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DistributionDispatchItem>().WithMany().HasForeignKey(x => new { x.DispatchItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReturnQualityInspectionConfiguration : IEntityTypeConfiguration<ReturnQualityInspection>
{
    public void Configure(EntityTypeBuilder<ReturnQualityInspection> b)
    {
        DistributionModel.Key(b); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); b.Property(x => x.TestMethod).HasMaxLength(120); b.Property(x => x.Notes).HasMaxLength(1000); b.Property(x => x.TestedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.DecidedBy).HasMaxLength(450);
        b.Property(x => x.FatPercentage).HasPrecision(6, 3); b.Property(x => x.SNFPercentage).HasPrecision(6, 3); b.Property(x => x.TemperatureCelsius).HasPrecision(8, 3);
        b.Property(x => x.Density).HasPrecision(12, 6); b.Property(x => x.DensityUnit).HasMaxLength(32); b.Property(x => x.Acidity).HasPrecision(12, 6); b.Property(x => x.AcidityUnit).HasMaxLength(32); b.Property(x => x.AcidityMethod).HasMaxLength(100); b.Property(x => x.AssessmentStatus).HasConversion<string>().HasMaxLength(20);
        b.HasOne<MilkReturnItem>().WithMany().HasForeignKey(x => new { x.MilkReturnItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkQualityStandard>().WithMany().HasForeignKey(x => new { x.MilkQualityStandardId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class ReturnQualityInspectionAssayConfiguration : IEntityTypeConfiguration<ReturnQualityInspectionAssay>
{
    public void Configure(EntityTypeBuilder<ReturnQualityInspectionAssay> b)
    {
        DistributionModel.Key(b); b.Property(x => x.TestType).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Result).HasConversion<string>().HasMaxLength(20); b.Property(x => x.Method).HasMaxLength(100); b.Property(x => x.TestedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.ReturnQualityInspectionId, x.TestType }).IsUnique();
        b.HasOne<ReturnQualityInspection>().WithMany().HasForeignKey(x => new { x.ReturnQualityInspectionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DistributionWastageConfiguration : IEntityTypeConfiguration<DistributionWastage>
{
    public void Configure(EntityTypeBuilder<DistributionWastage> b)
    {
        b.ToTable("DistributionWastages", t => t.HasCheckConstraint("CK_DistributionWastages_Source", "([MilkReturnItemId] IS NULL AND [DispatchItemId] IS NOT NULL) OR ([MilkReturnItemId] IS NOT NULL AND [DispatchItemId] IS NULL)"));
        DistributionModel.Key(b); b.Property(x => x.WastageNumber).HasMaxLength(40).IsRequired(); DistributionModel.Quantity(b.Property(x => x.QuantityLitres)); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RequestedBy).HasMaxLength(450); b.Property(x => x.ApprovedBy).HasMaxLength(450);
        b.Property(x => x.ReviewReason).HasMaxLength(500); DistributionModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.WastageNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<MilkReturnItem>().WithMany().HasForeignKey(x => new { x.MilkReturnItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        b.HasOne<DistributionDispatchItem>().WithMany().HasForeignKey(x => new { x.DispatchItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        b.HasOne<MilkBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkStorageTank>().WithMany().HasForeignKey(x => new { x.TankId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerInvoiceConfiguration : IEntityTypeConfiguration<CustomerInvoice>
{
    public void Configure(EntityTypeBuilder<CustomerInvoice> b)
    {
        b.ToTable("CustomerInvoices", t => t.HasCheckConstraint("CK_CustomerInvoices_Amounts", "[Subtotal] >= 0 AND [DiscountAmount] >= 0 AND [TaxAmount] >= 0 AND [TotalAmount] >= 0 AND [PaidAmount] >= 0 AND [PaidAmount] <= [TotalAmount]"));
        DistributionModel.Key(b); b.Property(x => x.InvoiceNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.CustomerNameSnapshot).HasMaxLength(160).IsRequired(); b.Property(x => x.CustomerTaxRegistrationSnapshot).HasMaxLength(32); b.Property(x => x.BillingAddressSnapshot).HasMaxLength(900).IsRequired();
        foreach (var p in new[] { b.Property(x => x.Subtotal), b.Property(x => x.DiscountAmount), b.Property(x => x.TaxAmount), b.Property(x => x.TotalAmount), b.Property(x => x.PaidAmount) }) DistributionModel.Money(p);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); DistributionModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.CustomerId, x.DueDate, x.Status });
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerInvoiceItemConfiguration : IEntityTypeConfiguration<CustomerInvoiceItem>
{
    public void Configure(EntityTypeBuilder<CustomerInvoiceItem> b)
    {
        b.ToTable("CustomerInvoiceItems", t => t.HasCheckConstraint("CK_CustomerInvoiceItems_Amounts", "[QuantityLitres] > 0 AND [UnitRate] >= 0 AND [DiscountAmount] >= 0 AND [TaxAmount] >= 0 AND [LineTotal] >= 0")); DistributionModel.Key(b);
        b.Property(x => x.ProductNameSnapshot).HasMaxLength(160).IsRequired(); DistributionModel.Quantity(b.Property(x => x.QuantityLitres)); DistributionModel.Rate(b.Property(x => x.UnitRate)); DistributionModel.Money(b.Property(x => x.DiscountAmount)); b.Property(x => x.TaxCodeSnapshot).HasMaxLength(40).IsRequired(); b.Property(x => x.TaxRatePercentSnapshot).HasPrecision(6, 3); DistributionModel.Money(b.Property(x => x.TaxAmount)); DistributionModel.Money(b.Property(x => x.LineTotal));
        b.HasIndex(x => new { x.TenantId, x.DeliveryConfirmationItemId }).IsUnique();
        b.HasOne<CustomerInvoice>().WithMany().HasForeignKey(x => new { x.CustomerInvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkProduct>().WithMany().HasForeignKey(x => new { x.ProductId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryConfirmationItem>().WithMany().HasForeignKey(x => new { x.DeliveryConfirmationItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerInvoiceItemTaxComponentConfiguration : IEntityTypeConfiguration<CustomerInvoiceItemTaxComponent>
{
    public void Configure(EntityTypeBuilder<CustomerInvoiceItemTaxComponent> b)
    {
        DistributionModel.Key(b); b.Property(x => x.ComponentCodeSnapshot).HasMaxLength(32).IsRequired(); b.Property(x => x.RatePercentSnapshot).HasPrecision(6, 3); DistributionModel.Money(b.Property(x => x.Amount));
        b.HasIndex(x => new { x.TenantId, x.CustomerInvoiceItemId, x.ComponentCodeSnapshot }).IsUnique();
        b.HasOne<CustomerInvoiceItem>().WithMany().HasForeignKey(x => new { x.CustomerInvoiceItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerCreditNoteConfiguration : IEntityTypeConfiguration<CustomerCreditNote>
{
    public void Configure(EntityTypeBuilder<CustomerCreditNote> b)
    {
        DistributionModel.Key(b); b.Property(x => x.CreditNoteNumber).HasMaxLength(40).IsRequired(); DistributionModel.Money(b.Property(x => x.Amount)); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.CreditNoteNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<CustomerInvoice>().WithMany().HasForeignKey(x => new { x.CustomerInvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
{
    public void Configure(EntityTypeBuilder<CustomerPayment> b)
    {
        DistributionModel.Key(b); b.Property(x => x.PaymentNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Method).HasConversion<string>().HasMaxLength(16); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); DistributionModel.Money(b.Property(x => x.Amount)); b.Property(x => x.Reference).HasMaxLength(120); b.Property(x => x.RecordedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ConfirmedBy).HasMaxLength(450);
        b.HasIndex(x => new { x.TenantId, x.PaymentNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerPaymentAllocationConfiguration : IEntityTypeConfiguration<CustomerPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentAllocation> b)
    {
        DistributionModel.Key(b); DistributionModel.Money(b.Property(x => x.Amount)); b.Property(x => x.AllocatedBy).HasMaxLength(450).IsRequired();
        b.HasOne<CustomerPayment>().WithMany().HasForeignKey(x => new { x.CustomerPaymentId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerInvoice>().WithMany().HasForeignKey(x => new { x.CustomerInvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerPaymentReversalConfiguration : IEntityTypeConfiguration<CustomerPaymentReversal>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentReversal> b)
    {
        DistributionModel.Key(b); DistributionModel.Money(b.Property(x => x.Amount)); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasOne<CustomerPayment>().WithMany().HasForeignKey(x => new { x.CustomerPaymentId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerPaymentReversalAllocationConfiguration : IEntityTypeConfiguration<CustomerPaymentReversalAllocation>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentReversalAllocation> b)
    {
        DistributionModel.Key(b); DistributionModel.Money(b.Property(x => x.Amount));
        b.HasOne<CustomerPaymentReversal>().WithMany().HasForeignKey(x => new { x.CustomerPaymentReversalId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerInvoice>().WithMany().HasForeignKey(x => new { x.CustomerInvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerReceivableLedgerConfiguration : IEntityTypeConfiguration<CustomerReceivableLedger>
{
    public void Configure(EntityTypeBuilder<CustomerReceivableLedger> b)
    {
        b.ToTable("CustomerReceivableLedger", t => t.HasCheckConstraint("CK_CustomerReceivableLedger_Direction", "[DebitAmount] >= 0 AND [CreditAmount] >= 0 AND (([DebitAmount] > 0 AND [CreditAmount] = 0) OR ([CreditAmount] > 0 AND [DebitAmount] = 0))"));
        DistributionModel.Key(b); b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24); b.Property(x => x.SourceType).HasMaxLength(40).IsRequired(); DistributionModel.Money(b.Property(x => x.DebitAmount)); DistributionModel.Money(b.Property(x => x.CreditAmount)); b.Property(x => x.PostedBy).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.CustomerId, x.BusinessDate });
        b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerInvoice>().WithMany().HasForeignKey(x => new { x.CustomerInvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class CustomerCreditOverrideConfiguration : IEntityTypeConfiguration<CustomerCreditOverride>
{
    public void Configure(EntityTypeBuilder<CustomerCreditOverride> b)
    {
        DistributionModel.Key(b); foreach (var p in new[] { b.Property(x => x.CreditLimitSnapshot), b.Property(x => x.CurrentExposureSnapshot), b.Property(x => x.RequestedExposureSnapshot) }) DistributionModel.Money(p);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.CustomerOrderId }).IsUnique(); b.HasOne<DistributionCustomer>().WithMany().HasForeignKey(x => new { x.CustomerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerOrder>().WithMany().HasForeignKey(x => new { x.CustomerOrderId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}
