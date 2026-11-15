using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ViewLivestock)]
[Route("api/v1/livestock")]
[DairyManagement.Core.Security.SaasFeature("ANIMAL_HEALTH")]
public sealed class LivestockController(ILivestockService livestock) : ControllerBase
{
    [HttpGet("animals")]
    public Task<ActionResult<LivestockPage<AnimalListItem>>> Animals([FromQuery] string? search, [FromQuery] Guid? farmerId,
        [FromQuery] AnimalSpecies? species, [FromQuery] AnimalStatus? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default) => Safe(() => livestock.SearchAnimalsAsync(search, farmerId, species, status, page, pageSize, ct));

    [HttpPost("animals"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalListItem>> Register(AnimalRegistrationRequest request, CancellationToken ct) => Safe(() => livestock.RegisterAnimalAsync(request, ct), true);

    [HttpGet("animals/{id:guid}")]
    public async Task<ActionResult<AnimalProfileDetails>> Animal(Guid id, CancellationToken ct)
    {
        try { var result = await livestock.GetAnimalAsync(id, ct); return result is null ? NotFound() : Ok(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("animals/{id:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<AnimalHistoryItem>>> History(Guid id, CancellationToken ct)
    {
        try { var result = await livestock.GetAnimalAsync(id, ct); return result is null ? NotFound() : Ok(result.History); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("animals/{id:guid}/ownership"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<IActionResult> Transfer(Guid id, AnimalOwnershipTransferRequest request, CancellationToken ct) =>
        SafeAction(async () => await livestock.TransferAnimalAsync(id, request, ct));

    [HttpPatch("animals/{id:guid}/status"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<IActionResult> Status(Guid id, AnimalStatusChangeRequest request, CancellationToken ct) =>
        SafeAction(async () => await livestock.ChangeAnimalStatusAsync(id, request, ct));

    [HttpGet("breeds")]
    public Task<ActionResult<IReadOnlyList<AnimalBreed>>> Breeds([FromQuery] AnimalSpecies? species, CancellationToken ct) => Safe(() => livestock.GetBreedsAsync(species, ct));

    [HttpPost("breeds"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalBreed>> CreateBreed(AnimalBreedRequest request, CancellationToken ct) => Safe(() => livestock.CreateBreedAsync(request, ct), true);

    [HttpPost("animals/{id:guid}/photos"), Authorize(Policy = DairyPolicies.ManageLivestock), RequestSizeLimit(11_000_000)]
    public async Task<ActionResult<AnimalPhotoDetails>> UploadAnimalPhoto(Guid id, [FromForm] IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is < 1 or > 10_485_760) return BadRequest(new { message = "Choose a photo smaller than 10 MB." });
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        try { return Ok(await livestock.AddAnimalPhotoAsync(id, file.ContentType, stream.ToArray(), ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("animals/{id:guid}/photos")]
    public Task<ActionResult<IReadOnlyList<AnimalPhotoDetails>>> AnimalPhotos(Guid id, CancellationToken ct) => Safe(() => livestock.GetAnimalPhotosAsync(id, ct));

    [HttpGet("animal-photos/{id:guid}")]
    public async Task<IActionResult> DownloadAnimalPhoto(Guid id, CancellationToken ct)
    {
        try { var result = await livestock.GetAnimalPhotoAsync(id, ct); return result is null ? NotFound() : File(result.Content, result.ContentType); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("veterinary-professionals"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<VeterinaryProfessional>> RegisterVeterinaryProfessional(VeterinaryProfessionalRequest request, CancellationToken ct) => Safe(() => livestock.RegisterVeterinaryProfessionalAsync(request, ct), true);

    [HttpGet("veterinary-professionals"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<IReadOnlyList<VeterinaryProfessionalDetails>>> VeterinaryProfessionals(CancellationToken ct) => Safe(() => livestock.GetVeterinaryProfessionalsAsync(ct));

    [HttpPost("veterinary-professionals/{id:guid}/credential-review"), Authorize(Roles = DairyRoles.Owner)]
    public Task<IActionResult> ReviewVeterinaryCredential(Guid id, VeterinaryCredentialReviewRequest request, CancellationToken ct) => SafeAction(async () => await livestock.ReviewVeterinaryCredentialAsync(id, request, ct));

    [HttpGet("health-records")]
    public Task<ActionResult<LivestockPage<AnimalHealthRecordDetails>>> HealthRecords([FromQuery] Guid? animalId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        Safe(() => livestock.GetHealthRecordsAsync(animalId, page, pageSize, ct));

    [HttpPost("health-records"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalHealthRecordDetails>> CreateHealthRecord(AnimalHealthRecordRequest request, CancellationToken ct) =>
        Safe(() => livestock.CreateHealthRecordAsync(request, ct), true);

    [HttpPost("health-records/{id:guid}/confirm"), Authorize(Policy = DairyPolicies.ConfirmLivestockClinicalRecord)]
    public Task<ActionResult<AnimalHealthRecordDetails>> ConfirmHealthRecord(Guid id, AnimalClinicalConfirmationRequest request, CancellationToken ct) =>
        Safe(() => livestock.ConfirmClinicalRecordAsync(id, request, ct));

    [HttpPost("health-record-amendments"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<IActionResult> RequestHealthAmendment(AnimalHealthAmendmentRequest request, CancellationToken ct) =>
        SafeAction(async () => await livestock.RecordAmendmentAsync(request, ct));

    [HttpGet("health-record-amendments"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<IReadOnlyList<AnimalHealthAmendmentDetails>>> HealthAmendments([FromQuery] bool pendingOnly = true, CancellationToken ct = default)
        => Safe(() => livestock.GetHealthAmendmentsAsync(pendingOnly, ct));

    [HttpPost("health-record-amendments/{id:guid}/review"), Authorize(Policy = DairyPolicies.ConfirmLivestockClinicalRecord)]
    public Task<IActionResult> ReviewHealthAmendment(Guid id, AnimalHealthAmendmentReviewRequest request, CancellationToken ct)
        => SafeAction(async () => await livestock.ReviewHealthAmendmentAsync(id, request, ct));

    [HttpPost("health-records/{id:guid}/attachments"), Authorize(Policy = DairyPolicies.ManageLivestock), RequestSizeLimit(11_000_000)]
    public async Task<ActionResult<AnimalHealthAttachmentDetails>> UploadHealthAttachment(Guid id, [FromForm] IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is < 1 or > 10_485_760) return BadRequest(new { message = "Choose a file smaller than 10 MB." });
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        try { return Ok(await livestock.AddHealthAttachmentAsync(id, file.ContentType, stream.ToArray(), ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("health-records/{id:guid}/attachments")]
    public Task<ActionResult<IReadOnlyList<AnimalHealthAttachmentDetails>>> HealthAttachments(Guid id, CancellationToken ct)
        => Safe(() => livestock.GetHealthAttachmentsAsync(id, ct));

    [HttpGet("health-attachments/{id:guid}")]
    public async Task<IActionResult> DownloadHealthAttachment(Guid id, CancellationToken ct)
    {
        try { var result = await livestock.GetHealthAttachmentAsync(id, ct); return result is null ? NotFound() : File(result.Content, result.ContentType, $"health-attachment-{id:N}"); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("care-schedules"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalCareSchedule>> CreateSchedule(AnimalCareScheduleRequest request, CancellationToken ct) => Safe(() => livestock.CreateCareScheduleAsync(request, ct), true);

    [HttpGet("vaccinations")]
    public Task<ActionResult<IReadOnlyList<AnimalVaccinationRecordDetails>>> Vaccinations([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetVaccinationsAsync(animalId, ct));

    [HttpPost("vaccinations"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalVaccinationRecordDetails>> RecordVaccination(AnimalVaccinationRequest request, CancellationToken ct) => Safe(() => livestock.RecordVaccinationAsync(request, ct), true);

    [HttpGet("deworming")]
    public Task<ActionResult<IReadOnlyList<AnimalDewormingRecordDetails>>> Deworming([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetDewormingAsync(animalId, ct));

    [HttpPost("deworming"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalDewormingRecordDetails>> RecordDeworming(AnimalDewormingRequest request, CancellationToken ct) => Safe(() => livestock.RecordDewormingAsync(request, ct), true);

    [HttpGet("treatments")]
    public Task<ActionResult<IReadOnlyList<AnimalTreatmentDetails>>> Treatments([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetTreatmentsAsync(animalId, ct));

    [HttpPost("treatments"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalTreatmentDetails>> CreateTreatment(AnimalTreatmentRequest request, CancellationToken ct) => Safe(() => livestock.CreateTreatmentAsync(request, ct), true);

    [HttpPost("medicine-administrations"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<IActionResult> RecordAdministration(AnimalMedicineAdministrationRequest request, CancellationToken ct) => SafeAction(async () => await livestock.RecordMedicineAdministrationAsync(request, ct));

    [HttpGet("withdrawal-restrictions")]
    public Task<ActionResult<IReadOnlyList<MilkWithdrawalDetails>>> Withdrawals([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetWithdrawalRestrictionsAsync(animalId, ct));

    [HttpPost("withdrawal-restrictions"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<MilkWithdrawalDetails>> CreateWithdrawal(MilkWithdrawalRequest request, CancellationToken ct) => Safe(() => livestock.CreateWithdrawalRestrictionAsync(request, ct), true);

    [HttpPost("withdrawal-restrictions/{id:guid}/review"), Authorize(Policy = DairyPolicies.ClearLivestockWithdrawal)]
    public Task<IActionResult> ReviewWithdrawal(Guid id, MilkWithdrawalReviewRequest request, CancellationToken ct) => SafeAction(async () => await livestock.ReviewWithdrawalRestrictionAsync(id, request, ct));

    [HttpPost("collections/{id:guid}/restricted-milk-review"), Authorize(Policy = DairyPolicies.ClearLivestockWithdrawal)]
    public Task<IActionResult> ReviewRestrictedMilk(Guid id, RestrictedMilkCollectionReviewRequest request, CancellationToken ct) => SafeAction(async () => await livestock.ReviewRestrictedMilkCollectionAsync(id, request, ct));

    [HttpGet("collections/restricted-milk")]
    public Task<ActionResult<IReadOnlyList<RestrictedMilkCollectionDetails>>> RestrictedMilkCollections(CancellationToken ct) => Safe(() => livestock.GetRestrictedMilkCollectionsAsync(ct));

    [HttpGet("breeding")]
    public Task<ActionResult<IReadOnlyList<AnimalBreedingRecordDetails>>> Breeding([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetBreedingEventsAsync(animalId, ct));

    [HttpPost("breeding"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalBreedingRecordDetails>> RecordBreeding(AnimalBreedingEventRequest request, CancellationToken ct) => Safe(() => livestock.RecordBreedingEventAsync(request, ct), true);

    [HttpPost("inseminations"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalInseminationRecord>> RecordInsemination(AnimalInseminationRequest request, CancellationToken ct) => Safe(() => livestock.RecordInseminationAsync(request, ct), true);

    [HttpGet("pregnancy-checks")]
    public Task<ActionResult<IReadOnlyList<AnimalPregnancyCheckDetails>>> PregnancyChecks([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetPregnancyChecksAsync(animalId, ct));

    [HttpPost("pregnancy-checks"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalPregnancyCheck>> RecordPregnancyCheck(AnimalPregnancyCheckRequest request, CancellationToken ct) => Safe(() => livestock.RecordPregnancyCheckAsync(request, ct), true);

    [HttpGet("calving")]
    public Task<ActionResult<IReadOnlyList<AnimalCalvingDetails>>> Calving([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetCalvingRecordsAsync(animalId, ct));

    [HttpPost("calving"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalCalvingRecord>> RecordCalving(AnimalCalvingRequest request, CancellationToken ct) => Safe(() => livestock.RecordCalvingAsync(request, ct), true);

    [HttpGet("lactations")]
    public Task<ActionResult<IReadOnlyList<AnimalLactationDetails>>> Lactations([FromQuery] Guid? animalId, CancellationToken ct) => Safe(() => livestock.GetLactationRecordsAsync(animalId, ct));

    [HttpPost("lactations"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalLactationRecord>> RecordLactation(AnimalLactationRequest request, CancellationToken ct) => Safe(() => livestock.RecordLactationAsync(request, ct), true);

    [HttpGet("milk-production")]
    public Task<ActionResult<IReadOnlyList<AnimalMilkProductionDetails>>> Production([FromQuery] Guid? animalId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => Safe(() => livestock.GetMilkProductionAsync(animalId, from, to, ct));

    [HttpPost("milk-production"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public Task<ActionResult<AnimalMilkProductionRecord>> RecordProduction(AnimalMilkProductionRequest request, CancellationToken ct) => Safe(() => livestock.RecordMilkProductionAsync(request, ct), true);

    [HttpGet("alerts")]
    public Task<ActionResult<IReadOnlyList<AnimalHealthAlertDetails>>> Alerts([FromQuery] bool includeResolved = false, CancellationToken ct = default) => Safe(() => livestock.GetAlertsAsync(includeResolved, ct));

    [HttpPost("alerts/generate"), Authorize(Policy = DairyPolicies.ManageLivestock)]
    public async Task<ActionResult<int>> GenerateAlerts(CancellationToken ct)
    { try { return Ok(await livestock.GenerateDueAlertsAsync(ct)); } catch (UnauthorizedAccessException) { return Forbid(); } }

    [HttpGet("reports/summary")]
    public Task<ActionResult<LivestockReportSummary>> Summary([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => Safe(() => livestock.GetReportSummaryAsync(from, to, ct));

    private async Task<ActionResult<T>> Safe<T>(Func<Task<T>> operation, bool created = false)
    {
        try { var result = await operation(); return created ? StatusCode(StatusCodes.Status201Created, result) : Ok(result); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }

    private async Task<IActionResult> SafeAction(Func<Task> operation)
    {
        try { await operation(); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message }); }
    }
}
