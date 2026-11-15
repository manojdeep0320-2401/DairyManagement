using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewLivestock)]
[DairyManagement.Core.Security.SaasFeature("ANIMAL_HEALTH")]
public sealed class LivestockController(ILivestockService livestock, ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var summary = await livestock.GetReportSummaryAsync(today.AddDays(-30), today, ct);
            var animals = await livestock.SearchAnimalsAsync(null, null, null, null, 1, 8, ct);
            var alerts = await livestock.GetAlertsAsync(false, ct);
            return View(new LivestockDashboardViewModel(summary, animals, alerts.Take(8).ToArray()));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Animals(string? search, Guid? farmerId, AnimalSpecies? species, AnimalStatus? status,
        int page = 1, CancellationToken ct = default)
    {
        ViewBag.Search = search; ViewBag.FarmerId = farmerId; ViewBag.Species = species; ViewBag.Status = status;
        try { return View(await livestock.SearchAnimalsAsync(search, farmerId, species, status, page, 25, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadRegistrationChoicesAsync(ct);
        return View(new AnimalRegistrationViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> Create(AnimalRegistrationViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { await LoadRegistrationChoicesAsync(ct); return View(model); }
        try
        {
            var created = await livestock.RegisterAnimalAsync(new AnimalRegistrationRequest(model.FarmerId,
                model.AnimalTagNumber, model.Species, model.Sex, model.BreedId, model.DateOfBirth,
                model.IsDateOfBirthEstimated, model.AcquisitionDate, model.Notes,
                string.IsNullOrWhiteSpace(model.OfficialIdentificationNumber)
                    ? []
                    : [new AnimalIdentificationRequest(AnimalIdentificationType.OfficialId,
                        model.OfficialIdentificationNumber.Trim(), null, true)]), ct);
            TempData["Status"] = $"Animal {created.AnimalTagNumber} registered.";
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException)
        { ModelState.AddModelError(string.Empty, ex.Message); await LoadRegistrationChoicesAsync(ct); return View(model); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> Breeds(AnimalSpecies? species, CancellationToken ct)
    {
        ViewBag.Species = species;
        try { return View(await livestock.GetBreedsAsync(species, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> CreateBreed(AnimalBreedRequest request, CancellationToken ct)
    {
        try { await livestock.CreateBreedAsync(request, ct); TempData["Status"] = "Breed added to this dairy's animal master."; }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Breeds), new { species = request.Species });
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await livestock.GetAnimalAsync(id, ct);
            if (result is null) return NotFound();
            ViewBag.Farmers = await db.Farmers.AsNoTracking().Where(x => x.IsActive && x.Id != result.Animal.FarmerId)
                .OrderBy(x => x.FarmerCode).Select(x => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem($"{x.FarmerCode} · {x.FullName}", x.Id.ToString())).ToListAsync(ct);
            ViewBag.AnimalPhotos = await livestock.GetAnimalPhotosAsync(id, ct);
            return View(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, RequestSizeLimit(11_000_000), ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> UploadAnimalPhoto(Guid animalId, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is < 1 or > 10_485_760)
        { TempData["Error"] = "Choose a photo smaller than 10 MB."; return RedirectToAction(nameof(Details), new { id = animalId }); }
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        try { await livestock.AddAnimalPhotoAsync(animalId, file.ContentType, stream.ToArray(), ct); TempData["Status"] = "Animal photo saved privately."; }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id = animalId });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAnimalPhoto(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await livestock.GetAnimalPhotoAsync(id, ct);
            return result is null ? NotFound() : File(result.Content, result.ContentType, enableRangeProcessing: false);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> Veterinarians(CancellationToken ct)
    {
        try
        {
            ViewBag.VetUsers = await (from user in db.Users.AsNoTracking()
                                      join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
                                      join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                                      where user.IsActive && role.Name == DairyRoles.Veterinarian
                                      orderby user.FullName
                                      select new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem($"{user.FullName} · {user.Email}", user.Id)).Distinct().ToListAsync(ct);
            var rows = await (from vet in db.VeterinaryProfessionals.AsNoTracking()
                              join user in db.Users.AsNoTracking() on vet.ApplicationUserId equals user.Id
                              select new VeterinaryProfessionalAdminItem(vet.Id, vet.ApplicationUserId, user.FullName,
                                  user.Email ?? "", vet.RegistrationNumber, vet.IssuingAuthority, vet.CredentialValidUntil,
                                  vet.Status, Convert.ToBase64String(vet.RowVersion))).OrderBy(x => x.FullName).ToListAsync(ct);
            return View(rows);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RegisterVeterinarian(VeterinaryProfessionalRequest request, CancellationToken ct)
    { try { await livestock.RegisterVeterinaryProfessionalAsync(request, ct); TempData["Status"] = "Veterinary credentials submitted for Owner verification."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Veterinarians)); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = DairyRoles.Owner)]
    public async Task<IActionResult> ReviewVeterinarian(Guid id, VeterinaryCredentialReviewRequest request, CancellationToken ct)
    { try { await livestock.ReviewVeterinaryCredentialAsync(id, request, ct); TempData["Status"] = request.Approve ? "Veterinary credential verified." : "Veterinary credential rejected."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Veterinarians)); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> TransferAnimal(Guid id, AnimalOwnershipTransferRequest request, CancellationToken ct)
    { try { await livestock.TransferAnimalAsync(id, request, ct); TempData["Status"] = "Ownership transfer recorded in animal history."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Details), new { id }); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> ChangeAnimalStatus(Guid id, AnimalStatusChangeRequest request, CancellationToken ct)
    { try { await livestock.ChangeAnimalStatusAsync(id, request, ct); TempData["Status"] = "Animal status history updated."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Details), new { id }); }

    [HttpGet]
    public async Task<IActionResult> Health(Guid? animalId, int page = 1, CancellationToken ct = default)
    {
        ViewBag.AnimalId = animalId;
        try { return View(await livestock.GetHealthRecordsAsync(animalId, page, 25, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RequestAmendment(Guid recordId, CancellationToken ct)
    {
        var record = await db.AnimalHealthRecords.AsNoTracking().SingleOrDefaultAsync(x => x.Id == recordId, ct);
        if (record is null) return NotFound();
        return View(new AnimalHealthAmendmentEntryViewModel { HealthRecordId = record.Id, VisitDate = record.VisitDate,
            FarmerReportedSymptoms = record.FarmerReportedSymptoms, ClinicalObservations = record.ClinicalObservations,
            Diagnosis = record.Diagnosis, TreatmentPlan = record.TreatmentPlan, FollowUpDate = record.FollowUpDate, Notes = record.Notes });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RequestAmendment(AnimalHealthAmendmentEntryViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var values = new AnimalHealthAmendmentValues(model.VisitDate, model.FarmerReportedSymptoms, model.ClinicalObservations,
            model.Diagnosis, model.TreatmentPlan, model.FollowUpDate, model.Notes);
        try
        {
            await livestock.RecordAmendmentAsync(new AnimalHealthAmendmentRequest(model.HealthRecordId, model.Reason,
                System.Text.Json.JsonSerializer.Serialize(values)), ct);
            TempData["Status"] = "Amendment request recorded. The source record remains unchanged until veterinarian approval.";
            return RedirectToAction(nameof(Health));
        }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException)
        { ModelState.AddModelError(string.Empty, ex.Message); return View(model); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> Amendments(CancellationToken ct)
    { try { return View(await livestock.GetHealthAmendmentsAsync(false, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ConfirmLivestockClinicalRecord)]
    public async Task<IActionResult> ReviewHealthAmendment(Guid id, AnimalHealthAmendmentReviewRequest request, CancellationToken ct)
    { try { await livestock.ReviewHealthAmendmentAsync(id, request, ct); TempData["Status"] = "Clinical amendment review saved."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Amendments)); }

    [HttpGet]
    public async Task<IActionResult> HealthAttachments(Guid recordId, CancellationToken ct)
    { try { ViewBag.RecordId = recordId; return View(await livestock.GetHealthAttachmentsAsync(recordId, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException) { return NotFound(); } }

    [HttpPost, RequestSizeLimit(11_000_000), ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> UploadHealthAttachment(Guid recordId, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is < 1 or > 10_485_760) { TempData["Error"] = "Choose a file smaller than 10 MB."; return RedirectToAction(nameof(HealthAttachments), new { recordId }); }
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        try { await livestock.AddHealthAttachmentAsync(recordId, file.ContentType, stream.ToArray(), ct); TempData["Status"] = "Private encrypted attachment uploaded."; }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(HealthAttachments), new { recordId });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadHealthAttachment(Guid id, CancellationToken ct)
    { try { var file = await livestock.GetHealthAttachmentAsync(id, ct); return file is null ? NotFound() : File(file.Content, file.ContentType, $"health-attachment-{id:N}"); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordHealth(AnimalHealthRecordRequest request, CancellationToken ct)
    {
        try { await livestock.CreateHealthRecordAsync(request, ct); TempData["Status"] = "Health observation saved as a draft."; return RedirectToAction(nameof(Details), new { id = request.AnimalId }); }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException)
        { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Health), new { animalId = request.AnimalId }); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ConfirmLivestockClinicalRecord)]
    public async Task<IActionResult> ConfirmClinicalRecord(Guid recordId, AnimalClinicalConfirmationRequest request, CancellationToken ct)
    { try { await livestock.ConfirmClinicalRecordAsync(recordId, request, ct); TempData["Status"] = "Clinical record confirmed by the verified veterinarian."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Health)); }

    [HttpGet]
    public async Task<IActionResult> Vaccinations(Guid? animalId, CancellationToken ct)
    { ViewBag.AnimalId = animalId; try { return View(await livestock.GetVaccinationsAsync(animalId, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordVaccination(AnimalVaccinationRequest request, CancellationToken ct)
    { try { await livestock.RecordVaccinationAsync(request, ct); TempData["Status"] = "Vaccination record saved."; return RedirectToAction(nameof(Vaccinations), new { animalId = request.AnimalId }); } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Vaccinations), new { animalId = request.AnimalId }); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> CreateCareSchedule(AnimalCareScheduleRequest request, CancellationToken ct)
    { try { await livestock.CreateCareScheduleAsync(request, ct); TempData["Status"] = "Veterinary-guided care reminder scheduled."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(request.Type == AnimalCareScheduleType.Deworming ? nameof(Deworming) : nameof(Vaccinations), new { animalId = request.AnimalId }); }

    [HttpGet]
    public async Task<IActionResult> Deworming(Guid? animalId, CancellationToken ct)
    { ViewBag.AnimalId = animalId; try { return View(await livestock.GetDewormingAsync(animalId, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordDeworming(AnimalDewormingRequest request, CancellationToken ct)
    { try { await livestock.RecordDewormingAsync(request, ct); TempData["Status"] = "Deworming record saved."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Deworming), new { animalId = request.AnimalId }); }

    [HttpGet]
    public async Task<IActionResult> Treatments(Guid? animalId, CancellationToken ct)
    { ViewBag.AnimalId = animalId; try { return View(await livestock.GetTreatmentsAsync(animalId, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> CreateTreatment(AnimalTreatmentRequest request, CancellationToken ct)
    { try { await livestock.CreateTreatmentAsync(request, ct); TempData["Status"] = "Veterinary treatment saved."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Treatments), new { animalId = request.AnimalId }); }

    [HttpGet]
    public async Task<IActionResult> Withdrawals(Guid? animalId, CancellationToken ct)
    { ViewBag.AnimalId = animalId; try { await LoadCurrentVeterinarianAsync(ct); return View(await livestock.GetWithdrawalRestrictionsAsync(animalId, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> CreateWithdrawal(MilkWithdrawalRequest request, CancellationToken ct)
    { try { await livestock.CreateWithdrawalRestrictionAsync(request, ct); TempData["Status"] = "Milk withdrawal restriction recorded. Overlapping collections are held for review."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Withdrawals), new { animalId = request.AnimalId }); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ClearLivestockWithdrawal)]
    public async Task<IActionResult> ReviewWithdrawal(Guid id, MilkWithdrawalReviewRequest request, CancellationToken ct)
    { try { await livestock.ReviewWithdrawalRestrictionAsync(id, request, ct); TempData["Status"] = "Veterinary restriction review saved."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Withdrawals)); }

    [HttpGet, Authorize(Policy = DairyPolicies.ViewLivestock)]
    public async Task<IActionResult> RestrictedCollections(CancellationToken ct)
    {
        try
        {
            var rows = await (from collection in db.MilkCollections.AsNoTracking()
                              join declaration in db.RestrictedMilkDeclarations.AsNoTracking() on new { Id = collection.Id, collection.TenantId } equals new { Id = declaration.MilkCollectionId, declaration.TenantId }
                              join farmer in db.Farmers.AsNoTracking() on new { Id = collection.FarmerId, collection.TenantId } equals new { farmer.Id, farmer.TenantId }
                              where collection.IsWithdrawalHold
                              orderby collection.CollectionDate descending
                              select new RestrictedMilkCollectionAdminItem(collection.Id, farmer.Id, farmer.FullName,
                                  collection.CollectionDate, collection.ShiftType, collection.MilkType, collection.QuantityLitres,
                                  declaration.ReviewStatus, declaration.ReviewReason, Convert.ToBase64String(declaration.RowVersion)))
                .Take(200).ToListAsync(ct);
            await LoadCurrentVeterinarianAsync(ct);
            return View(rows);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ClearLivestockWithdrawal)]
    public async Task<IActionResult> ReviewRestrictedCollection(Guid id, RestrictedMilkCollectionReviewRequest request, CancellationToken ct)
    { try { await livestock.ReviewRestrictedMilkCollectionAsync(id, request, ct); TempData["Status"] = "Restricted milk review saved; held quantity remains traceable."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(RestrictedCollections)); }

    [HttpGet]
    public async Task<IActionResult> Breeding(Guid? animalId, CancellationToken ct)
    {
        ViewBag.AnimalId = animalId;
        try { ViewBag.PregnancyChecks = await livestock.GetPregnancyChecksAsync(animalId, ct); ViewBag.Calvings = await livestock.GetCalvingRecordsAsync(animalId, ct); return View(await livestock.GetBreedingEventsAsync(animalId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordBreeding(AnimalBreedingEventRequest request, CancellationToken ct)
    { try { await livestock.RecordBreedingEventAsync(request, ct); TempData["Status"] = "Breeding event recorded."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Breeding), new { animalId = request.AnimalId }); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordInsemination(AnimalInseminationRequest request, CancellationToken ct)
    { try { await livestock.RecordInseminationAsync(request, ct); TempData["Status"] = "Insemination or natural service recorded."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Breeding), new { animalId = request.AnimalId }); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordPregnancyCheck(AnimalPregnancyCheckRequest request, CancellationToken ct)
    { try { await livestock.RecordPregnancyCheckAsync(request, ct); TempData["Status"] = "Veterinary pregnancy check recorded."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Breeding), new { animalId = request.AnimalId }); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordCalving(AnimalCalvingRequest request, CancellationToken ct)
    { try { await livestock.RecordCalvingAsync(request, ct); TempData["Status"] = "Calving record saved."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Breeding), new { animalId = request.AnimalId }); }

    [HttpGet]
    public async Task<IActionResult> Lactations(Guid? animalId, CancellationToken ct)
    { ViewBag.AnimalId = animalId; try { return View(await livestock.GetLactationRecordsAsync(animalId, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> CreateLactation(AnimalLactationRequest request, CancellationToken ct)
    { try { await livestock.RecordLactationAsync(request, ct); TempData["Status"] = "Lactation record saved."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Lactations), new { animalId = request.AnimalId }); }

    [HttpGet]
    public async Task<IActionResult> Production(Guid? animalId, DateOnly? from, DateOnly? to, CancellationToken ct)
    { ViewBag.AnimalId = animalId; ViewBag.From = from; ViewBag.To = to; try { return View(await livestock.GetMilkProductionAsync(animalId, from, to, ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> RecordProduction(AnimalMilkProductionRequest request, CancellationToken ct)
    { try { await livestock.RecordMilkProductionAsync(request, ct); TempData["Status"] = "Animal-wise production saved. Dairy collection totals were not changed."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Production), new { animalId = request.AnimalId }); }

    [HttpGet]
    public async Task<IActionResult> Alerts(CancellationToken ct)
    {
        try { return View(await livestock.GetAlertsAsync(false, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> GenerateAlerts(CancellationToken ct)
    { try { var count = await livestock.GenerateDueAlertsAsync(ct); TempData["Status"] = $"Created {count} new in-app reminders."; } catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException) { TempData["Error"] = ex.Message; } return RedirectToAction(nameof(Alerts)); }

    [HttpGet]
    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow); var start = from ?? end.AddDays(-30);
        ViewBag.From = start; ViewBag.To = end;
        try { return View(await livestock.GetReportSummaryAsync(start, end, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> CorrectionRequests(AnimalCorrectionRequestStatus? status, CancellationToken ct)
    {
        ViewBag.Status = status;
        try { return View(await livestock.GetCorrectionRequestsAsync(status, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<IActionResult> ReviewCorrectionRequest(Guid id, AnimalCorrectionReviewRequest request, CancellationToken ct)
    {
        try { await livestock.ReviewCorrectionRequestAsync(id, request, ct); TempData["Status"] = "Correction request status saved. The source animal record was not modified."; }
        catch (Exception ex) when (ex is OperationalOperationException or UnauthorizedAccessException or InvalidOperationException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(CorrectionRequests));
    }

    private async Task LoadRegistrationChoicesAsync(CancellationToken ct)
    {
        ViewBag.Farmers = await db.Farmers.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.FarmerCode)
            .Select(x => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem($"{x.FarmerCode} · {x.FullName}", x.Id.ToString())).ToListAsync(ct);
        ViewBag.Breeds = await db.AnimalBreeds.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Species).ThenBy(x => x.BreedName)
            .Select(x => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem($"{x.Species} · {x.BreedName}", x.Id.ToString())).ToListAsync(ct);
    }

    private async Task LoadCurrentVeterinarianAsync(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        ViewBag.CurrentVeterinarianId = userId is null ? null : await db.VeterinaryProfessionals.AsNoTracking()
            .Where(x => x.ApplicationUserId == userId && x.Status == VeterinaryCredentialStatus.Verified
                && (!x.CredentialValidUntil.HasValue || x.CredentialValidUntil.Value >= DateOnly.FromDateTime(DateTime.UtcNow)))
            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
    }
}
