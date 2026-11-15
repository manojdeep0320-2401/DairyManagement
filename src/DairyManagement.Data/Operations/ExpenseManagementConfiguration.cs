using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class ExpenseModel
{
    public static void Tenant<T>(EntityTypeBuilder<T> b) where T : class, ITenantOwnedEntity
    {
        b.HasKey("Id"); b.HasAlternateKey("Id", "TenantId");
        b.HasOne<Tenant>().WithMany().HasForeignKey("TenantId").OnDelete(DeleteBehavior.Restrict);
    }
    public static void Money(PropertyBuilder<decimal> property) => property.HasPrecision(18, 2);
    public static void Version(PropertyBuilder<byte[]> property) => property.IsRowVersion();
}

public sealed class TenantExpenseSettingsConfiguration : IEntityTypeConfiguration<TenantExpenseSettings>
{
    public void Configure(EntityTypeBuilder<TenantExpenseSettings> b)
    {
        b.HasKey(x => x.TenantId); b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.ManagerApprovalLimit).HasPrecision(18, 2); b.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        b.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> b)
    {
        ExpenseModel.Tenant(b); b.Property(x => x.CategoryCode).HasMaxLength(32).IsRequired(); b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.CategoryCode }).IsUnique();
        b.HasOne<ExpenseCategory>().WithMany().HasForeignKey(x => new { x.ParentCategoryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseVehicleConfiguration : IEntityTypeConfiguration<ExpenseVehicle>
{
    public void Configure(EntityTypeBuilder<ExpenseVehicle> b)
    {
        ExpenseModel.Tenant(b); b.Property(x => x.VehicleCode).HasMaxLength(32).IsRequired(); b.Property(x => x.RegistrationNumber).HasMaxLength(32).IsRequired();
        b.Property(x => x.Description).HasMaxLength(160); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.VehicleCode }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.RegistrationNumber }).IsUnique();
    }
}

public sealed class DairyExpenseConfiguration : IEntityTypeConfiguration<DairyExpense>
{
    public void Configure(EntityTypeBuilder<DairyExpense> b)
    {
        b.ToTable("DairyExpenses", t => t.HasCheckConstraint("CK_DairyExpenses_Amounts",
            "CAST([AmountBeforeTax] AS DECIMAL(18,2)) > 0 AND CAST([TaxAmount] AS DECIMAL(18,2)) >= 0 AND CAST([TotalAmount] AS DECIMAL(18,2)) = CAST([AmountBeforeTax] AS DECIMAL(18,2)) + CAST([TaxAmount] AS DECIMAL(18,2))"));
        ExpenseModel.Tenant(b); b.Property(x => x.ExpenseNumber).HasMaxLength(32).IsRequired(); b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.SourceType).HasMaxLength(32).IsRequired(); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.UpdatedBy).HasMaxLength(450);
        ExpenseModel.Money(b.Property(x => x.AmountBeforeTax));
        ExpenseModel.Money(b.Property(x => x.TaxAmount)); ExpenseModel.Money(b.Property(x => x.TotalAmount)); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ExpenseNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ExpenseDate, x.Status }); b.HasIndex(x => new { x.TenantId, x.CategoryId, x.ExpenseDate });
        b.HasIndex(x => new { x.TenantId, x.RecurringScheduleId, x.RecurringOccurrenceDate }).IsUnique().HasFilter("[RecurringScheduleId] IS NOT NULL AND [RecurringOccurrenceDate] IS NOT NULL");
        b.HasOne<ExpenseCategory>().WithMany().HasForeignKey(x => new { x.CategoryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventorySupplier>().WithMany().HasForeignKey(x => new { Id = x.VendorId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RecurringExpenseSchedule>().WithMany().HasForeignKey(x => new { Id = x.RecurringScheduleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseAllocationConfiguration : IEntityTypeConfiguration<ExpenseAllocation>
{
    public void Configure(EntityTypeBuilder<ExpenseAllocation> b)
    {
        b.ToTable("ExpenseAllocations", t => t.HasCheckConstraint("CK_ExpenseAllocations_Amount", "CAST([AllocatedAmount] AS DECIMAL(18,2)) > 0"));
        ExpenseModel.Tenant(b); ExpenseModel.Money(b.Property(x => x.AllocatedAmount));
        b.HasIndex(x => new { x.TenantId, x.ExpenseId }); b.HasIndex(x => new { x.TenantId, x.CentreId });
        b.HasOne<DairyExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CollectionRoute>().WithMany().HasForeignKey(x => new { x.RouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ExpenseVehicle>().WithMany().HasForeignKey(x => new { x.VehicleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseApprovalHistoryConfiguration : IEntityTypeConfiguration<ExpenseApprovalHistory>
{
    public void Configure(EntityTypeBuilder<ExpenseApprovalHistory> b)
    {
        ExpenseModel.Tenant(b); b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(24); b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Reason).HasMaxLength(500); b.Property(x => x.PerformedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.ExpenseId, x.PerformedAtUtc });
        b.HasOne<DairyExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseAdjustmentConfiguration : IEntityTypeConfiguration<ExpenseAdjustment>
{
    public void Configure(EntityTypeBuilder<ExpenseAdjustment> b)
    {
        b.ToTable("ExpenseAdjustments", t => t.HasCheckConstraint("CK_ExpenseAdjustments_Amount", "CAST([Amount] AS DECIMAL(18,2)) > 0"));
        ExpenseModel.Tenant(b); b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(450); b.Property(x => x.ReviewReason).HasMaxLength(500); ExpenseModel.Money(b.Property(x => x.Amount)); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ExpenseId, x.Status });
        b.HasOne<DairyExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpensePaymentConfiguration : IEntityTypeConfiguration<ExpensePayment>
{
    public void Configure(EntityTypeBuilder<ExpensePayment> b)
    {
        b.ToTable("ExpensePayments", t => t.HasCheckConstraint("CK_ExpensePayments_Amount", "CAST([Amount] AS DECIMAL(18,2)) > 0"));
        ExpenseModel.Tenant(b); b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20); b.Property(x => x.PaymentReference).HasMaxLength(120);
        b.Property(x => x.RecordedBy).HasMaxLength(450).IsRequired(); ExpenseModel.Money(b.Property(x => x.Amount)); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.ExpenseId, x.PaymentDate });
        b.HasOne<DairyExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpensePaymentReversalConfiguration : IEntityTypeConfiguration<ExpensePaymentReversal>
{
    public void Configure(EntityTypeBuilder<ExpensePaymentReversal> b)
    {
        b.ToTable("ExpensePaymentReversals", t => t.HasCheckConstraint("CK_ExpensePaymentReversals_Amount", "CAST([Amount] AS DECIMAL(18,2)) > 0"));
        ExpenseModel.Tenant(b); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.ReversedBy).HasMaxLength(450).IsRequired();
        ExpenseModel.Money(b.Property(x => x.Amount)); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.PaymentId });
        b.HasOne<ExpensePayment>().WithMany().HasForeignKey(x => new { x.PaymentId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseAttachmentConfiguration : IEntityTypeConfiguration<ExpenseAttachment>
{
    public void Configure(EntityTypeBuilder<ExpenseAttachment> b)
    {
        b.ToTable("ExpenseAttachments", t => t.HasCheckConstraint("CK_ExpenseAttachments_Length", "[LengthBytes] > 0"));
        ExpenseModel.Tenant(b); b.Property(x => x.StorageKey).HasMaxLength(300).IsRequired(); b.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired(); b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.ScanStatus).HasConversion<string>().HasMaxLength(24); b.Property(x => x.UploadedBy).HasMaxLength(450).IsRequired(); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ExpenseId, x.UploadedAtUtc }); b.HasIndex(x => new { x.TenantId, x.StorageKey }).IsUnique();
        b.HasOne<DairyExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseReceiptPolicyConfiguration : IEntityTypeConfiguration<ExpenseReceiptPolicy>
{
    public void Configure(EntityTypeBuilder<ExpenseReceiptPolicy> b)
    {
        b.ToTable("ExpenseReceiptPolicies", t => t.HasCheckConstraint("CK_ExpenseReceiptPolicies_Dates", "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]"));
        ExpenseModel.Tenant(b); b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired(); if (b.Metadata.FindProperty(nameof(ExpenseReceiptPolicy.ReceiptRequiredAtOrAboveAmount)) is not null) b.Property(x => x.ReceiptRequiredAtOrAboveAmount).HasPrecision(18, 2);
        ExpenseModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.CategoryId, x.EffectiveFrom });
        b.HasOne<ExpenseCategory>().WithMany().HasForeignKey(x => new { x.CategoryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringExpenseScheduleConfiguration : IEntityTypeConfiguration<RecurringExpenseSchedule>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseSchedule> b)
    {
        b.ToTable("RecurringExpenseSchedules", t => t.HasCheckConstraint("CK_RecurringExpenseSchedules_Dates", "[EndsOn] IS NULL OR [EndsOn] >= [StartsOn]"));
        ExpenseModel.Tenant(b); b.Property(x => x.Name).HasMaxLength(100).IsRequired(); b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Description).HasMaxLength(1000); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        ExpenseModel.Money(b.Property(x => x.AmountBeforeTaxEstimate)); ExpenseModel.Money(b.Property(x => x.TaxAmountEstimate)); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.IsPaused, x.NextOccurrenceDate });
        b.HasOne<ExpenseCategory>().WithMany().HasForeignKey(x => new { x.CategoryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventorySupplier>().WithMany().HasForeignKey(x => new { Id = x.VendorId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CollectionRoute>().WithMany().HasForeignKey(x => new { x.RouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ExpenseVehicle>().WithMany().HasForeignKey(x => new { x.VehicleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringExpenseOccurrenceConfiguration : IEntityTypeConfiguration<RecurringExpenseOccurrence>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseOccurrence> b)
    {
        ExpenseModel.Tenant(b); b.HasIndex(x => new { x.TenantId, x.ScheduleId, x.OccurrenceDate }).IsUnique();
        b.HasOne<RecurringExpenseSchedule>().WithMany().HasForeignKey(x => new { x.ScheduleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DairyExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseBudgetConfiguration : IEntityTypeConfiguration<ExpenseBudget>
{
    public void Configure(EntityTypeBuilder<ExpenseBudget> b)
    {
        ExpenseModel.Tenant(b); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450); ExpenseModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.Year, x.Month }).IsUnique();
    }
}

public sealed class ExpenseBudgetLineConfiguration : IEntityTypeConfiguration<ExpenseBudgetLine>
{
    public void Configure(EntityTypeBuilder<ExpenseBudgetLine> b)
    {
        b.ToTable("ExpenseBudgetLines", t => t.HasCheckConstraint("CK_ExpenseBudgetLines_Amount", "CAST([BudgetAmount] AS DECIMAL(18,2)) >= 0"));
        ExpenseModel.Tenant(b); ExpenseModel.Money(b.Property(x => x.BudgetAmount)); b.HasIndex(x => new { x.TenantId, x.BudgetId, x.CategoryId, x.CentreId }).IsUnique();
        b.HasOne<ExpenseBudget>().WithMany().HasForeignKey(x => new { x.BudgetId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ExpenseCategory>().WithMany().HasForeignKey(x => new { x.CategoryId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseBudgetRevisionConfiguration : IEntityTypeConfiguration<ExpenseBudgetRevision>
{
    public void Configure(EntityTypeBuilder<ExpenseBudgetRevision> b)
    {
        ExpenseModel.Tenant(b); b.Property(x => x.SnapshotJson).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.BudgetId, x.RevisionNumber }).IsUnique();
        b.HasOne<ExpenseBudget>().WithMany().HasForeignKey(x => new { x.BudgetId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseReportFinalizationConfiguration : IEntityTypeConfiguration<ExpenseReportFinalization>
{
    public void Configure(EntityTypeBuilder<ExpenseReportFinalization> b)
    {
        ExpenseModel.Tenant(b); ExpenseModel.Money(b.Property(x => x.ApprovedExpenseAmount)); ExpenseModel.Money(b.Property(x => x.PaidAmount)); ExpenseModel.Money(b.Property(x => x.PendingApprovalAmount)); b.Property(x => x.EligibleMilkLitres).HasPrecision(18, 3);
        b.Property(x => x.ExpensePerLitre).HasPrecision(18, 4); b.Property(x => x.SourceHash).HasMaxLength(64).IsRequired(); b.Property(x => x.FinalizedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReportSnapshotJson).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.FromDate, x.ToDate, x.CentreId }).IsUnique();
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
}
