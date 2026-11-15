using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Identity;

/// <summary>EF mapping for Module 17. Composite tenant keys keep animal and farmer references inside a dairy.</summary>
public sealed class AnimalHealthEntityConfiguration
{
    public void Configure(ModelBuilder model)
    {
        Entity<Animal>(model, "Animals");
        Entity<AnimalBreed>(model, "AnimalBreeds");
        Entity<AnimalIdentification>(model, "AnimalIdentifications");
        Entity<AnimalPhoto>(model, "AnimalPhotos");
        Entity<AnimalOwnershipHistory>(model, "AnimalOwnershipHistory");
        Entity<VeterinaryProfessional>(model, "VeterinaryProfessionals");
        Entity<AnimalHealthRecord>(model, "AnimalHealthRecords");
        Entity<AnimalHealthAmendment>(model, "AnimalHealthAmendments");
        Entity<AnimalHealthAttachment>(model, "AnimalHealthAttachments");
        Entity<AnimalCareSchedule>(model, "AnimalCareSchedules");
        Entity<AnimalVaccinationRecord>(model, "AnimalVaccinationRecords");
        Entity<AnimalDewormingRecord>(model, "AnimalDewormingRecords");
        Entity<AnimalTreatment>(model, "AnimalTreatments");
        Entity<AnimalTreatmentMedicine>(model, "AnimalTreatmentMedicines");
        Entity<AnimalMedicineAdministration>(model, "AnimalMedicineAdministrations");
        Entity<MilkWithdrawalRestriction>(model, "MilkWithdrawalRestrictions");
        Entity<MilkWithdrawalReview>(model, "MilkWithdrawalReviews");
        Entity<RestrictedMilkDeclaration>(model, "RestrictedMilkDeclarations");
        Entity<AnimalMilkProductionRecord>(model, "AnimalMilkProductionRecords");
        Entity<MilkWithdrawalBatchLink>(model, "MilkWithdrawalBatchLinks");
        Entity<AnimalBreedingEvent>(model, "AnimalBreedingEvents");
        Entity<AnimalInseminationRecord>(model, "AnimalInseminationRecords");
        Entity<AnimalPregnancyCheck>(model, "AnimalPregnancyChecks");
        Entity<AnimalCalvingRecord>(model, "AnimalCalvingRecords");
        Entity<AnimalLactationRecord>(model, "AnimalLactationRecords");
        Entity<AnimalHealthAlert>(model, "AnimalHealthAlerts");
        Entity<AnimalHealthAlertRead>(model, "AnimalHealthAlertReads");
        Entity<AnimalHealthNotificationPreference>(model, "AnimalHealthNotificationPreferences");
        Entity<AnimalRecordCorrectionRequest>(model, "AnimalRecordCorrectionRequests");
        Entity<AnimalRecordCorrectionStatusHistory>(model, "AnimalRecordCorrectionStatusHistory");

        model.Entity<Animal>(b =>
        {
            b.Property(x => x.AnimalTagNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.NormalizedTagNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.Property(x => x.UpdatedBy).HasMaxLength(450);
            b.HasIndex(x => new { x.TenantId, x.NormalizedTagNumber }).IsUnique().HasFilter("[IsActive] = 1");
            b.HasIndex(x => new { x.TenantId, x.FarmerId, x.Status });
            b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<AnimalBreed>().WithMany().HasForeignKey(x => new { x.BreedId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });
        model.Entity<AnimalBreed>(b =>
        {
            b.Property(x => x.BreedName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Code).HasMaxLength(32);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Species, x.BreedName }).IsUnique();
        });
        model.Entity<AnimalIdentification>(b =>
        {
            b.Property(x => x.Value).HasMaxLength(100).IsRequired();
            b.Property(x => x.NormalizedValue).HasMaxLength(100).IsRequired();
            b.Property(x => x.Issuer).HasMaxLength(160);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Type, x.NormalizedValue }).IsUnique();
            AnimalReference(b);
        });
        model.Entity<AnimalOwnershipHistory>(b =>
        {
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.RecordedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            AnimalReference(b);
        });
        model.Entity<VeterinaryProfessional>(b =>
        {
            b.Property(x => x.ApplicationUserId).HasMaxLength(450).IsRequired();
            b.Property(x => x.RegistrationNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.IssuingAuthority).HasMaxLength(160).IsRequired();
            b.Property(x => x.VerifiedBy).HasMaxLength(450);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ApplicationUserId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.RegistrationNumber }).IsUnique();
        });
        model.Entity<AnimalHealthRecord>(b =>
        {
            b.Property(x => x.FarmerReportedSymptoms).HasMaxLength(2000);
            b.Property(x => x.ClinicalObservations).HasMaxLength(4000);
            b.Property(x => x.Diagnosis).HasMaxLength(2000);
            b.Property(x => x.TreatmentPlan).HasMaxLength(4000);
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.Property(x => x.ConfirmedBy).HasMaxLength(450);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.VisitDate });
            AnimalReference(b);
        });
        model.Entity<AnimalHealthAmendment>(b =>
        {
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.OriginalValuesJson).HasMaxLength(8000).IsRequired();
            b.Property(x => x.ProposedValuesJson).HasMaxLength(8000).IsRequired();
            b.Property(x => x.RequestedBy).HasMaxLength(450).IsRequired();
            b.Property(x => x.ReviewedBy).HasMaxLength(450);
            b.Property(x => x.ReviewNote).HasMaxLength(1000);
            b.Property(x => x.OriginalRecordVersion).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalHealthRecordId, x.RequestedAtUtc });
            b.HasOne<AnimalHealthRecord>().WithMany().HasForeignKey(x => new { x.AnimalHealthRecordId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AnimalHealthAttachment>(b =>
        {
            b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
            b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            b.Property(x => x.UploadedBy).HasMaxLength(450).IsRequired();
            b.HasOne<AnimalHealthRecord>().WithMany().HasForeignKey(x => new { x.AnimalHealthRecordId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AnimalPhoto>(b =>
        {
            b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
            b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            b.Property(x => x.UploadedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.UploadedAtUtc });
            AnimalReference(b);
        });
        model.Entity<AnimalCareSchedule>(b =>
        {
            b.Property(x => x.CareName).HasMaxLength(120).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.Type, x.NextDueDate, x.IsActive });
            AnimalReference(b);
        });
        model.Entity<AnimalVaccinationRecord>(b =>
        {
            b.Property(x => x.VaccineName).HasMaxLength(120).IsRequired();
            b.Property(x => x.BatchNumber).HasMaxLength(80);
            b.Property(x => x.DoseAsPrescribed).HasMaxLength(200).IsRequired();
            b.Property(x => x.AdministeredBy).HasMaxLength(160).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            AnimalReference(b);
        });
        model.Entity<AnimalDewormingRecord>(b =>
        {
            b.Property(x => x.MedicineName).HasMaxLength(120).IsRequired();
            b.Property(x => x.DoseAsPrescribed).HasMaxLength(200).IsRequired();
            b.Property(x => x.AdministeredBy).HasMaxLength(160).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            AnimalReference(b);
        });
        model.Entity<AnimalTreatment>(b =>
        {
            b.Property(x => x.TreatmentName).HasMaxLength(160).IsRequired();
            b.Property(x => x.PrescriptionNotes).HasMaxLength(4000).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.StartDate, x.Status });
            AnimalReference(b);
        });
        model.Entity<AnimalTreatmentMedicine>(b =>
        {
            b.Property(x => x.MedicineNameSnapshot).HasMaxLength(160).IsRequired();
            b.Property(x => x.DoseAsPrescribed).HasMaxLength(200).IsRequired();
            b.Property(x => x.Route).HasMaxLength(80);
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        });
        model.Entity<AnimalMedicineAdministration>(b =>
        {
            b.Property(x => x.AdministeredBy).HasMaxLength(160).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        });
        model.Entity<MilkWithdrawalRestriction>(b =>
        {
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.Status, x.RestrictionStartAtUtc, x.RestrictionEndAtUtc });
            AnimalReference(b);
        });
        model.Entity<MilkWithdrawalReview>(b =>
        {
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.ReviewedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.RestrictionId, x.ReviewedAtUtc });
        });
        model.Entity<RestrictedMilkDeclaration>(b =>
        {
            b.Property(x => x.DeclaredBy).HasMaxLength(450).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.PreWithdrawalReviewReasons).HasMaxLength(2000);
            b.Property(x => x.ReviewedBy).HasMaxLength(450);
            b.Property(x => x.ReviewReason).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.MilkCollectionId }).IsUnique();
        });
        model.Entity<AnimalMilkProductionRecord>(b =>
        {
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.CollectionDate, x.ShiftType });
            AnimalReference(b);
        });
        model.Entity<MilkWithdrawalBatchLink>(b =>
        {
            b.Property(x => x.HoldReason).HasMaxLength(1000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.MilkCollectionId, x.RestrictionId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.MilkBatchId });
        });
        model.Entity<AnimalBreedingEvent>(b =>
        {
            b.Property(x => x.Details).HasMaxLength(2000);
            b.Property(x => x.RecordedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.EventDate });
            AnimalReference(b);
        });
        model.Entity<AnimalInseminationRecord>(b =>
        {
            b.Property(x => x.BullOrSemenReference).HasMaxLength(160);
            b.Property(x => x.TechnicianName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            AnimalReference(b);
        });
        model.Entity<AnimalPregnancyCheck>(b =>
        {
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            AnimalReference(b);
        });
        model.Entity<AnimalCalvingRecord>(b =>
        {
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            AnimalReference(b);
        });
        model.Entity<AnimalLactationRecord>(b =>
        {
            b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalId, x.LactationNumber }).IsUnique();
            AnimalReference(b);
        });
        model.Entity<AnimalHealthAlert>(b =>
        {
            b.Property(x => x.DeduplicationKey).HasMaxLength(200).IsRequired();
            b.Property(x => x.Title).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.DeduplicationKey }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.FarmerId, x.Status, x.DueDate });
            AnimalReference(b);
        });
        model.Entity<AnimalHealthAlertRead>(b =>
        {
            b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AnimalHealthAlertId, x.UserId }).IsUnique();
            b.HasOne<AnimalHealthAlert>().WithMany().HasForeignKey(x => new { x.AnimalHealthAlertId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AnimalHealthNotificationPreference>(b =>
        {
            b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.UserId, x.AlertType }).IsUnique();
        });
        model.Entity<AnimalRecordCorrectionRequest>(b =>
        {
            b.Property(x => x.RequestText).HasMaxLength(2000).IsRequired();
            b.Property(x => x.SubmittedBy).HasMaxLength(450).IsRequired();
            b.Property(x => x.ReviewedBy).HasMaxLength(450);
            b.Property(x => x.ReviewNote).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status, x.SubmittedAtUtc });
            b.HasOne<Animal>().WithMany().HasForeignKey(x => new { x.AnimalId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AnimalRecordCorrectionStatusHistory>(b =>
        {
            b.Property(x => x.Note).HasMaxLength(1000).IsRequired();
            b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.RequestId, x.ChangedAtUtc });
            b.HasOne<AnimalRecordCorrectionRequest>().WithMany().HasForeignKey(x => new { x.RequestId, x.TenantId })
                .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void Entity<TEntity>(ModelBuilder model, string table) where TEntity : class, ITenantOwnedEntity
    {
        var b = model.Entity<TEntity>();
        b.ToTable(table);
        b.HasKey("Id");
        b.HasAlternateKey("Id", "TenantId");
        if (typeof(TEntity).GetProperty("RowVersion")?.PropertyType == typeof(byte[]))
            b.Property<byte[]>("RowVersion").IsRowVersion();
    }

    private static void AnimalReference<TEntity>(EntityTypeBuilder<TEntity> builder)
        where TEntity : class, ITenantOwnedEntity
    {
        builder.HasOne<Animal>().WithMany().HasForeignKey("AnimalId", "TenantId")
            .HasPrincipalKey(nameof(Animal.Id), nameof(Animal.TenantId))
            .OnDelete(DeleteBehavior.Restrict);
    }
}
