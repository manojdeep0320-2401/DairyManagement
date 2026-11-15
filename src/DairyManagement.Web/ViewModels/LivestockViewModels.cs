using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed record LivestockDashboardViewModel(LivestockReportSummary Summary,
    LivestockPage<AnimalListItem> Animals, IReadOnlyList<AnimalHealthAlertDetails> Alerts);

public sealed class AnimalRegistrationViewModel
{
    [Required] public Guid FarmerId { get; set; }
    [Required, StringLength(64, MinimumLength = 1)] public string AnimalTagNumber { get; set; } = "";
    [Required] public AnimalSpecies Species { get; set; } = AnimalSpecies.Cow;
    [Required] public AnimalSex Sex { get; set; } = AnimalSex.Female;
    public Guid? BreedId { get; set; }
    [StringLength(100)] public string? OfficialIdentificationNumber { get; set; }
    [DataType(DataType.Date)] public DateOnly? DateOfBirth { get; set; }
    public bool IsDateOfBirthEstimated { get; set; }
    [DataType(DataType.Date)] public DateOnly? AcquisitionDate { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
}

public sealed record VeterinaryProfessionalAdminItem(Guid Id, string ApplicationUserId, string FullName,
    string Email, string RegistrationNumber, string IssuingAuthority, DateOnly? CredentialValidUntil,
    DairyManagement.Core.Entities.VeterinaryCredentialStatus Status, string RowVersion);

public sealed record RestrictedMilkCollectionAdminItem(Guid Id, Guid FarmerId, string FarmerName,
    DateOnly CollectionDate, DairyManagement.Core.Entities.ShiftType ShiftType,
    DairyManagement.Core.Entities.MilkType MilkType, decimal QuantityLitres,
    DairyManagement.Core.Entities.RestrictedMilkReviewStatus ReviewStatus, string? ReviewReason,
    string RowVersion);

public sealed class AnimalHealthAmendmentEntryViewModel
{
    public Guid HealthRecordId { get; set; }
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
    [Required] public DateOnly VisitDate { get; set; }
    [StringLength(2000)] public string? FarmerReportedSymptoms { get; set; }
    [StringLength(4000)] public string? ClinicalObservations { get; set; }
    [StringLength(2000)] public string? Diagnosis { get; set; }
    [StringLength(4000)] public string? TreatmentPlan { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    [StringLength(2000)] public string? Notes { get; set; }
}
