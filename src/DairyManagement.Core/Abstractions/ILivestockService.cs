using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface ILivestockService
{
    Task<LivestockPage<AnimalListItem>> SearchAnimalsAsync(string? search, Guid? farmerId, AnimalSpecies? species,
        AnimalStatus? status, int page, int pageSize, CancellationToken ct);
    Task<AnimalProfileDetails?> GetAnimalAsync(Guid animalId, CancellationToken ct);
    Task<AnimalListItem> RegisterAnimalAsync(AnimalRegistrationRequest request, CancellationToken ct);
    Task<AnimalPhotoDetails> AddAnimalPhotoAsync(Guid animalId, string contentType, byte[] content, CancellationToken ct);
    Task<AnimalHealthAttachmentContent?> GetAnimalPhotoAsync(Guid photoId, CancellationToken ct);
    Task<IReadOnlyList<AnimalPhotoDetails>> GetAnimalPhotosAsync(Guid animalId, CancellationToken ct);
    Task TransferAnimalAsync(Guid animalId, AnimalOwnershipTransferRequest request, CancellationToken ct);
    Task ChangeAnimalStatusAsync(Guid animalId, AnimalStatusChangeRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalBreed>> GetBreedsAsync(AnimalSpecies? species, CancellationToken ct);
    Task<AnimalBreed> CreateBreedAsync(AnimalBreedRequest request, CancellationToken ct);
    Task<VeterinaryProfessional> RegisterVeterinaryProfessionalAsync(VeterinaryProfessionalRequest request, CancellationToken ct);
    Task<IReadOnlyList<VeterinaryProfessionalDetails>> GetVeterinaryProfessionalsAsync(CancellationToken ct);
    Task ReviewVeterinaryCredentialAsync(Guid professionalId, VeterinaryCredentialReviewRequest request, CancellationToken ct);
    Task<LivestockPage<AnimalHealthRecordDetails>> GetHealthRecordsAsync(Guid? animalId, int page, int pageSize, CancellationToken ct);
    Task<AnimalHealthRecordDetails> CreateHealthRecordAsync(AnimalHealthRecordRequest request, CancellationToken ct);
    Task<AnimalHealthRecordDetails> ConfirmClinicalRecordAsync(Guid recordId, AnimalClinicalConfirmationRequest request, CancellationToken ct);
    Task RecordAmendmentAsync(AnimalHealthAmendmentRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalHealthAmendmentDetails>> GetHealthAmendmentsAsync(bool pendingOnly, CancellationToken ct);
    Task ReviewHealthAmendmentAsync(Guid amendmentId, AnimalHealthAmendmentReviewRequest request, CancellationToken ct);
    Task<AnimalHealthAttachmentDetails> AddHealthAttachmentAsync(Guid healthRecordId, string contentType, byte[] content, CancellationToken ct);
    Task<AnimalHealthAttachmentContent?> GetHealthAttachmentAsync(Guid attachmentId, CancellationToken ct);
    Task<IReadOnlyList<AnimalHealthAttachmentDetails>> GetHealthAttachmentsAsync(Guid healthRecordId, CancellationToken ct);
    Task<AnimalCareSchedule> CreateCareScheduleAsync(AnimalCareScheduleRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalVaccinationRecordDetails>> GetVaccinationsAsync(Guid? animalId, CancellationToken ct);
    Task<AnimalVaccinationRecordDetails> RecordVaccinationAsync(AnimalVaccinationRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalDewormingRecordDetails>> GetDewormingAsync(Guid? animalId, CancellationToken ct);
    Task<AnimalDewormingRecordDetails> RecordDewormingAsync(AnimalDewormingRequest request, CancellationToken ct);
    Task<AnimalTreatmentDetails> CreateTreatmentAsync(AnimalTreatmentRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalTreatmentDetails>> GetTreatmentsAsync(Guid? animalId, CancellationToken ct);
    Task RecordMedicineAdministrationAsync(AnimalMedicineAdministrationRequest request, CancellationToken ct);
    Task<IReadOnlyList<MilkWithdrawalDetails>> GetWithdrawalRestrictionsAsync(Guid? animalId, CancellationToken ct);
    Task<MilkWithdrawalDetails> CreateWithdrawalRestrictionAsync(MilkWithdrawalRequest request, CancellationToken ct);
    Task ReviewWithdrawalRestrictionAsync(Guid restrictionId, MilkWithdrawalReviewRequest request, CancellationToken ct);
    Task ReviewRestrictedMilkCollectionAsync(Guid collectionId, RestrictedMilkCollectionReviewRequest request, CancellationToken ct);
    Task<IReadOnlyList<RestrictedMilkCollectionDetails>> GetRestrictedMilkCollectionsAsync(CancellationToken ct);
    Task<AnimalBreedingRecordDetails> RecordBreedingEventAsync(AnimalBreedingEventRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalBreedingRecordDetails>> GetBreedingEventsAsync(Guid? animalId, CancellationToken ct);
    Task<AnimalInseminationRecord> RecordInseminationAsync(AnimalInseminationRequest request, CancellationToken ct);
    Task<AnimalPregnancyCheck> RecordPregnancyCheckAsync(AnimalPregnancyCheckRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalPregnancyCheckDetails>> GetPregnancyChecksAsync(Guid? animalId, CancellationToken ct);
    Task<AnimalCalvingRecord> RecordCalvingAsync(AnimalCalvingRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalCalvingDetails>> GetCalvingRecordsAsync(Guid? animalId, CancellationToken ct);
    Task<AnimalLactationRecord> RecordLactationAsync(AnimalLactationRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalLactationDetails>> GetLactationRecordsAsync(Guid? animalId, CancellationToken ct);
    Task<AnimalMilkProductionRecord> RecordMilkProductionAsync(AnimalMilkProductionRequest request, CancellationToken ct);
    Task<IReadOnlyList<AnimalMilkProductionDetails>> GetMilkProductionAsync(Guid? animalId, DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<IReadOnlyList<AnimalHealthAlertDetails>> GetAlertsAsync(bool includeResolved, CancellationToken ct);
    Task MarkAlertReadAsync(Guid alertId, CancellationToken ct);
    Task<IReadOnlyList<AnimalHealthNotificationPreferenceDetails>> GetNotificationPreferencesAsync(CancellationToken ct);
    Task UpdateNotificationPreferenceAsync(AnimalHealthNotificationPreferenceRequest request, CancellationToken ct);
    Task<int> GenerateDueAlertsAsync(CancellationToken ct);
    Task<LivestockReportSummary> GetReportSummaryAsync(DateOnly from, DateOnly to, CancellationToken ct);
    Task<IReadOnlyList<AnimalCorrectionRequestDetails>> GetCorrectionRequestsAsync(AnimalCorrectionRequestStatus? status, CancellationToken ct);
    Task ReviewCorrectionRequestAsync(Guid requestId, AnimalCorrectionReviewRequest request, CancellationToken ct);
}

public interface IFarmerLivestockPortalQueryService
{
    Task<FarmerPortalAnimalsPage> GetAnimalsAsync(Guid portalSessionId, int page, int pageSize, CancellationToken ct);
    Task<FarmerPortalAnimalDetails?> GetAnimalAsync(Guid portalSessionId, Guid animalId, CancellationToken ct);
    Task SubmitCorrectionRequestAsync(Guid portalSessionId, FarmerAnimalCorrectionRequest request, CancellationToken ct);
    Task MarkAlertReadAsync(Guid portalSessionId, Guid alertId, CancellationToken ct);
    Task<IReadOnlyList<AnimalHealthNotificationPreferenceDetails>> GetNotificationPreferencesAsync(Guid portalSessionId, CancellationToken ct);
    Task UpdateNotificationPreferenceAsync(Guid portalSessionId, AnimalHealthNotificationPreferenceRequest request, CancellationToken ct);
}

public interface IAnimalHealthArtifactStorage
{
    Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken ct);
    Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct);
    Task DeleteAsync(string storageKey, CancellationToken ct);
}
