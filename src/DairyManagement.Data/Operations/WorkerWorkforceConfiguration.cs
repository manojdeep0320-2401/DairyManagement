using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class WorkforceModel
{
    public static void Tenant<T>(EntityTypeBuilder<T> b) where T : class, ITenantOwnedEntity => ChillingModel.Tenant(b);
    public static void Version(PropertyBuilder<byte[]> p) => p.IsRowVersion();
    public static void Money(PropertyBuilder<decimal> p) => p.HasPrecision(18, 2);
}

public sealed class WorkerConfiguration : IEntityTypeConfiguration<Worker>
{
    public void Configure(EntityTypeBuilder<Worker> b)
    {
        b.ToTable("Workers", t => t.HasCheckConstraint("CK_Workers_Dates", "[LeavingDate] IS NULL OR [LeavingDate] >= [JoiningDate]"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.WorkerCode).HasMaxLength(32).IsRequired(); b.Property(x => x.FullName).HasMaxLength(160).IsRequired();
        b.Property(x => x.MobileNumber).HasMaxLength(32).IsRequired(); b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.WorkerType).HasConversion<string>().HasMaxLength(32); b.Property(x => x.EmploymentStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ApplicationUserId).HasMaxLength(450); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.UpdatedBy).HasMaxLength(450);
        WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.WorkerCode }).IsUnique().HasDatabaseName("UX_Workers_Tenant_Code");
        b.HasIndex(x => new { x.TenantId, x.ApplicationUserId }).IsUnique().HasFilter("[ApplicationUserId] IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.CollectorId }).IsUnique().HasFilter("[CollectorId] IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.EmploymentStatus, x.FullName });
        b.HasOne<Collector>().WithMany().HasForeignKey(x => new { x.CollectorId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => new { Id = x.ApplicationUserId, TenantId = x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantMembershipKey }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.PrimaryCentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerWorksiteAssignmentConfiguration : IEntityTypeConfiguration<WorkerWorksiteAssignment>
{
    public void Configure(EntityTypeBuilder<WorkerWorksiteAssignment> b)
    {
        b.ToTable("WorkerWorksiteAssignments", t => t.HasCheckConstraint("CK_WorkerWorksiteAssignments_Scope",
            "([Kind] = 'Centre' AND [CentreId] IS NOT NULL AND [RouteId] IS NULL) OR ([Kind] = 'Route' AND [RouteId] IS NOT NULL AND [CentreId] IS NULL)"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16); b.Property(x => x.AssignedBy).HasMaxLength(450).IsRequired();
        WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.WorkerId, x.EffectiveFrom, x.EffectiveTo });
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChillingCentre>().WithMany().HasForeignKey(x => new { x.CentreId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CollectionRoute>().WithMany().HasForeignKey(x => new { x.RouteId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        WorkforceModel.Tenant(b);
    }
}

public sealed class WorkShiftConfiguration : IEntityTypeConfiguration<WorkShift>
{
    public void Configure(EntityTypeBuilder<WorkShift> b)
    {
        b.ToTable("WorkShifts"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.ShiftCode).HasMaxLength(24).IsRequired(); b.Property(x => x.ShiftName).HasMaxLength(100).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.ShiftCode }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IsActive, x.StartLocalTime }); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerShiftAssignmentConfiguration : IEntityTypeConfiguration<WorkerShiftAssignment>
{
    public void Configure(EntityTypeBuilder<WorkerShiftAssignment> b)
    {
        b.ToTable("WorkerShiftAssignments", t => t.HasCheckConstraint("CK_WorkerShiftAssignments_Dates", "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.AssignedBy).HasMaxLength(450).IsRequired();
        WorkforceModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.WorkerId, x.EffectiveFrom, x.EffectiveTo });
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkShift>().WithMany().HasForeignKey(x => new { x.ShiftId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerShiftOccurrenceConfiguration : IEntityTypeConfiguration<WorkerShiftOccurrence>
{
    public void Configure(EntityTypeBuilder<WorkerShiftOccurrence> b)
    {
        b.ToTable("WorkerShiftOccurrences", t => t.HasCheckConstraint("CK_WorkerShiftOccurrences_Window", "[EndsAtUtc] > [StartsAtUtc]"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.WorkerId, x.TenantId });
        b.HasIndex(x => new { x.TenantId, x.WorkerId, x.ShiftAssignmentId, x.BusinessDate }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.BusinessDate, x.StartsAtUtc });
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkerShiftAssignment>().WithMany().HasForeignKey(x => new { x.ShiftAssignmentId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class TenantWorkforceSettingsConfiguration : IEntityTypeConfiguration<TenantWorkforceSettings>
{
    public void Configure(EntityTypeBuilder<TenantWorkforceSettings> b)
    {
        b.ToTable("TenantWorkforceSettings", t => t.HasCheckConstraint("CK_TenantWorkforceSettings_Ranges",
            "[MaximumGpsAccuracyMeters] > 0 AND [MaximumGpsAgeMinutes] > 0 AND [AbsenceCutoffAfterShiftEndMinutes] >= 0 AND [GpsRetentionDays] > 0 AND [HalfDayMinimumWorkedRatio] > 0 AND [HalfDayMinimumWorkedRatio] <= 1 AND [OvertimeHourlyRateMultiplier] >= 0 AND [OvertimeRoundingMinutes] > 0"));
        b.HasKey(x => x.TenantId); b.Property(x => x.GpsPolicy).HasConversion<string>().HasMaxLength(32); b.Property(x => x.MaximumGpsAccuracyMeters).HasPrecision(8, 2);
        b.Property(x => x.WorksiteGeofenceRadiusMeters).HasPrecision(8, 2); b.Property(x => x.HalfDayMinimumWorkedRatio).HasPrecision(5, 3);
        b.Property(x => x.OvertimeHourlyRateMultiplier).HasPrecision(5, 2); b.Property(x => x.UpdatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.WorkingDaysMask).HasMaxLength(7).IsRequired();
        WorkforceModel.Version(b.Property(x => x.RowVersion)); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerAttendanceConfiguration : IEntityTypeConfiguration<WorkerAttendance>
{
    public void Configure(EntityTypeBuilder<WorkerAttendance> b)
    {
        b.ToTable("WorkerAttendances", t => t.HasCheckConstraint("CK_WorkerAttendances_Window",
            "[CheckOutAtUtc] IS NULL OR [CheckInAtUtc] IS NULL OR [CheckOutAtUtc] >= [CheckInAtUtc]"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.CheckInMethod).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CheckOutMethod).HasConversion<string>().HasMaxLength(16); b.Property(x => x.Remarks).HasMaxLength(500); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        WorkforceModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.ShiftOccurrenceId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.WorkerId, x.CreatedAtUtc });
        b.HasOne<WorkerShiftOccurrence>().WithMany().HasForeignKey(x => new { x.ShiftOccurrenceId, x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.WorkerId, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerAttendanceEventConfiguration : IEntityTypeConfiguration<WorkerAttendanceEvent>
{
    public void Configure(EntityTypeBuilder<WorkerAttendanceEvent> b)
    {
        b.ToTable("WorkerAttendanceEvents", t => t.HasCheckConstraint("CK_WorkerAttendanceEvents_Gps",
            "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND CAST([Latitude] AS REAL) BETWEEN -90 AND 90 AND CAST([Longitude] AS REAL) BETWEEN -180 AND 180)"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.EventType).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Method).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.LocationPermissionStatus).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6); b.Property(x => x.AccuracyMeters).HasPrecision(8, 2);
        b.Property(x => x.DeviceId).HasMaxLength(100); b.Property(x => x.Remarks).HasMaxLength(500); b.Property(x => x.PerformedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.AttendanceId, x.ReceivedAtUtc });
        b.HasOne<WorkerAttendance>().WithMany().HasForeignKey(x => new { x.AttendanceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerAttendanceLocationScrubAuditConfiguration : IEntityTypeConfiguration<WorkerAttendanceLocationScrubAudit>
{
    public void Configure(EntityTypeBuilder<WorkerAttendanceLocationScrubAudit> b)
    {
        b.ToTable("WorkerAttendanceLocationScrubAudits", t => t.HasCheckConstraint("CK_WorkerAttendanceLocationScrubAudits_RetentionDays", "[RetentionDays] > 0"));
        b.HasKey(x => x.Id); b.Property(x => x.ScrubbedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.AttendanceEventId }).IsUnique();
        b.HasOne<WorkerAttendanceEvent>().WithMany().HasForeignKey(x => new { x.AttendanceEventId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerAttendanceCorrectionConfiguration : IEntityTypeConfiguration<WorkerAttendanceCorrectionRequest>
{
    public void Configure(EntityTypeBuilder<WorkerAttendanceCorrectionRequest> b)
    {
        b.ToTable("WorkerAttendanceCorrectionRequests"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.OriginalSnapshotJson).IsRequired(); b.Property(x => x.ProposedSnapshotJson).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(450); b.Property(x => x.ReviewReason).HasMaxLength(500); b.Property(x => x.ExpectedAttendanceRowVersion).HasMaxLength(8);
        WorkforceModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.AttendanceId, x.Status });
        b.HasOne<WorkerAttendance>().WithMany().HasForeignKey(x => new { x.AttendanceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerLeaveConfiguration : IEntityTypeConfiguration<WorkerLeaveType>
{
    public void Configure(EntityTypeBuilder<WorkerLeaveType> b)
    {
        b.ToTable("WorkerLeaveTypes"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Code).HasMaxLength(24).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired(); b.Property(x => x.AnnualEntitlementDays).HasPrecision(8, 2); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique(); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerLeaveRequestConfiguration : IEntityTypeConfiguration<WorkerLeaveRequest>
{
    public void Configure(EntityTypeBuilder<WorkerLeaveRequest> b)
    {
        b.ToTable("WorkerLeaveRequests", t => t.HasCheckConstraint("CK_WorkerLeaveRequests_Dates", "[EndDate] >= [StartDate] AND [RequestedDays] > 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Duration).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.RequestedDays).HasPrecision(8, 2);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(450); b.Property(x => x.ReviewReason).HasMaxLength(500); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.WorkerId, x.StartDate, x.EndDate, x.Status });
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkerLeaveType>().WithMany().HasForeignKey(x => new { x.LeaveTypeId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerLeaveBalanceEntryConfiguration : IEntityTypeConfiguration<WorkerLeaveBalanceEntry>
{
    public void Configure(EntityTypeBuilder<WorkerLeaveBalanceEntry> b)
    {
        b.ToTable("WorkerLeaveBalanceEntries", t => t.HasCheckConstraint("CK_WorkerLeaveBalanceEntries_Days", "[DaysDelta] <> 0")); b.HasKey(x => x.Id);
        b.Property(x => x.DaysDelta).HasPrecision(8, 2); b.Property(x => x.SourceType).HasMaxLength(40).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.PostedBy).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.TenantId, x.WorkerId, x.LeaveTypeId, x.BusinessDate });
        b.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceId }).IsUnique();
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkerLeaveType>().WithMany().HasForeignKey(x => new { x.LeaveTypeId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerHolidayConfiguration : IEntityTypeConfiguration<WorkerHoliday>
{
    public void Configure(EntityTypeBuilder<WorkerHoliday> b)
    {
        b.ToTable("WorkerHolidays"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.CentreScopeJson).HasMaxLength(4000); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.BusinessDate }); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerOvertimeConfiguration : IEntityTypeConfiguration<WorkerOvertimeRequest>
{
    public void Configure(EntityTypeBuilder<WorkerOvertimeRequest> b)
    {
        b.ToTable("WorkerOvertimeRequests"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ReviewedBy).HasMaxLength(450); b.Property(x => x.ReviewReason).HasMaxLength(500);
        WorkforceModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.AttendanceId }).IsUnique();
        b.HasOne<WorkerAttendance>().WithMany().HasForeignKey(x => new { x.AttendanceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerIncentiveConfiguration : IEntityTypeConfiguration<WorkerIncentiveRule>
{
    public void Configure(EntityTypeBuilder<WorkerIncentiveRule> b)
    {
        b.ToTable("WorkerIncentiveRules", t => t.HasCheckConstraint("CK_WorkerIncentiveRules_Range", "[RatePerAcceptedLitre] >= 0 AND ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom])"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.RuleCode).HasMaxLength(24).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RatePerAcceptedLitre).HasPrecision(18, 4); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450);
        WorkforceModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.RuleCode, x.EffectiveFrom }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Status, x.EffectiveFrom, x.EffectiveTo }); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerIncentiveCalculationConfiguration : IEntityTypeConfiguration<WorkerIncentiveCalculation>
{
    public void Configure(EntityTypeBuilder<WorkerIncentiveCalculation> b)
    {
        b.ToTable("WorkerIncentiveCalculations", t => t.HasCheckConstraint("CK_WorkerIncentiveCalculations_Period", "[PeriodEnd] >= [PeriodStart] AND [AcceptedLitres] >= 0 AND [Amount] >= 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.AcceptedLitres).HasPrecision(18, 3); b.Property(x => x.Amount).HasPrecision(18, 2); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ApprovedBy).HasMaxLength(450); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.WorkerId, x.PeriodStart, x.PeriodEnd, x.RuleId }).IsUnique();
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkerIncentiveRule>().WithMany().HasForeignKey(x => new { x.RuleId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerIncentiveCalculationLineConfiguration : IEntityTypeConfiguration<WorkerIncentiveCalculationLine>
{
    public void Configure(EntityTypeBuilder<WorkerIncentiveCalculationLine> b)
    {
        b.ToTable("WorkerIncentiveCalculationLines", t => t.HasCheckConstraint("CK_WorkerIncentiveCalculationLines_Amounts", "[EligibleLitres] > 0 AND [RatePerLitre] >= 0 AND [Amount] >= 0"));
        b.HasKey(x => x.Id); b.Property(x => x.EligibleLitres).HasPrecision(18, 3); b.Property(x => x.RatePerLitre).HasPrecision(18, 4);
        b.Property(x => x.Amount).HasPrecision(18, 2); b.Property(x => x.SnapshotJson).IsRequired(); b.HasIndex(x => new { x.TenantId, x.MilkCollectionId }).IsUnique();
        b.HasOne<WorkerIncentiveCalculation>().WithMany().HasForeignKey(x => new { x.CalculationId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerCollectionIncentiveExclusionConfiguration : IEntityTypeConfiguration<WorkerCollectionIncentiveExclusion>
{
    public void Configure(EntityTypeBuilder<WorkerCollectionIncentiveExclusion> b)
    {
        b.ToTable("WorkerCollectionIncentiveExclusions"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ReviewedBy).HasMaxLength(450);
        b.Property(x => x.ReviewReason).HasMaxLength(500); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.MilkCollectionId }).IsUnique();
        b.HasOne<MilkCollection>().WithMany().HasForeignKey(x => new { x.MilkCollectionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerIncentiveAdjustmentConfiguration : IEntityTypeConfiguration<WorkerIncentiveAdjustment>
{
    public void Configure(EntityTypeBuilder<WorkerIncentiveAdjustment> b)
    {
        b.ToTable("WorkerIncentiveAdjustments"); b.HasKey(x => x.Id); b.Property(x => x.AmountDelta).HasPrecision(18, 2);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasOne<WorkerIncentiveCalculation>().WithMany().HasForeignKey(x => new { x.CalculationId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerCompensationConfiguration : IEntityTypeConfiguration<WorkerCompensationRateHistory>
{
    public void Configure(EntityTypeBuilder<WorkerCompensationRateHistory> b)
    {
        b.ToTable("WorkerCompensationRateHistory", t => t.HasCheckConstraint("CK_WorkerCompensationRates_Range", "[RateAmount] > 0 AND ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom])"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Type).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RateAmount).HasPrecision(18, 2); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.ChangeReason).HasMaxLength(500).IsRequired();
        b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.TenantId, x.WorkerId, x.EffectiveFrom }).IsUnique();
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerPayrollConfiguration : IEntityTypeConfiguration<WorkerPayrollPeriod>
{
    public void Configure(EntityTypeBuilder<WorkerPayrollPeriod> b)
    {
        b.ToTable("WorkerPayrollPeriods", t => t.HasCheckConstraint("CK_WorkerPayrollPeriods_Period", "[Month] BETWEEN 1 AND 12 AND [Year] BETWEEN 2000 AND 9999 AND [PeriodEnd] >= [PeriodStart] AND [TotalNet] >= 0 AND [TotalPaid] >= 0 AND [TotalPaid] <= [TotalNet]"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.TotalGross).HasPrecision(18, 2); b.Property(x => x.TotalDeductions).HasPrecision(18, 2); b.Property(x => x.TotalNet).HasPrecision(18, 2); b.Property(x => x.TotalPaid).HasPrecision(18, 2);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.Year, x.Month }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerPayrollLineConfiguration : IEntityTypeConfiguration<WorkerPayrollLine>
{
    public void Configure(EntityTypeBuilder<WorkerPayrollLine> b)
    {
        b.ToTable("WorkerPayrollLines", t => t.HasCheckConstraint("CK_WorkerPayrollLines_Amounts", "[BaseRate] > 0 AND [PayableDays] >= 0 AND [GrossAmount] >= 0 AND [Deductions] >= 0 AND [NetAmount] >= 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.CompensationType).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.BaseRate).HasPrecision(18, 2); foreach (var prop in new[] { nameof(WorkerPayrollLine.ScheduledDays), nameof(WorkerPayrollLine.PayableDays), nameof(WorkerPayrollLine.PaidLeaveDays), nameof(WorkerPayrollLine.UnpaidLeaveDays) }) b.Property<decimal>(prop).HasPrecision(8, 2);
        foreach (var prop in new[] { nameof(WorkerPayrollLine.OvertimeAmount), nameof(WorkerPayrollLine.IncentiveAmount), nameof(WorkerPayrollLine.Allowances), nameof(WorkerPayrollLine.Deductions), nameof(WorkerPayrollLine.GrossAmount), nameof(WorkerPayrollLine.NetAmount) }) b.Property<decimal>(prop).HasPrecision(18, 2);
        b.Property(x => x.CalculationSnapshotJson).IsRequired(); b.HasIndex(x => new { x.TenantId, x.PayrollPeriodId, x.WorkerId }).IsUnique();
        b.HasOne<WorkerPayrollPeriod>().WithMany().HasForeignKey(x => new { x.PayrollPeriodId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkerCompensationRateHistory>().WithMany().HasForeignKey(x => new { x.CompensationRateId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerPayrollAdjustmentConfiguration : IEntityTypeConfiguration<WorkerPayrollAdjustment>
{
    public void Configure(EntityTypeBuilder<WorkerPayrollAdjustment> b)
    {
        b.ToTable("WorkerPayrollAdjustments"); b.HasKey(x => x.Id); b.Property(x => x.AmountDelta).HasPrecision(18, 2); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ApprovedBy).HasMaxLength(450); WorkforceModel.Version(b.Property(x => x.RowVersion));
        b.HasOne<WorkerPayrollPeriod>().WithMany().HasForeignKey(x => new { x.PayrollPeriodId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerPayrollApprovalConfiguration : IEntityTypeConfiguration<WorkerPayrollApproval>
{
    public void Configure(EntityTypeBuilder<WorkerPayrollApproval> b)
    {
        b.ToTable("WorkerPayrollApprovals"); b.HasKey(x => x.Id);
        b.Property(x => x.ApprovedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.SnapshotHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.PayrollPeriodId }).IsUnique();
        b.HasOne<WorkerPayrollPeriod>().WithMany().HasForeignKey(x => new { x.PayrollPeriodId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        WorkforceModel.Tenant(b);
    }
}

public sealed class WorkerPayrollPaymentConfiguration : IEntityTypeConfiguration<WorkerPayrollPayment>
{
    public void Configure(EntityTypeBuilder<WorkerPayrollPayment> b)
    {
        b.ToTable("WorkerPayrollPayments", t => t.HasCheckConstraint("CK_WorkerPayrollPayments_Amount", "[Amount] > 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(24); b.Property(x => x.PaymentReference).HasMaxLength(120);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.RecordedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ReversalReason).HasMaxLength(500);
        WorkforceModel.Version(b.Property(x => x.RowVersion)); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.PayrollPeriodId, x.WorkerId, x.Status });
        b.HasOne<WorkerPayrollPeriod>().WithMany().HasForeignKey(x => new { x.PayrollPeriodId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Worker>().WithMany().HasForeignKey(x => new { x.WorkerId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); WorkforceModel.Tenant(b);
    }
}
