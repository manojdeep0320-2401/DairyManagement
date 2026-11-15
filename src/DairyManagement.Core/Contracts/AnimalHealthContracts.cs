using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record AnimalRegistrationRequest(
    Guid FarmerId,
    [Required, StringLength(64, MinimumLength = 1)] string AnimalTagNumber,
    AnimalSpecies Species,
    AnimalSex Sex,
    Guid? BreedId,
    DateOnly? DateOfBirth,
    bool IsDateOfBirthEstimated,
    DateOnly? AcquisitionDate,
    [StringLength(1000)] string? Notes,
    IReadOnlyList<AnimalIdentificationRequest>? Identifications = null);

public sealed record AnimalIdentificationRequest(AnimalIdentificationType Type,
    [Required, StringLength(100)] string Value, string? Issuer, bool IsPrimary);
public sealed record AnimalOwnershipTransferRequest(Guid NewFarmerId, DateOnly EffectiveDate,
    [Required, StringLength(500)] string Reason, Guid IdempotencyKey, string? ExpectedVersion = null);
public sealed record AnimalStatusChangeRequest(AnimalStatus Status, DateOnly EffectiveDate,
    [Required, StringLength(500)] string Reason, Guid IdempotencyKey, string? ExpectedVersion = null);
public sealed record AnimalBreedRequest(AnimalSpecies Species,
    [Required, StringLength(100)] string BreedName, [StringLength(32)] string? Code);
public sealed record VeterinaryProfessionalRequest(
    [Required, StringLength(450)] string ApplicationUserId,
    [Required, StringLength(80)] string RegistrationNumber,
    [Required, StringLength(160)] string IssuingAuthority,
    DateOnly? CredentialValidUntil);
public sealed record VeterinaryCredentialReviewRequest(bool Approve,
    [Required, StringLength(500)] string Reason, string ExpectedVersion);

public sealed record AnimalHealthRecordRequest(Guid AnimalId, DateOnly VisitDate,
    [StringLength(2000)] string? FarmerReportedSymptoms,
    [StringLength(4000)] string? ClinicalObservations,
    [StringLength(2000)] string? Diagnosis,
    [StringLength(4000)] string? TreatmentPlan,
    Guid? VeterinaryProfessionalId, DateOnly? FollowUpDate,
    [StringLength(2000)] string? Notes);
public sealed record AnimalClinicalConfirmationRequest(string ExpectedVersion,
    [Required, StringLength(500)] string ConfirmationNote);
public sealed record AnimalHealthAmendmentRequest(Guid HealthRecordId,
    [Required, StringLength(500)] string Reason,
    [Required, StringLength(8000)] string ProposedValuesJson);
public sealed record AnimalHealthAmendmentValues(DateOnly VisitDate, string? FarmerReportedSymptoms,
    string? ClinicalObservations, string? Diagnosis, string? TreatmentPlan, DateOnly? FollowUpDate, string? Notes);
public sealed record AnimalHealthAmendmentReviewRequest(bool Approve,
    [Required, StringLength(1000)] string Reason, string ExpectedVersion);
public sealed record AnimalHealthAmendmentDetails(Guid Id, Guid HealthRecordId, Guid AnimalId,
    string AnimalTagNumber, string Reason, string OriginalValuesJson, string ProposedValuesJson,
    string RequestedBy, DateTimeOffset RequestedAtUtc, bool? Approved, string? ReviewNote,
    string RowVersion, string OriginalRecordVersion);

public sealed record AnimalCareScheduleRequest(Guid AnimalId, AnimalCareScheduleType Type,
    [Required, StringLength(120)] string CareName, DateOnly NextDueDate,
    [Range(0, 365)] int ReminderLeadDays, Guid? ApprovedByVeterinarianId);
public sealed record AnimalVaccinationRequest(Guid AnimalId, Guid? ScheduleId,
    [Required, StringLength(120)] string VaccineName, [StringLength(80)] string? BatchNumber,
    DateOnly AdministeredOn, [Required, StringLength(200)] string DoseAsPrescribed,
    [Required, StringLength(160)] string AdministeredBy, Guid? VeterinaryProfessionalId,
    DateOnly? NextDueDate, [StringLength(1000)] string? Notes, Guid IdempotencyKey);
public sealed record AnimalDewormingRequest(Guid AnimalId, Guid? ScheduleId,
    [Required, StringLength(120)] string MedicineName, [Required, StringLength(200)] string DoseAsPrescribed,
    DateOnly AdministeredOn, [Required, StringLength(160)] string AdministeredBy,
    Guid? VeterinaryProfessionalId, DateOnly? NextDueDate, [StringLength(1000)] string? Notes, Guid IdempotencyKey);

public sealed record AnimalTreatmentRequest(Guid AnimalId, Guid? HealthRecordId,
    Guid PrescribedByVeterinarianId, [Required, StringLength(160)] string TreatmentName,
    [Required, StringLength(4000)] string PrescriptionNotes, DateOnly StartDate,
    DateOnly? EndDate, DateOnly? FollowUpDate,
    IReadOnlyList<AnimalTreatmentMedicineRequest> Medicines);
public sealed record AnimalTreatmentMedicineRequest(Guid? InventoryProductId, Guid? InventoryBatchId,
    [Required, StringLength(160)] string MedicineName, [Required, StringLength(200)] string DoseAsPrescribed,
    [StringLength(80)] string? Route, decimal? InventoryQuantityBaseUnits);
public sealed record AnimalMedicineAdministrationRequest(Guid TreatmentMedicineId,
    DateTimeOffset AdministeredAtUtc, [Required, StringLength(160)] string AdministeredBy,
    [StringLength(1000)] string? Notes, Guid IdempotencyKey);

public sealed record MilkWithdrawalRequest(Guid AnimalId, Guid TreatmentId,
    DateTimeOffset RestrictionStartAtUtc, DateTimeOffset RestrictionEndAtUtc,
    [Required, StringLength(1000)] string Reason, Guid PrescribedByVeterinarianId);
public sealed record MilkWithdrawalReviewRequest(MilkWithdrawalReviewType Type,
    DateTimeOffset? NewEndAtUtc, [Required, StringLength(1000)] string Reason,
    string ExpectedVersion, Guid VeterinaryProfessionalId);
public sealed record RestrictedMilkCollectionReviewRequest(RestrictedMilkReviewStatus Status,
    decimal? SegregatedQuantityLitres, [Required, StringLength(1000)] string Reason,
    string ExpectedVersion, Guid VeterinaryProfessionalId);

public sealed record AnimalBreedingEventRequest(Guid AnimalId, AnimalBreedingEventType Type,
    DateOnly EventDate, [StringLength(2000)] string? Details, Guid? VeterinaryProfessionalId);
public sealed record AnimalInseminationRequest(Guid AnimalId, DateOnly ServiceDate,
    bool ArtificialInsemination, [StringLength(160)] string? BullOrSemenReference,
    [Required, StringLength(160)] string TechnicianName, Guid? VeterinaryProfessionalId,
    [StringLength(1000)] string? Notes);
public sealed record AnimalPregnancyCheckRequest(Guid AnimalId, DateOnly CheckedOn,
    AnimalPregnancyResult Result, Guid VeterinaryProfessionalId, DateOnly? EstimatedCalvingDate,
    bool IsEstimatedCalvingDate, [StringLength(1000)] string? Notes);
public sealed record AnimalCalvingRequest(Guid AnimalId, DateOnly CalvedOn, AnimalCalvingOutcome Outcome,
    Guid? CalfAnimalId, Guid? VeterinaryProfessionalId, [StringLength(1000)] string? Notes);
public sealed record AnimalLactationRequest(Guid AnimalId, int LactationNumber, DateOnly CalvingDate,
    DateOnly LactationStartDate, DateOnly? DryOffDate, AnimalLactationStatus Status);
public sealed record AnimalMilkProductionRequest(Guid AnimalId, DateOnly CollectionDate, ShiftType ShiftType,
    decimal QuantityLitres, decimal? FatPercentage, decimal? SNFPercentage,
    AnimalMilkProductionSource Source, Guid? MilkCollectionId, Guid IdempotencyKey);

public sealed record AnimalListItem(Guid Id, Guid FarmerId, string FarmerCode, string FarmerName,
    string AnimalTagNumber, AnimalSpecies Species, string? BreedName, AnimalSex Sex,
    DateOnly? DateOfBirth, bool IsDateOfBirthEstimated, AnimalStatus Status, bool IsActive);
public sealed record AnimalHistoryItem(DateTimeOffset AtUtc, string Type, string Summary, string Actor);
public sealed record AnimalHealthRecordDetails(Guid Id, Guid AnimalId, DateOnly VisitDate,
    string? FarmerReportedSymptoms, string? ClinicalObservations, string? Diagnosis,
    string? TreatmentPlan, string? VeterinarianName, AnimalHealthRecordStatus Status,
    DateOnly? FollowUpDate, string? Notes, string CreatedBy, DateTimeOffset CreatedAtUtc,
    string RowVersion);
public sealed record AnimalHealthAttachmentDetails(Guid Id, Guid HealthRecordId, string ContentType,
    string Sha256, long LengthBytes, DateTimeOffset UploadedAtUtc);
public sealed record AnimalHealthAttachmentContent(string ContentType, byte[] Content);
public sealed record MilkWithdrawalDetails(Guid Id, Guid AnimalId, Guid TreatmentId,
    DateTimeOffset StartAtUtc, DateTimeOffset EndAtUtc, string Reason,
    MilkWithdrawalStatus Status, string Prescriber, string RowVersion);
public sealed record VeterinaryProfessionalDetails(Guid Id, string ApplicationUserId, string FullName, string Email,
    string RegistrationNumber, string IssuingAuthority, DateOnly? CredentialValidUntil,
    VeterinaryCredentialStatus Status, string RowVersion);
public sealed record RestrictedMilkCollectionDetails(Guid MilkCollectionId, Guid FarmerId, string FarmerName,
    DateOnly CollectionDate, ShiftType ShiftType, MilkType MilkType, decimal QuantityLitres,
    RestrictedMilkReviewStatus ReviewStatus, string? ReviewReason, string DeclarationRowVersion);
public sealed record AnimalHealthAlertDetails(Guid Id, Guid AnimalId, string AnimalTagNumber,
    string FarmerName, AnimalHealthAlertType Type, string Title, string Description,
    DateOnly DueDate, AnimalHealthAlertStatus Status, DateTimeOffset CreatedAtUtc, bool IsRead = false);
public sealed record AnimalHealthNotificationPreferenceDetails(AnimalHealthAlertType AlertType, bool IsEnabled);
public sealed record AnimalHealthNotificationPreferenceRequest(AnimalHealthAlertType AlertType, bool IsEnabled);
public sealed record AnimalProfileDetails(AnimalListItem Animal,
    IReadOnlyList<AnimalIdentificationDetails> Identifications,
    IReadOnlyList<AnimalHealthRecordDetails> HealthRecords,
    IReadOnlyList<MilkWithdrawalDetails> ActiveWithdrawals,
    IReadOnlyList<AnimalHistoryItem> History, string RowVersion);
public sealed record LivestockPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
public sealed record LivestockReportSummary(int ActiveAnimals, int Cows, int Buffaloes,
    int VaccinationsDue, int VaccinationsOverdue, int DewormingDue, int ActiveTreatments,
    int ActiveMilkWithdrawals, int PregnantAnimals, int ExpectedCalvings,
    decimal RecordedMilkLitres, string CostReportingNote);

public sealed record FarmerPortalAnimalSummary(Guid Id, string AnimalTagNumber,
    AnimalSpecies Species, string? BreedName, AnimalSex Sex, AnimalStatus Status);
public sealed record FarmerPortalAnimalDetails(FarmerPortalAnimalSummary Animal,
    IReadOnlyList<AnimalHealthRecordDetails> HealthRecords,
    IReadOnlyList<AnimalVaccinationRecordDetails> Vaccinations,
    IReadOnlyList<AnimalDewormingRecordDetails> Deworming,
    IReadOnlyList<AnimalTreatmentDetails> Treatments,
    IReadOnlyList<AnimalBreedingRecordDetails> Breeding,
    IReadOnlyList<AnimalPregnancyCheckDetails> PregnancyChecks,
    IReadOnlyList<AnimalCalvingDetails> Calvings,
    IReadOnlyList<AnimalLactationDetails> Lactations,
    IReadOnlyList<AnimalMilkProductionDetails> Production,
    IReadOnlyList<MilkWithdrawalDetails> ActiveWithdrawals);
public sealed record AnimalIdentificationDetails(Guid Id, AnimalIdentificationType Type, string Value,
    string? Issuer, bool IsPrimary, DateOnly? IssuedOn, DateOnly? ExpiresOn);
public sealed record AnimalPhotoDetails(Guid Id, Guid AnimalId, string ContentType, string Sha256,
    long LengthBytes, DateTimeOffset UploadedAtUtc);
public sealed record AnimalPregnancyCheckDetails(Guid Id, DateOnly CheckedOn, AnimalPregnancyResult Result,
    DateOnly? EstimatedCalvingDate, bool IsEstimatedCalvingDate, string? Notes);
public sealed record AnimalCalvingDetails(Guid Id, DateOnly CalvedOn, AnimalCalvingOutcome Outcome,
    Guid? CalfAnimalId, string? Notes);
public sealed record AnimalLactationDetails(Guid Id, int LactationNumber, DateOnly CalvingDate,
    DateOnly LactationStartDate, DateOnly? DryOffDate, AnimalLactationStatus Status);
public sealed record AnimalMilkProductionDetails(Guid Id, DateOnly CollectionDate, ShiftType ShiftType,
    decimal QuantityLitres, decimal? FatPercentage, decimal? SNFPercentage, AnimalMilkProductionSource Source);
public sealed record AnimalVaccinationRecordDetails(Guid Id, string VaccineName, string? BatchNumber,
    DateOnly AdministeredOn, string DoseAsPrescribed, string AdministeredBy, DateOnly? NextDueDate);
public sealed record AnimalDewormingRecordDetails(Guid Id, string MedicineName, string DoseAsPrescribed,
    DateOnly AdministeredOn, string AdministeredBy, DateOnly? NextDueDate);
public sealed record AnimalTreatmentDetails(Guid Id, string TreatmentName, string PrescriptionNotes,
    DateOnly StartDate, DateOnly? EndDate, DateOnly? FollowUpDate, AnimalTreatmentStatus Status);
public sealed record AnimalBreedingRecordDetails(Guid Id, AnimalBreedingEventType Type,
    DateOnly EventDate, string? Details);
public sealed record FarmerPortalAnimalsPage(IReadOnlyList<FarmerPortalAnimalSummary> Animals,
    IReadOnlyList<AnimalHealthAlertDetails> Alerts, int Page, int PageSize, int TotalCount);

public sealed record FarmerAnimalCorrectionRequest(Guid AnimalId, AnimalCorrectionTargetType TargetType,
    Guid? TargetRecordId, [Required, StringLength(2000, MinimumLength = 5)] string RequestText, Guid IdempotencyKey);
public sealed record AnimalCorrectionReviewRequest(AnimalCorrectionRequestStatus Status,
    [Required, StringLength(1000, MinimumLength = 2)] string Note, string ExpectedVersion);
public sealed record AnimalCorrectionStatusHistoryDetails(AnimalCorrectionRequestStatus? PreviousStatus,
    AnimalCorrectionRequestStatus NewStatus, string Note, string ChangedBy, DateTimeOffset ChangedAtUtc);
public sealed record AnimalCorrectionRequestDetails(Guid Id, Guid AnimalId, string AnimalTagNumber,
    Guid FarmerId, string FarmerName, AnimalCorrectionTargetType TargetType, Guid? TargetRecordId,
    string RequestText, AnimalCorrectionRequestStatus Status, DateTimeOffset SubmittedAtUtc,
    string? ReviewNote, string RowVersion, IReadOnlyList<AnimalCorrectionStatusHistoryDetails> History);
