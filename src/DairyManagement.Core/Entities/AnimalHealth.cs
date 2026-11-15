namespace DairyManagement.Core.Entities;

public enum AnimalSpecies { Cow = 1, Buffalo = 2 }
public enum AnimalSex { Female = 1, Male = 2, Unknown = 3 }
public enum AnimalStatus { Active = 1, Sold = 2, Transferred = 3, Deceased = 4, Inactive = 5 }
public enum AnimalOwnershipChangeType { Registered = 1, Purchased = 2, Transfer = 3, Sold = 4, Returned = 5, Deceased = 6, Deactivated = 7, Reactivated = 8 }
public enum AnimalIdentificationType { EarTag = 1, OfficialId = 2, Microchip = 3, Other = 4 }
public enum VeterinaryCredentialStatus { Pending = 1, Verified = 2, Suspended = 3, Revoked = 4 }
public enum AnimalHealthRecordStatus { Draft = 1, Confirmed = 2, Superseded = 3 }
public enum AnimalCareScheduleType { Vaccination = 1, Deworming = 2, VeterinaryFollowUp = 3, PregnancyCheck = 4, Other = 5 }
public enum AnimalTreatmentStatus { Prescribed = 1, InProgress = 2, Completed = 3, Cancelled = 4 }
public enum MilkWithdrawalStatus { Active = 1, AwaitingReview = 2, Cleared = 3, Rejected = 4 }
public enum MilkWithdrawalReviewType { Extended = 1, SegregationRecorded = 2, Cleared = 3, Rejected = 4, Reopened = 5 }
public enum AnimalMilkSourceStatus { KnownAnimalContributions = 1, FarmerDeclaredNoRestrictedAnimal = 2, MixedUnknown = 3, Segregated = 4, IncompleteAllocation = 5 }
public enum RestrictedMilkReviewStatus { Pending = 1, ClearedByVeterinarian = 2, SegregationApproved = 3, Rejected = 4 }
public enum AnimalMilkProductionSource { Manual = 1, CollectionContribution = 2 }
public enum AnimalBreedingEventType { HeatObserved = 1, NaturalService = 2, ArtificialInsemination = 3, PregnancyCheck = 4, Calving = 5, PregnancyLoss = 6 }
public enum AnimalPregnancyResult { Pregnant = 1, NotPregnant = 2, Inconclusive = 3 }
public enum AnimalCalvingOutcome { Live = 1, Stillborn = 2, Aborted = 3, Other = 4 }
public enum AnimalLactationStatus { Active = 1, Dry = 2, Completed = 3 }
public enum AnimalHealthAlertType { VaccinationDue = 1, VaccinationOverdue = 2, DewormingDue = 3, VeterinaryFollowUp = 4, PregnancyCheck = 5, ExpectedCalving = 6, ActiveTreatment = 7, MilkWithdrawal = 8, WithdrawalReviewDue = 9, DewormingOverdue = 10 }
public enum AnimalHealthAlertStatus { Open = 1, Acknowledged = 2, Resolved = 3 }
public enum AnimalCorrectionTargetType { Animal = 1, HealthRecord = 2, Vaccination = 3, Deworming = 4, Treatment = 5, Breeding = 6, PregnancyCheck = 7, Calving = 8, Lactation = 9, MilkProduction = 10 }
public enum AnimalCorrectionRequestStatus { Submitted = 1, InReview = 2, Accepted = 3, Rejected = 4, Closed = 5 }

public sealed class Animal : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public Guid? BreedId { get; set; }
    public required string AnimalTagNumber { get; set; }
    public required string NormalizedTagNumber { get; set; }
    public AnimalSpecies Species { get; set; }
    public AnimalSex Sex { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public bool IsDateOfBirthEstimated { get; set; }
    public DateOnly? AcquisitionDate { get; set; }
    public AnimalStatus Status { get; set; } = AnimalStatus.Active;
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalBreed : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public AnimalSpecies Species { get; set; }
    public required string BreedName { get; set; }
    public string? Code { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
}

public sealed class AnimalIdentification : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public AnimalIdentificationType Type { get; set; }
    public required string Value { get; set; }
    public required string NormalizedValue { get; set; }
    public string? Issuer { get; set; }
    public bool IsPrimary { get; set; }
    public DateOnly? IssuedOn { get; set; }
    public DateOnly? ExpiresOn { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
}

public sealed class AnimalPhoto : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public required string StorageKey { get; set; }
    public required string ContentType { get; set; }
    public required string Sha256 { get; set; }
    public long LengthBytes { get; set; }
    public required string UploadedBy { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalOwnershipHistory : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid? PreviousFarmerId { get; set; }
    public Guid? NewFarmerId { get; set; }
    public AnimalOwnershipChangeType ChangeType { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public required string Reason { get; set; }
    public required string RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
}

public sealed class VeterinaryProfessional : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ApplicationUserId { get; set; }
    public required string RegistrationNumber { get; set; }
    public required string IssuingAuthority { get; set; }
    public DateOnly? CredentialValidUntil { get; set; }
    public VeterinaryCredentialStatus Status { get; set; } = VeterinaryCredentialStatus.Pending;
    public string? VerifiedBy { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalHealthRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public DateOnly VisitDate { get; set; }
    public string? FarmerReportedSymptoms { get; set; }
    public string? ClinicalObservations { get; set; }
    public string? Diagnosis { get; set; }
    public string? TreatmentPlan { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public AnimalHealthRecordStatus Status { get; set; } = AnimalHealthRecordStatus.Draft;
    public string? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalHealthAmendment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalHealthRecordId { get; set; }
    public required string Reason { get; set; }
    public required string OriginalValuesJson { get; set; }
    public required string ProposedValuesJson { get; set; }
    public required string OriginalRecordVersion { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public bool? Approved { get; set; }
    public string? ReviewNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalHealthAttachment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalHealthRecordId { get; set; }
    public required string StorageKey { get; set; }
    public required string ContentType { get; set; }
    public required string Sha256 { get; set; }
    public long LengthBytes { get; set; }
    public required string UploadedBy { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalCareSchedule : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public AnimalCareScheduleType Type { get; set; }
    public required string CareName { get; set; }
    public DateOnly NextDueDate { get; set; }
    public int ReminderLeadDays { get; set; } = 7;
    public Guid? ApprovedByVeterinarianId { get; set; }
    public bool IsActive { get; set; } = true;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalVaccinationRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid? ScheduleId { get; set; }
    public required string VaccineName { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly AdministeredOn { get; set; }
    public required string DoseAsPrescribed { get; set; }
    public required string AdministeredBy { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid IdempotencyKey { get; set; }
}

public sealed class AnimalDewormingRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid? ScheduleId { get; set; }
    public required string MedicineName { get; set; }
    public required string DoseAsPrescribed { get; set; }
    public DateOnly AdministeredOn { get; set; }
    public required string AdministeredBy { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid IdempotencyKey { get; set; }
}

public sealed class AnimalTreatment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid? HealthRecordId { get; set; }
    public Guid? PrescribedByVeterinarianId { get; set; }
    public required string TreatmentName { get; set; }
    public required string PrescriptionNotes { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public AnimalTreatmentStatus Status { get; set; } = AnimalTreatmentStatus.Prescribed;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalTreatmentMedicine : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TreatmentId { get; set; }
    public Guid? InventoryProductId { get; set; }
    public Guid? InventoryBatchId { get; set; }
    public required string MedicineNameSnapshot { get; set; }
    public required string DoseAsPrescribed { get; set; }
    public string? Route { get; set; }
    public DateOnly? AdministrationDate { get; set; }
    public decimal? InventoryQuantityBaseUnits { get; set; }
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
}

public sealed class AnimalMedicineAdministration : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TreatmentMedicineId { get; set; }
    public DateTimeOffset AdministeredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string AdministeredBy { get; set; }
    public string? Notes { get; set; }
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
}

public sealed class MilkWithdrawalRestriction : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid TreatmentId { get; set; }
    public DateTimeOffset RestrictionStartAtUtc { get; set; }
    public DateTimeOffset RestrictionEndAtUtc { get; set; }
    public required string Reason { get; set; }
    public Guid PrescribedByVeterinarianId { get; set; }
    public MilkWithdrawalStatus Status { get; set; } = MilkWithdrawalStatus.Active;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MilkWithdrawalReview : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RestrictionId { get; set; }
    public MilkWithdrawalReviewType Type { get; set; }
    public DateTimeOffset? PreviousEndAtUtc { get; set; }
    public DateTimeOffset? NewEndAtUtc { get; set; }
    public required string Reason { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public required string ReviewedBy { get; set; }
    public DateTimeOffset ReviewedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class RestrictedMilkDeclaration : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MilkCollectionId { get; set; }
    public AnimalMilkSourceStatus SourceStatus { get; set; }
    public bool AnimalAllocationComplete { get; set; }
    public required string DeclaredBy { get; set; }
    public DateTimeOffset DeclaredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Notes { get; set; }
    public string? PreWithdrawalReviewReasons { get; set; }
    public RestrictedMilkReviewStatus ReviewStatus { get; set; } = RestrictedMilkReviewStatus.Pending;
    public decimal? SegregatedQuantityLitres { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalMilkProductionRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid? MilkCollectionId { get; set; }
    public DateOnly CollectionDate { get; set; }
    public ShiftType ShiftType { get; set; }
    public decimal QuantityLitres { get; set; }
    public decimal? FatPercentage { get; set; }
    public decimal? SNFPercentage { get; set; }
    public AnimalMilkProductionSource Source { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class MilkWithdrawalBatchLink : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RestrictionId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public Guid? MilkBatchId { get; set; }
    public decimal QuantityLitres { get; set; }
    public bool QuantityIsEstimated { get; set; }
    public required string HoldReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalBreedingEvent : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public AnimalBreedingEventType Type { get; set; }
    public DateOnly EventDate { get; set; }
    public string? Details { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public required string RecordedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalInseminationRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public DateOnly ServiceDate { get; set; }
    public bool ArtificialInsemination { get; set; }
    public string? BullOrSemenReference { get; set; }
    public required string TechnicianName { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalPregnancyCheck : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public DateOnly CheckedOn { get; set; }
    public AnimalPregnancyResult Result { get; set; }
    public Guid VeterinaryProfessionalId { get; set; }
    public DateOnly? EstimatedCalvingDate { get; set; }
    public bool IsEstimatedCalvingDate { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalCalvingRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public DateOnly CalvedOn { get; set; }
    public AnimalCalvingOutcome Outcome { get; set; }
    public Guid? CalfAnimalId { get; set; }
    public Guid? VeterinaryProfessionalId { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalLactationRecord : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public int LactationNumber { get; set; }
    public DateOnly CalvingDate { get; set; }
    public DateOnly LactationStartDate { get; set; }
    public DateOnly? DryOffDate { get; set; }
    public AnimalLactationStatus Status { get; set; } = AnimalLactationStatus.Active;
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalHealthAlert : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public Guid AnimalId { get; set; }
    public Guid? SourceRecordId { get; set; }
    public AnimalHealthAlertType Type { get; set; }
    public required string DeduplicationKey { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public DateOnly DueDate { get; set; }
    public AnimalHealthAlertStatus Status { get; set; } = AnimalHealthAlertStatus.Open;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReadAtUtc { get; set; }
}

public sealed class AnimalHealthAlertRead : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalHealthAlertId { get; set; }
    public required string UserId { get; set; }
    public DateTimeOffset ReadAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AnimalHealthNotificationPreference : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string UserId { get; set; }
    public AnimalHealthAlertType AlertType { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Farmer-proposed corrections are requests only; they never mutate the referenced source record.</summary>
public sealed class AnimalRecordCorrectionRequest : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnimalId { get; set; }
    public Guid FarmerId { get; set; }
    public AnimalCorrectionTargetType TargetType { get; set; }
    public Guid? TargetRecordId { get; set; }
    public required string RequestText { get; set; }
    public AnimalCorrectionRequestStatus Status { get; set; } = AnimalCorrectionRequestStatus.Submitted;
    public required string SubmittedBy { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AnimalRecordCorrectionStatusHistory : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public AnimalCorrectionRequestStatus? PreviousStatus { get; set; }
    public AnimalCorrectionRequestStatus NewStatus { get; set; }
    public required string Note { get; set; }
    public required string ChangedBy { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
