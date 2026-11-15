using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class LivestockService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions, UserManager<ApplicationUser> users, IInventoryService inventory,
    IAnimalHealthArtifactStorage artifactStorage)
    : TenantOperationsServiceBase(db, tenantContext), ILivestockService
{
    public async Task<LivestockPage<AnimalListItem>> SearchAnimalsAsync(string? search, Guid? farmerId,
        AnimalSpecies? species, AnimalStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from animal in Db.Animals.AsNoTracking()
                    join farmer in Db.Farmers.AsNoTracking() on new { Id = animal.FarmerId, animal.TenantId } equals new { farmer.Id, farmer.TenantId }
                    join breed0 in Db.AnimalBreeds.AsNoTracking() on new { Id = animal.BreedId, animal.TenantId } equals new { Id = (Guid?)breed0.Id, breed0.TenantId } into breedJoin
                    from breed in breedJoin.DefaultIfEmpty()
                    where animal.TenantId == tenant
                    select new { animal, farmer, breed };
        if (farmerId.HasValue) query = query.Where(x => x.animal.FarmerId == farmerId.Value);
        if (species.HasValue) query = query.Where(x => x.animal.Species == species.Value);
        if (status.HasValue) query = query.Where(x => x.animal.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.animal.AnimalTagNumber.Contains(term) || x.farmer.FullName.Contains(term)
                || x.farmer.FarmerCode.Contains(term) || (x.breed != null && x.breed.BreedName.Contains(term)));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(x => x.farmer.FarmerCode).ThenBy(x => x.animal.AnimalTagNumber)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AnimalListItem(x.animal.Id, x.animal.FarmerId, x.farmer.FarmerCode,
                x.farmer.FullName, x.animal.AnimalTagNumber, x.animal.Species, x.breed == null ? null : x.breed.BreedName,
                x.animal.Sex, x.animal.DateOfBirth, x.animal.IsDateOfBirthEstimated, x.animal.Status, x.animal.IsActive))
            .ToListAsync(ct);
        return new(rows, page, pageSize, total);
    }

    public async Task<AnimalProfileDetails?> GetAnimalAsync(Guid animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var animal = await (from a in Db.Animals.AsNoTracking()
                            join f in Db.Farmers.AsNoTracking() on new { Id = a.FarmerId, a.TenantId } equals new { f.Id, f.TenantId }
                            join b0 in Db.AnimalBreeds.AsNoTracking() on new { Id = a.BreedId, a.TenantId } equals new { Id = (Guid?)b0.Id, b0.TenantId } into breeds
                            from b in breeds.DefaultIfEmpty()
                            where a.TenantId == tenant && a.Id == animalId
                            select new { a, f, b }).SingleOrDefaultAsync(ct);
        if (animal is null) return null;
        var item = new AnimalListItem(animal.a.Id, animal.a.FarmerId, animal.f.FarmerCode, animal.f.FullName,
            animal.a.AnimalTagNumber, animal.a.Species, animal.b?.BreedName, animal.a.Sex, animal.a.DateOfBirth,
            animal.a.IsDateOfBirthEstimated, animal.a.Status, animal.a.IsActive);
        var ids = await Db.AnimalIdentifications.AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.Type)
            .Select(x => new AnimalIdentificationDetails(x.Id, x.Type, x.Value, x.Issuer, x.IsPrimary, x.IssuedOn, x.ExpiresOn)).ToListAsync(ct);
        var health = await GetHealthDetailsAsync(tenant, animalId, ct);
        var withdrawals = await GetWithdrawalDetailsAsync(tenant, animalId, activeOnly: true, ct);
        var historyRows = await Db.AnimalOwnershipHistory.AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.RecordedAtUtc).Select(x => new AnimalHistoryItem(x.RecordedAtUtc,
                x.ChangeType.ToString(), x.Reason, x.RecordedBy)).ToListAsync(ct);
        var auditRows = await GetHistoryAsync(tenant, "Animal", animalId, ct);
        var history = historyRows.Concat(auditRows.Select(x => new AnimalHistoryItem(x.Timestamp, x.Action, x.Details ?? "", x.PerformedBy)))
            .OrderByDescending(x => x.AtUtc).ToArray();
        return new(item, ids, health, withdrawals, history, Convert.ToBase64String(animal.a.RowVersion));
    }

    public async Task<AnimalListItem> RegisterAnimalAsync(AnimalRegistrationRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageAnimals, ct);
        var actor = RequireUserId();
        ValidateSpeciesSex(request.Species, request.Sex);
        var tag = CleanRequired(request.AnimalTagNumber, 64, "Animal tag is required.");
        var normalizedTag = Normalize(tag);
        var farmer = await Db.Farmers.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.FarmerId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active farmer in this dairy.");
        if (request.BreedId.HasValue && !await Db.AnimalBreeds.AnyAsync(x => x.TenantId == tenant && x.Id == request.BreedId
                && x.Species == request.Species && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active breed for this animal species.");
        if (request.DateOfBirth.HasValue && request.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new OperationalOperationException("Date of birth cannot be in the future.");
        if (request.AcquisitionDate.HasValue && request.AcquisitionDate > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new OperationalOperationException("Acquisition date cannot be in the future.");
        if (await Db.Animals.AnyAsync(x => x.TenantId == tenant && x.NormalizedTagNumber == normalizedTag && x.IsActive, ct))
            throw new OperationalOperationException("An active animal already uses this tag in the dairy.");
        var now = DateTimeOffset.UtcNow;
        var animal = new Animal { TenantId = tenant, FarmerId = farmer.Id, BreedId = request.BreedId, AnimalTagNumber = tag,
            NormalizedTagNumber = normalizedTag, Species = request.Species, Sex = request.Sex, DateOfBirth = request.DateOfBirth,
            IsDateOfBirthEstimated = request.IsDateOfBirthEstimated, AcquisitionDate = request.AcquisitionDate,
            Notes = CleanOptional(request.Notes), CreatedBy = actor, CreatedAtUtc = now };
        SetNewVersion(animal);
        Db.Animals.Add(animal);
        foreach (var input in request.Identifications ?? [])
        {
            ValidateIdentification(input);
            var value = input.Value.Trim(); var normalized = Normalize(value);
            if (await Db.AnimalIdentifications.AnyAsync(x => x.TenantId == tenant && x.Type == input.Type && x.NormalizedValue == normalized, ct))
                throw new OperationalOperationException("This animal identification is already registered in this dairy.");
            Db.AnimalIdentifications.Add(new AnimalIdentification { TenantId = tenant, AnimalId = animal.Id, Type = input.Type,
                Value = value, NormalizedValue = normalized, Issuer = CleanOptional(input.Issuer), IsPrimary = input.IsPrimary,
                CreatedBy = actor, CreatedAtUtc = now });
        }
        Db.AnimalOwnershipHistory.Add(new AnimalOwnershipHistory { TenantId = tenant, AnimalId = animal.Id, NewFarmerId = farmer.Id,
            ChangeType = AnimalOwnershipChangeType.Registered, EffectiveDate = request.AcquisitionDate ?? DateOnly.FromDateTime(now.UtcDateTime),
            Reason = "Animal registered", RecordedBy = actor, RecordedAtUtc = now });
        AddAudit(tenant, "Animal", animal.Id, "Registered", actor, $"{animal.Species} tag {tag}; farmer {farmer.FarmerCode}.");
        await Db.SaveChangesAsync(ct);
        return await GetListItemAsync(tenant, animal.Id, ct);
    }

    public async Task<AnimalPhotoDetails> AddAnimalPhotoAsync(Guid animalId, string contentType, byte[] content, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageAnimals, ct);
        var animal = await RequireAnimalAsync(tenant, animalId, ct);
        var actor = RequireUserId();
        if (content.Length is < 1 or > 10_485_760)
            throw new OperationalOperationException("Animal photo must be between 1 byte and 10 MB.");
        contentType = contentType.Trim().ToLowerInvariant();
        var valid = contentType switch
        {
            "image/jpeg" => content.Length >= 3 && content[0] == 0xff && content[1] == 0xd8 && content[2] == 0xff,
            "image/png" => content.Length >= 8 && content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            _ => false
        };
        if (!valid) throw new OperationalOperationException("Only valid JPEG or PNG animal photos are accepted.");
        var id = Guid.NewGuid();
        var key = await artifactStorage.StoreAsync(tenant, id, content, ct);
        try
        {
            var photo = new AnimalPhoto { Id = id, TenantId = tenant, AnimalId = animal.Id, StorageKey = key,
                ContentType = contentType, Sha256 = Convert.ToHexString(SHA256.HashData(content)),
                LengthBytes = content.LongLength, UploadedBy = actor, UploadedAtUtc = DateTimeOffset.UtcNow };
            Db.AnimalPhotos.Add(photo);
            AddAudit(tenant, "AnimalPhoto", photo.Id, "Uploaded", actor, $"Animal {animal.Id}; {contentType}; {content.LongLength} bytes.");
            await Db.SaveChangesAsync(ct);
            return new(photo.Id, photo.AnimalId, photo.ContentType, photo.Sha256, photo.LengthBytes, photo.UploadedAtUtc);
        }
        catch
        {
            await artifactStorage.DeleteAsync(key, CancellationToken.None);
            throw;
        }
    }

    public async Task<AnimalHealthAttachmentContent?> GetAnimalPhotoAsync(Guid photoId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var row = await Db.AnimalPhotos.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == photoId)
            .Select(x => new { x.StorageKey, x.ContentType }).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        var content = await artifactStorage.ReadAsync(row.StorageKey, ct);
        return content is null ? null : new AnimalHealthAttachmentContent(row.ContentType, content);
    }

    public async Task<IReadOnlyList<AnimalPhotoDetails>> GetAnimalPhotosAsync(Guid animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        if (!await Db.Animals.AnyAsync(x => x.TenantId == tenant && x.Id == animalId, ct))
            throw new OperationalOperationException("Animal was not found in this dairy.");
        return await Db.AnimalPhotos.AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.UploadedAtUtc).Select(x => new AnimalPhotoDetails(x.Id, x.AnimalId,
                x.ContentType, x.Sha256, x.LengthBytes, x.UploadedAtUtc)).ToListAsync(ct);
    }

    public async Task TransferAnimalAsync(Guid animalId, AnimalOwnershipTransferRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageAnimals, ct);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A transfer request key is required.");
        if (await Db.AnimalOwnershipHistory.AnyAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct)) return;
        var animal = await Db.Animals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == animalId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Active animal was not found.");
        var farmer = await Db.Farmers.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.NewFarmerId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active receiving farmer in this dairy.");
        if (animal.FarmerId == farmer.Id) throw new OperationalOperationException("The animal already belongs to this farmer.");
        CheckVersion(request.ExpectedVersion, animal.RowVersion);
        var previous = animal.FarmerId; animal.FarmerId = farmer.Id; animal.UpdatedAtUtc = DateTimeOffset.UtcNow; animal.UpdatedBy = actor;
        Db.AnimalOwnershipHistory.Add(new AnimalOwnershipHistory { TenantId = tenant, AnimalId = animal.Id, PreviousFarmerId = previous,
            NewFarmerId = farmer.Id, ChangeType = AnimalOwnershipChangeType.Transfer, EffectiveDate = request.EffectiveDate,
            Reason = request.Reason.Trim(), RecordedBy = actor, IdempotencyKey = request.IdempotencyKey });
        SetNewVersion(animal); AddAudit(tenant, "Animal", animal.Id, "OwnershipTransferred", actor, $"Farmer {previous} → {farmer.Id}: {request.Reason.Trim()}");
        await Db.SaveChangesAsync(ct);
    }

    public async Task ChangeAnimalStatusAsync(Guid animalId, AnimalStatusChangeRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageAnimals, ct);
        var actor = RequireUserId();
        if (!Enum.IsDefined(request.Status) || request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Choose a valid animal status and request key.");
        if (await Db.AnimalOwnershipHistory.AnyAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct)) return;
        var animal = await Db.Animals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == animalId, ct)
            ?? throw new OperationalOperationException("Animal was not found.");
        CheckVersion(request.ExpectedVersion, animal.RowVersion);
        var prior = animal.Status; animal.Status = request.Status;
        animal.IsActive = request.Status == AnimalStatus.Active;
        animal.UpdatedAtUtc = DateTimeOffset.UtcNow; animal.UpdatedBy = actor; SetNewVersion(animal);
        var type = request.Status switch { AnimalStatus.Sold => AnimalOwnershipChangeType.Sold, AnimalStatus.Deceased => AnimalOwnershipChangeType.Deceased,
            AnimalStatus.Transferred => AnimalOwnershipChangeType.Transfer, AnimalStatus.Inactive => AnimalOwnershipChangeType.Deactivated,
            _ => AnimalOwnershipChangeType.Reactivated };
        Db.AnimalOwnershipHistory.Add(new AnimalOwnershipHistory { TenantId = tenant, AnimalId = animal.Id, PreviousFarmerId = animal.FarmerId,
            NewFarmerId = request.Status is AnimalStatus.Sold or AnimalStatus.Deceased ? null : animal.FarmerId, ChangeType = type,
            EffectiveDate = request.EffectiveDate, Reason = request.Reason.Trim(), RecordedBy = actor, IdempotencyKey = request.IdempotencyKey });
        AddAudit(tenant, "Animal", animal.Id, "StatusChanged", actor, $"{prior} → {animal.Status}: {request.Reason.Trim()}");
        await Db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AnimalBreed>> GetBreedsAsync(AnimalSpecies? species, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var query = Db.AnimalBreeds.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive);
        if (species.HasValue) query = query.Where(x => x.Species == species.Value);
        return await query.OrderBy(x => x.Species).ThenBy(x => x.BreedName).ToListAsync(ct);
    }

    public async Task<AnimalBreed> CreateBreedAsync(AnimalBreedRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageAnimals, ct);
        var actor = RequireUserId();
        if (!Enum.IsDefined(request.Species)) throw new OperationalOperationException("Choose Cow or Buffalo.");
        var name = CleanRequired(request.BreedName, 100, "Breed name is required.");
        if (await Db.AnimalBreeds.AnyAsync(x => x.TenantId == tenant && x.Species == request.Species && x.BreedName == name, ct))
            throw new OperationalOperationException("This breed is already listed for the species.");
        var breed = new AnimalBreed { TenantId = tenant, Species = request.Species, BreedName = name,
            Code = CleanOptional(request.Code), CreatedBy = actor };
        Db.AnimalBreeds.Add(breed); AddAudit(tenant, "AnimalBreed", breed.Id, "Created", actor, name);
        await Db.SaveChangesAsync(ct); return breed;
    }

    public async Task<VeterinaryProfessional> RegisterVeterinaryProfessionalAsync(VeterinaryProfessionalRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageHealthRecords, ct);
        var actor = RequireUserId();
        var user = await users.Users.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.ApplicationUserId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active user in this dairy.");
        if (!await users.IsInRoleAsync(user, DairyRoles.Veterinarian))
            throw new OperationalOperationException("The user must first be assigned the Veterinarian role.");
        if (await Db.VeterinaryProfessionals.AnyAsync(x => x.TenantId == tenant && x.ApplicationUserId == user.Id, ct))
            throw new OperationalOperationException("This user already has a veterinary credential record.");
        var professional = new VeterinaryProfessional { TenantId = tenant, ApplicationUserId = user.Id,
            RegistrationNumber = CleanRequired(request.RegistrationNumber, 80, "Veterinary registration number is required."),
            IssuingAuthority = CleanRequired(request.IssuingAuthority, 160, "Issuing authority is required."),
            CredentialValidUntil = request.CredentialValidUntil, Status = VeterinaryCredentialStatus.Pending,
            CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        SetNewVersion(professional); Db.VeterinaryProfessionals.Add(professional);
        AddAudit(tenant, "VeterinaryProfessional", professional.Id, "CredentialSubmitted", actor, user.Id);
        await Db.SaveChangesAsync(ct); return professional;
    }

    public async Task<IReadOnlyList<VeterinaryProfessionalDetails>> GetVeterinaryProfessionalsAsync(CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageHealthRecords, ct);
        return await (from vet in Db.VeterinaryProfessionals.AsNoTracking()
                      join user in Db.Users.AsNoTracking() on vet.ApplicationUserId equals user.Id
                      where vet.TenantId == tenant
                      orderby vet.Status, user.FullName
                      select new VeterinaryProfessionalDetails(vet.Id, vet.ApplicationUserId, user.FullName,
                          user.Email ?? "", vet.RegistrationNumber, vet.IssuingAuthority, vet.CredentialValidUntil,
                          vet.Status, Convert.ToBase64String(vet.RowVersion))).ToListAsync(ct);
    }

    public async Task ReviewVeterinaryCredentialAsync(Guid professionalId, VeterinaryCredentialReviewRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner may verify professional credentials.");
        var professional = await Db.VeterinaryProfessionals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == professionalId, ct)
            ?? throw new OperationalOperationException("Veterinary credential was not found.");
        CheckVersion(request.ExpectedVersion, professional.RowVersion);
        if (professional.Status is VeterinaryCredentialStatus.Revoked or VeterinaryCredentialStatus.Suspended)
            throw new OperationalOperationException("A revoked or suspended credential cannot be approved from this screen.");
        professional.Status = request.Approve ? VeterinaryCredentialStatus.Verified : VeterinaryCredentialStatus.Revoked;
        professional.VerifiedBy = actor; professional.VerifiedAtUtc = DateTimeOffset.UtcNow; SetNewVersion(professional);
        AddAudit(tenant, "VeterinaryProfessional", professional.Id, request.Approve ? "CredentialVerified" : "CredentialRejected", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct);
    }

    public async Task<LivestockPage<AnimalHealthRecordDetails>> GetHealthRecordsAsync(Guid? animalId, int page, int pageSize, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.AnimalHealthRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) query = query.Where(x => x.AnimalId == animalId.Value);
        var total = await query.CountAsync(ct);
        var ids = await query.OrderByDescending(x => x.VisitDate).ThenByDescending(x => x.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(x => x.AnimalId).Distinct().ToListAsync(ct);
        var rows = new List<AnimalHealthRecordDetails>();
        foreach (var id in ids) rows.AddRange(await GetHealthDetailsAsync(tenant, id, ct));
        return new(rows.OrderByDescending(x => x.VisitDate).Take(pageSize).ToArray(), page, pageSize, total);
    }

    public async Task<AnimalHealthRecordDetails> CreateHealthRecordAsync(AnimalHealthRecordRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockRecordHealthObservation, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        var hasClinicalContent = !string.IsNullOrWhiteSpace(request.ClinicalObservations) || !string.IsNullOrWhiteSpace(request.Diagnosis)
            || !string.IsNullOrWhiteSpace(request.TreatmentPlan);
        Guid? vetId = null;
        if (hasClinicalContent)
        {
            if (!TenantContext.IsVeterinarian || !request.VeterinaryProfessionalId.HasValue)
                throw new UnauthorizedAccessException("Only the verified treating veterinarian can enter clinical diagnosis or treatment plan details.");
            await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId.Value, actor, ct);
            vetId = request.VeterinaryProfessionalId;
        }
        else if (request.VeterinaryProfessionalId.HasValue)
            throw new OperationalOperationException("A veterinarian can be attached only when that professional entered the clinical content.");
        var row = new AnimalHealthRecord { TenantId = tenant, AnimalId = animal.Id, VisitDate = request.VisitDate,
            FarmerReportedSymptoms = CleanOptional(request.FarmerReportedSymptoms), ClinicalObservations = CleanOptional(request.ClinicalObservations),
            Diagnosis = CleanOptional(request.Diagnosis), TreatmentPlan = CleanOptional(request.TreatmentPlan), VeterinaryProfessionalId = vetId,
            FollowUpDate = request.FollowUpDate, Notes = CleanOptional(request.Notes), Status = AnimalHealthRecordStatus.Draft,
            CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        SetNewVersion(row); Db.AnimalHealthRecords.Add(row);
        AddAudit(tenant, "AnimalHealthRecord", row.Id, "DraftCreated", actor, $"Animal {animal.AnimalTagNumber}; visit {request.VisitDate:yyyy-MM-dd}.");
        await Db.SaveChangesAsync(ct); return await GetHealthRecordDetailsAsync(tenant, row, ct);
    }

    public async Task<AnimalHealthRecordDetails> ConfirmClinicalRecordAsync(Guid recordId,
        AnimalClinicalConfirmationRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (!TenantContext.IsVeterinarian || !await permissions.HasAsync(TenantMilkCollectionPermission.LivestockConfirmClinicalRecord, ct))
            throw new UnauthorizedAccessException("Clinical confirmation requires the Veterinarian role and its explicit tenant permission.");
        var record = await Db.AnimalHealthRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == recordId, ct)
            ?? throw new OperationalOperationException("Health record was not found.");
        if (record.Status != AnimalHealthRecordStatus.Draft) throw new OperationalOperationException("Only an unconfirmed draft can be clinically confirmed.");
        CheckVersion(request.ExpectedVersion, record.RowVersion);
        var vet = await Db.VeterinaryProfessionals.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.ApplicationUserId == actor && x.Status == VeterinaryCredentialStatus.Verified
            && (!x.CredentialValidUntil.HasValue || x.CredentialValidUntil.Value >= DateOnly.FromDateTime(DateTime.UtcNow)), ct)
            ?? throw new UnauthorizedAccessException("This login has no current verified veterinary credential in this dairy.");
        record.VeterinaryProfessionalId = vet.Id; record.ConfirmedBy = actor; record.ConfirmedAtUtc = DateTimeOffset.UtcNow;
        record.Status = AnimalHealthRecordStatus.Confirmed; SetNewVersion(record);
        AddAudit(tenant, "AnimalHealthRecord", record.Id, "ClinicalRecordConfirmed", actor, request.ConfirmationNote.Trim());
        await Db.SaveChangesAsync(ct); return await GetHealthRecordDetailsAsync(tenant, record, ct);
    }

    public async Task RecordAmendmentAsync(AnimalHealthAmendmentRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageHealthRecords, ct);
        var actor = RequireUserId();
        var record = await Db.AnimalHealthRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.HealthRecordId, ct)
            ?? throw new OperationalOperationException("Health record was not found.");
        AnimalHealthAmendmentValues proposed;
        try { proposed = JsonSerializer.Deserialize<AnimalHealthAmendmentValues>(request.ProposedValuesJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })
            ?? throw new JsonException(); }
        catch (JsonException) { throw new OperationalOperationException("Proposed values must be valid amendment JSON using the supported health-record fields."); }
        ValidateAmendmentValues(proposed);
        var original = JsonSerializer.Serialize(new { record.VisitDate, record.FarmerReportedSymptoms, record.ClinicalObservations,
            record.Diagnosis, record.TreatmentPlan, record.FollowUpDate, record.Notes, record.Status });
        var amendment = new AnimalHealthAmendment { TenantId = tenant, AnimalHealthRecordId = record.Id,
            Reason = CleanRequired(request.Reason, 500, "An amendment reason is required."), OriginalValuesJson = original,
            ProposedValuesJson = JsonSerializer.Serialize(proposed), OriginalRecordVersion = Convert.ToBase64String(record.RowVersion),
            RequestedBy = actor, RequestedAtUtc = DateTimeOffset.UtcNow };
        SetNewVersion(amendment); Db.AnimalHealthAmendments.Add(amendment);
        AddAudit(tenant, "AnimalHealthRecord", record.Id, "AmendmentRequested", actor, amendment.Reason);
        await Db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AnimalHealthAmendmentDetails>> GetHealthAmendmentsAsync(bool pendingOnly, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageHealthRecords, ct);
        var query = from amendment in Db.AnimalHealthAmendments.AsNoTracking()
                    join record in Db.AnimalHealthRecords.AsNoTracking() on new { Id = amendment.AnimalHealthRecordId, amendment.TenantId } equals new { record.Id, record.TenantId }
                    join animal in Db.Animals.AsNoTracking() on new { Id = record.AnimalId, record.TenantId } equals new { animal.Id, animal.TenantId }
                    where amendment.TenantId == tenant
                    select new AnimalHealthAmendmentDetails(amendment.Id, record.Id, animal.Id, animal.AnimalTagNumber,
                        amendment.Reason, amendment.OriginalValuesJson, amendment.ProposedValuesJson, amendment.RequestedBy,
                        amendment.RequestedAtUtc, amendment.Approved, amendment.ReviewNote,
                        Convert.ToBase64String(amendment.RowVersion), amendment.OriginalRecordVersion);
        if (pendingOnly) query = query.Where(x => x.Approved == null);
        return await query.OrderBy(x => x.Approved).ThenByDescending(x => x.RequestedAtUtc).Take(200).ToListAsync(ct);
    }

    public async Task ReviewHealthAmendmentAsync(Guid amendmentId, AnimalHealthAmendmentReviewRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (!TenantContext.IsVeterinarian || !await permissions.HasAsync(TenantMilkCollectionPermission.LivestockConfirmClinicalRecord, ct))
            throw new UnauthorizedAccessException("Health record amendments require a verified veterinarian with explicit clinical confirmation permission.");
        var vet = await RequireVerifiedCurrentVeterinarianAsync(tenant, actor, ct);
        var amendment = await Db.AnimalHealthAmendments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == amendmentId, ct)
            ?? throw new OperationalOperationException("Health amendment request was not found.");
        CheckVersion(request.ExpectedVersion, amendment.RowVersion);
        if (amendment.Approved.HasValue) throw new OperationalOperationException("This amendment request has already been reviewed.");
        var record = await Db.AnimalHealthRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == amendment.AnimalHealthRecordId, ct)
            ?? throw new OperationalOperationException("The source health record was not found.");
        CheckVersion(amendment.OriginalRecordVersion, record.RowVersion);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 1000)
            throw new OperationalOperationException("Add a review reason of at most 1000 characters.");
        if (request.Approve)
        {
            var values = JsonSerializer.Deserialize<AnimalHealthAmendmentValues>(amendment.ProposedValuesJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })
                ?? throw new OperationalOperationException("The proposed amendment values are invalid.");
            ValidateAmendmentValues(values);
            record.VisitDate = values.VisitDate; record.FarmerReportedSymptoms = CleanOptional(values.FarmerReportedSymptoms);
            record.ClinicalObservations = CleanOptional(values.ClinicalObservations); record.Diagnosis = CleanOptional(values.Diagnosis);
            record.TreatmentPlan = CleanOptional(values.TreatmentPlan); record.FollowUpDate = values.FollowUpDate;
            record.Notes = CleanOptional(values.Notes); SetNewVersion(record);
            AddAudit(tenant, "AnimalHealthRecord", record.Id, "AuthorizedAmendmentApplied", actor,
                $"Amendment {amendment.Id}; veterinarian {vet.RegistrationNumber}; {request.Reason.Trim()}.");
        }
        amendment.Approved = request.Approve; amendment.ReviewedBy = actor; amendment.ReviewedAtUtc = DateTimeOffset.UtcNow;
        amendment.ReviewNote = request.Reason.Trim(); SetNewVersion(amendment);
        AddAudit(tenant, "AnimalHealthAmendment", amendment.Id, request.Approve ? "Approved" : "Rejected", actor,
            $"Veterinarian {vet.RegistrationNumber}; {request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct);
    }

    public async Task<AnimalHealthAttachmentDetails> AddHealthAttachmentAsync(Guid healthRecordId, string contentType, byte[] content, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageHealthRecords, ct);
        var actor = RequireUserId();
        var record = await Db.AnimalHealthRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == healthRecordId, ct)
            ?? throw new OperationalOperationException("Health record was not found in this dairy.");
        if (content.Length is < 1 or > 10_485_760) throw new OperationalOperationException("Attachment must be between 1 byte and 10 MB.");
        contentType = contentType.Trim().ToLowerInvariant();
        var valid = contentType switch
        {
            "image/jpeg" => content.Length >= 3 && content[0] == 0xff && content[1] == 0xd8 && content[2] == 0xff,
            "image/png" => content.Length >= 8 && content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "application/pdf" => content.Length >= 5 && System.Text.Encoding.ASCII.GetString(content, 0, 5) == "%PDF-",
            _ => false
        };
        if (!valid) throw new OperationalOperationException("Only valid JPEG, PNG or PDF attachments are accepted.");
        var id = Guid.NewGuid(); var key = await artifactStorage.StoreAsync(tenant, id, content, ct);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var row = new AnimalHealthAttachment { Id = id, TenantId = tenant, AnimalHealthRecordId = record.Id,
                StorageKey = key, ContentType = contentType, Sha256 = Convert.ToHexString(SHA256.HashData(content)),
                LengthBytes = content.LongLength, UploadedBy = actor, UploadedAtUtc = now };
            Db.AnimalHealthAttachments.Add(row);
            AddAudit(tenant, "AnimalHealthAttachment", row.Id, "Uploaded", actor, $"Health record {record.Id}; {contentType}; {content.LongLength} bytes.");
            await Db.SaveChangesAsync(ct);
            return new(row.Id, row.AnimalHealthRecordId, row.ContentType, row.Sha256, row.LengthBytes, row.UploadedAtUtc);
        }
        catch { await artifactStorage.DeleteAsync(key, CancellationToken.None); throw; }
    }

    public async Task<AnimalHealthAttachmentContent?> GetHealthAttachmentAsync(Guid attachmentId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var row = await (from attachment in Db.AnimalHealthAttachments.AsNoTracking()
                         join record in Db.AnimalHealthRecords.AsNoTracking() on new { Id = attachment.AnimalHealthRecordId, attachment.TenantId } equals new { record.Id, record.TenantId }
                         where attachment.Id == attachmentId && attachment.TenantId == tenant
                         select new { attachment.StorageKey, attachment.ContentType }).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        var content = await artifactStorage.ReadAsync(row.StorageKey, ct);
        return content is null ? null : new AnimalHealthAttachmentContent(row.ContentType, content);
    }

    public async Task<IReadOnlyList<AnimalHealthAttachmentDetails>> GetHealthAttachmentsAsync(Guid healthRecordId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        if (!await Db.AnimalHealthRecords.AnyAsync(x => x.TenantId == tenant && x.Id == healthRecordId, ct))
            throw new OperationalOperationException("Health record was not found in this dairy.");
        return await Db.AnimalHealthAttachments.AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalHealthRecordId == healthRecordId)
            .OrderByDescending(x => x.UploadedAtUtc).Select(x => new AnimalHealthAttachmentDetails(x.Id, x.AnimalHealthRecordId,
                x.ContentType, x.Sha256, x.LengthBytes, x.UploadedAtUtc)).ToListAsync(ct);
    }

    public async Task<AnimalCareSchedule> CreateCareScheduleAsync(AnimalCareScheduleRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageSchedules, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (!Enum.IsDefined(request.Type) || request.ReminderLeadDays is < 0 or > 365) throw new OperationalOperationException("Care schedule values are invalid.");
        if (request.ApprovedByVeterinarianId.HasValue) await RequireVerifiedVeterinarianAsync(tenant, request.ApprovedByVeterinarianId.Value, null, ct);
        var row = new AnimalCareSchedule { TenantId = tenant, AnimalId = animal.Id, Type = request.Type,
            CareName = CleanRequired(request.CareName, 120, "Schedule name is required."), NextDueDate = request.NextDueDate,
            ReminderLeadDays = request.ReminderLeadDays, ApprovedByVeterinarianId = request.ApprovedByVeterinarianId,
            CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        SetNewVersion(row); Db.AnimalCareSchedules.Add(row); AddAudit(tenant, "AnimalCareSchedule", row.Id, "Created", actor, row.CareName);
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<AnimalVaccinationRecordDetails>> GetVaccinationsAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalVaccinationRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId);
        return await q.OrderByDescending(x => x.AdministeredOn).Select(x => new AnimalVaccinationRecordDetails(x.Id,
            x.VaccineName, x.BatchNumber, x.AdministeredOn, x.DoseAsPrescribed, x.AdministeredBy, x.NextDueDate)).ToListAsync(ct);
    }

    public async Task<AnimalVaccinationRecordDetails> RecordVaccinationAsync(AnimalVaccinationRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockRecordVaccination, ct);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A vaccination request key is required.");
        var prior = await Db.AnimalVaccinationRecords.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null) return ToVaccinationDetails(prior);
        var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (request.ScheduleId.HasValue && !await Db.AnimalCareSchedules.AnyAsync(x => x.TenantId == tenant && x.Id == request.ScheduleId
                && x.AnimalId == animal.Id && x.Type == AnimalCareScheduleType.Vaccination, ct))
            throw new OperationalOperationException("The vaccination schedule does not belong to this animal.");
        var row = new AnimalVaccinationRecord { TenantId = tenant, AnimalId = animal.Id, ScheduleId = request.ScheduleId,
            VaccineName = CleanRequired(request.VaccineName, 120, "Vaccine name is required."), BatchNumber = CleanOptional(request.BatchNumber),
            AdministeredOn = request.AdministeredOn, DoseAsPrescribed = CleanRequired(request.DoseAsPrescribed, 200, "Record dose exactly as prescribed."),
            AdministeredBy = CleanRequired(request.AdministeredBy, 160, "Administered-by is required."), VeterinaryProfessionalId = request.VeterinaryProfessionalId,
            NextDueDate = request.NextDueDate, Notes = CleanOptional(request.Notes), CreatedBy = actor, IdempotencyKey = request.IdempotencyKey };
        Db.AnimalVaccinationRecords.Add(row);
        if (request.ScheduleId.HasValue)
        {
            var schedule = await Db.AnimalCareSchedules.SingleAsync(x => x.TenantId == tenant && x.Id == request.ScheduleId, ct);
            schedule.NextDueDate = request.NextDueDate ?? schedule.NextDueDate; SetNewVersion(schedule);
        }
        AddAudit(tenant, "AnimalVaccinationRecord", row.Id, "Recorded", actor, $"Animal {animal.AnimalTagNumber}; {row.VaccineName}.");
        await Db.SaveChangesAsync(ct); return ToVaccinationDetails(row);
    }

    public async Task<IReadOnlyList<AnimalDewormingRecordDetails>> GetDewormingAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalDewormingRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId);
        return await q.OrderByDescending(x => x.AdministeredOn).Select(x => new AnimalDewormingRecordDetails(x.Id,
            x.MedicineName, x.DoseAsPrescribed, x.AdministeredOn, x.AdministeredBy, x.NextDueDate)).ToListAsync(ct);
    }

    public async Task<AnimalDewormingRecordDetails> RecordDewormingAsync(AnimalDewormingRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockRecordVaccination, ct);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A deworming request key is required.");
        var prior = await Db.AnimalDewormingRecords.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null) return ToDewormingDetails(prior);
        var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (request.ScheduleId.HasValue && !await Db.AnimalCareSchedules.AnyAsync(x => x.TenantId == tenant && x.Id == request.ScheduleId
                && x.AnimalId == animal.Id && x.Type == AnimalCareScheduleType.Deworming, ct))
            throw new OperationalOperationException("The deworming schedule does not belong to this animal.");
        var row = new AnimalDewormingRecord { TenantId = tenant, AnimalId = animal.Id, ScheduleId = request.ScheduleId,
            MedicineName = CleanRequired(request.MedicineName, 120, "Medicine name is required."),
            DoseAsPrescribed = CleanRequired(request.DoseAsPrescribed, 200, "Record dose exactly as prescribed."),
            AdministeredOn = request.AdministeredOn, AdministeredBy = CleanRequired(request.AdministeredBy, 160, "Administered-by is required."),
            VeterinaryProfessionalId = request.VeterinaryProfessionalId, NextDueDate = request.NextDueDate, Notes = CleanOptional(request.Notes),
            CreatedBy = actor, IdempotencyKey = request.IdempotencyKey };
        Db.AnimalDewormingRecords.Add(row);
        if (request.ScheduleId.HasValue)
        {
            var schedule = await Db.AnimalCareSchedules.SingleAsync(x => x.TenantId == tenant && x.Id == request.ScheduleId, ct);
            schedule.NextDueDate = request.NextDueDate ?? schedule.NextDueDate; SetNewVersion(schedule);
        }
        AddAudit(tenant, "AnimalDewormingRecord", row.Id, "Recorded", actor, $"Animal {animal.AnimalTagNumber}; {row.MedicineName}.");
        await Db.SaveChangesAsync(ct); return ToDewormingDetails(row);
    }

    public async Task<AnimalTreatmentDetails> CreateTreatmentAsync(AnimalTreatmentRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockRecordTreatment, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        await RequireVerifiedVeterinarianAsync(tenant, request.PrescribedByVeterinarianId, null, ct);
        if (request.EndDate.HasValue && request.EndDate < request.StartDate) throw new OperationalOperationException("Treatment end date must follow its start date.");
        if (request.HealthRecordId.HasValue && !await Db.AnimalHealthRecords.AnyAsync(x => x.TenantId == tenant && x.Id == request.HealthRecordId && x.AnimalId == animal.Id, ct))
            throw new OperationalOperationException("Health record does not belong to this animal.");
        var row = new AnimalTreatment { TenantId = tenant, AnimalId = animal.Id, HealthRecordId = request.HealthRecordId,
            PrescribedByVeterinarianId = request.PrescribedByVeterinarianId, TreatmentName = CleanRequired(request.TreatmentName, 160, "Treatment name is required."),
            PrescriptionNotes = CleanRequired(request.PrescriptionNotes, 4000, "Record the veterinarian's prescription instructions."),
            StartDate = request.StartDate, EndDate = request.EndDate, FollowUpDate = request.FollowUpDate,
            CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        SetNewVersion(row); Db.AnimalTreatments.Add(row);
        foreach (var med in request.Medicines ?? [])
        {
            if (med.InventoryProductId.HasValue && med.InventoryQuantityBaseUnits is not > 0)
                throw new OperationalOperationException("Enter a positive inventory base-unit quantity per administration when linking stock.");
            if (med.InventoryProductId.HasValue && !await (from product in Db.InventoryProducts
                    join category in Db.InventoryCategories on new { product.TenantId, Id = product.CategoryId } equals new { category.TenantId, category.Id }
                    where product.TenantId == tenant && product.Id == med.InventoryProductId && product.IsActive && category.IsMedicine
                    select product.Id).AnyAsync(ct))
                throw new OperationalOperationException("The selected inventory product must be active and belong to a medicine category.");
            if (med.InventoryBatchId.HasValue && !await Db.InventoryBatches.AnyAsync(x => x.TenantId == tenant && x.Id == med.InventoryBatchId
                    && x.ProductId == med.InventoryProductId && !x.IsQuarantined, ct))
                throw new OperationalOperationException("The selected medicine batch is unavailable or quarantined.");
            Db.AnimalTreatmentMedicines.Add(new AnimalTreatmentMedicine { TenantId = tenant, TreatmentId = row.Id,
                InventoryProductId = med.InventoryProductId, InventoryBatchId = med.InventoryBatchId,
                MedicineNameSnapshot = CleanRequired(med.MedicineName, 160, "Medicine name is required."),
                DoseAsPrescribed = CleanRequired(med.DoseAsPrescribed, 200, "Record the dose as prescribed."),
                Route = CleanOptional(med.Route), InventoryQuantityBaseUnits = med.InventoryQuantityBaseUnits });
        }
        AddAudit(tenant, "AnimalTreatment", row.Id, "PrescribedTreatmentRecorded", actor, $"Animal {animal.AnimalTagNumber}; {row.TreatmentName}.");
        await Db.SaveChangesAsync(ct); return ToTreatmentDetails(row);
    }

    public async Task<IReadOnlyList<AnimalTreatmentDetails>> GetTreatmentsAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalTreatments.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        return await q.OrderByDescending(x => x.StartDate).Select(x => new AnimalTreatmentDetails(x.Id, x.TreatmentName,
            x.PrescriptionNotes, x.StartDate, x.EndDate, x.FollowUpDate, x.Status)).Take(500).ToListAsync(ct);
    }

    public async Task RecordMedicineAdministrationAsync(AnimalMedicineAdministrationRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockRecordTreatment, ct);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("An administration request key is required.");
        if (await Db.AnimalMedicineAdministrations.AnyAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct)) return;
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var medicine = await Db.AnimalTreatmentMedicines.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.TreatmentMedicineId, ct)
            ?? throw new OperationalOperationException("Treatment medicine was not found.");
        var treatment = await Db.AnimalTreatments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == medicine.TreatmentId, ct)
            ?? throw new OperationalOperationException("Treatment was not found.");
        if (treatment.Status is AnimalTreatmentStatus.Cancelled or AnimalTreatmentStatus.Completed)
            throw new OperationalOperationException("A cancelled or completed treatment cannot receive another administration record.");
        var administration = new AnimalMedicineAdministration { TenantId = tenant, TreatmentMedicineId = medicine.Id,
            AdministeredAtUtc = request.AdministeredAtUtc, AdministeredBy = CleanRequired(request.AdministeredBy, 160, "Administered-by is required."),
            Notes = CleanOptional(request.Notes), IdempotencyKey = request.IdempotencyKey };
        Db.AnimalMedicineAdministrations.Add(administration);
        if (medicine.InventoryProductId.HasValue)
            await inventory.AddAnimalTreatmentDoseIssueAsync(medicine.Id, administration.Id, ct);
        treatment.Status = AnimalTreatmentStatus.InProgress; SetNewVersion(treatment);
        AddAudit(tenant, "AnimalTreatment", treatment.Id, "MedicineAdministrationRecorded", actor, medicine.MedicineNameSnapshot);
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<MilkWithdrawalDetails>> GetWithdrawalRestrictionsAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        return await GetWithdrawalDetailsAsync(tenant, animalId, activeOnly: false, ct);
    }

    public async Task<MilkWithdrawalDetails> CreateWithdrawalRestrictionAsync(MilkWithdrawalRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageWithdrawal, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (request.RestrictionEndAtUtc <= request.RestrictionStartAtUtc) throw new OperationalOperationException("Withdrawal end time must follow the start time.");
        var treatment = await Db.AnimalTreatments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.TreatmentId && x.AnimalId == animal.Id, ct)
            ?? throw new OperationalOperationException("Treatment does not belong to this animal.");
        var vet = await RequireVerifiedVeterinarianAsync(tenant, request.PrescribedByVeterinarianId, null, ct);
        var restriction = new MilkWithdrawalRestriction { TenantId = tenant, AnimalId = animal.Id, TreatmentId = treatment.Id,
            RestrictionStartAtUtc = request.RestrictionStartAtUtc.ToUniversalTime(), RestrictionEndAtUtc = request.RestrictionEndAtUtc.ToUniversalTime(),
            Reason = CleanRequired(request.Reason, 1000, "Record the veterinary withdrawal instructions."), PrescribedByVeterinarianId = vet.Id,
            Status = MilkWithdrawalStatus.Active, CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        SetNewVersion(restriction); Db.MilkWithdrawalRestrictions.Add(restriction);
        // Date-level collection records do not identify a safe milking time, so overlapping day records are held conservatively.
        await HoldCollectionsForRestrictionAsync(tenant, restriction, restriction.RestrictionStartAtUtc,
            restriction.RestrictionEndAtUtc, actor, ct);
        Db.MilkWithdrawalReviews.Add(new MilkWithdrawalReview { TenantId = tenant, RestrictionId = restriction.Id,
            Type = MilkWithdrawalReviewType.Reopened, Reason = "Withdrawal restriction recorded from veterinary instructions.",
            VeterinaryProfessionalId = vet.Id, ReviewedBy = actor, ReviewedAtUtc = DateTimeOffset.UtcNow });
        AddAudit(tenant, "MilkWithdrawalRestriction", restriction.Id, "RestrictionCreated", actor,
            $"Animal {animal.AnimalTagNumber}; {restriction.RestrictionStartAtUtc:O}–{restriction.RestrictionEndAtUtc:O}.");
        await Db.SaveChangesAsync(ct);
        return (await GetWithdrawalDetailsAsync(tenant, animal.Id, false, ct)).Single(x => x.Id == restriction.Id);
    }

    public async Task ReviewWithdrawalRestrictionAsync(Guid restrictionId, MilkWithdrawalReviewRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var restriction = await Db.MilkWithdrawalRestrictions.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == restrictionId, ct)
            ?? throw new OperationalOperationException("Withdrawal restriction was not found.");
        CheckVersion(request.ExpectedVersion, restriction.RowVersion);
        var vet = await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId, actor, ct);
        var permission = request.Type == MilkWithdrawalReviewType.Cleared
            ? TenantMilkCollectionPermission.LivestockClearWithdrawal : TenantMilkCollectionPermission.LivestockManageWithdrawal;
        if (!await permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException("Withdrawal review requires a separate explicit veterinary permission.");
        var oldEnd = restriction.RestrictionEndAtUtc;
        if (request.Type == MilkWithdrawalReviewType.Extended)
        {
            if (!request.NewEndAtUtc.HasValue || request.NewEndAtUtc <= oldEnd)
                throw new OperationalOperationException("An extension must move the end time later than the current restriction.");
            restriction.RestrictionEndAtUtc = request.NewEndAtUtc.Value.ToUniversalTime(); restriction.Status = MilkWithdrawalStatus.Active;
        }
        else if (request.Type == MilkWithdrawalReviewType.Cleared)
        {
            restriction.Status = MilkWithdrawalStatus.Cleared;
        }
        else if (request.Type == MilkWithdrawalReviewType.Reopened)
        {
            restriction.Status = MilkWithdrawalStatus.Active;
        }
        else if (request.Type == MilkWithdrawalReviewType.SegregationRecorded)
        {
            if (string.IsNullOrWhiteSpace(request.Reason)) throw new OperationalOperationException("Describe the segregation evidence.");
        }
        else throw new OperationalOperationException("This review type cannot be applied.");
        SetNewVersion(restriction);
        if (request.Type is MilkWithdrawalReviewType.Extended or MilkWithdrawalReviewType.Reopened)
        {
            var from = request.Type == MilkWithdrawalReviewType.Extended ? oldEnd : restriction.RestrictionStartAtUtc;
            await HoldCollectionsForRestrictionAsync(tenant, restriction, from, restriction.RestrictionEndAtUtc, actor, ct);
        }
        Db.MilkWithdrawalReviews.Add(new MilkWithdrawalReview { TenantId = tenant, RestrictionId = restriction.Id,
            Type = request.Type, PreviousEndAtUtc = oldEnd, NewEndAtUtc = restriction.RestrictionEndAtUtc,
            Reason = request.Reason.Trim(), VeterinaryProfessionalId = vet.Id, ReviewedBy = actor, ReviewedAtUtc = DateTimeOffset.UtcNow });
        AddAudit(tenant, "MilkWithdrawalRestriction", restriction.Id, request.Type.ToString(), actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct);
    }

    private async Task HoldCollectionsForRestrictionAsync(Guid tenant, MilkWithdrawalRestriction restriction,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, string actor, CancellationToken ct)
    {
        var animal = await RequireAnimalAsync(tenant, restriction.AnimalId, ct);
        var fromDate = DateOnly.FromDateTime(fromUtc.UtcDateTime).AddDays(-1);
        var toDate = DateOnly.FromDateTime(toUtc.UtcDateTime).AddDays(1);
        var collections = await Db.MilkCollections.Where(x => x.TenantId == tenant && x.FarmerId == animal.FarmerId
            && x.CollectionDate >= fromDate && x.CollectionDate <= toDate).ToListAsync(ct);
        foreach (var collection in collections)
        {
            var declaration = await Db.RestrictedMilkDeclarations.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.MilkCollectionId == collection.Id, ct);
            var contribution = await Db.AnimalMilkProductionRecords.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.MilkCollectionId == collection.Id && x.AnimalId == animal.Id, ct);
            if (declaration?.SourceStatus == AnimalMilkSourceStatus.KnownAnimalContributions
                && declaration.AnimalAllocationComplete && contribution is null) continue;
            var quantity = contribution?.QuantityLitres ?? collection.QuantityLitres;
            var estimated = contribution is null;
            var existingLink = await Db.MilkWithdrawalBatchLinks.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.RestrictionId == restriction.Id && x.MilkCollectionId == collection.Id, ct);
            if (existingLink is null)
            {
                existingLink = new MilkWithdrawalBatchLink { TenantId = tenant, RestrictionId = restriction.Id,
                    MilkCollectionId = collection.Id, QuantityLitres = quantity, QuantityIsEstimated = estimated,
                    HoldReason = estimated ? "Restriction was extended/reopened; farmer milk contribution is unknown."
                        : "Restriction was extended/reopened; recorded animal contribution is held.", CreatedAtUtc = DateTimeOffset.UtcNow };
                Db.MilkWithdrawalBatchLinks.Add(existingLink);
            }
            if (declaration is null)
            {
                declaration = new RestrictedMilkDeclaration { TenantId = tenant, MilkCollectionId = collection.Id,
                    SourceStatus = AnimalMilkSourceStatus.MixedUnknown, DeclaredBy = actor, DeclaredAtUtc = DateTimeOffset.UtcNow,
                    AnimalAllocationComplete = false, Notes = "Animal contribution data was unavailable when the withdrawal period changed." };
                Db.RestrictedMilkDeclarations.Add(declaration);
            }
            if (!collection.IsWithdrawalHold) declaration.PreWithdrawalReviewReasons = collection.ReviewReasons;
            declaration.ReviewStatus = RestrictedMilkReviewStatus.Pending;
            declaration.ReviewReason = null; declaration.ReviewedAtUtc = null; declaration.ReviewedBy = null;
            collection.IsWithdrawalHold = true; collection.CollectionStatus = MilkCollectionStatus.RequiresReview;
            collection.ReviewReasons = JoinReason(collection.ReviewReasons, "Withdrawal restriction was extended or reopened; veterinary review is required.");
            var sources = await Db.MilkBatchSources.Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id).ToListAsync(ct);
            foreach (var source in sources)
            {
                existingLink.MilkBatchId = source.BatchId;
                var batch = await Db.MilkBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == source.BatchId, ct);
                if (batch is not null) batch.QualityStatus = MilkBatchQualityStatus.Quarantined;
            }
        }
    }

    public async Task ReviewRestrictedMilkCollectionAsync(Guid collectionId,
        RestrictedMilkCollectionReviewRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (!TenantContext.IsVeterinarian || !await permissions.HasAsync(TenantMilkCollectionPermission.LivestockClearWithdrawal, ct))
            throw new UnauthorizedAccessException("Restricted milk review requires a verified veterinarian with the explicit clearance permission.");
        var declaration = await Db.RestrictedMilkDeclarations.SingleOrDefaultAsync(x => x.TenantId == tenant && x.MilkCollectionId == collectionId, ct)
            ?? throw new OperationalOperationException("This collection has no livestock source declaration.");
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == collectionId, ct)
            ?? throw new OperationalOperationException("Collection was not found.");
        CheckVersion(request.ExpectedVersion, declaration.RowVersion);
        var vet = await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId, actor, ct);
        if (!Enum.IsDefined(request.Status) || string.IsNullOrWhiteSpace(request.Reason))
            throw new OperationalOperationException("Select a review outcome and document the veterinary decision.");
        if (request.Status == RestrictedMilkReviewStatus.ClearedByVeterinarian)
        {
            var uncleared = await (from link in Db.MilkWithdrawalBatchLinks
                join restriction in Db.MilkWithdrawalRestrictions on new { Id = link.RestrictionId, link.TenantId } equals new { restriction.Id, restriction.TenantId }
                where link.TenantId == tenant && link.MilkCollectionId == collectionId
                    && restriction.Status != MilkWithdrawalStatus.Cleared
                select link.Id).AnyAsync(ct);
            if (uncleared) throw new OperationalOperationException("Every linked animal withdrawal restriction must be explicitly cleared by a veterinarian before this collection can be released.");
            declaration.SegregatedQuantityLitres = 0;
        }
        else if (request.Status == RestrictedMilkReviewStatus.SegregationApproved)
        {
            if (!request.SegregatedQuantityLitres.HasValue || request.SegregatedQuantityLitres <= 0
                || request.SegregatedQuantityLitres > collection.QuantityLitres)
                throw new OperationalOperationException("Enter the measured restricted volume that was physically segregated.");
            if (declaration.SourceStatus is AnimalMilkSourceStatus.MixedUnknown or AnimalMilkSourceStatus.IncompleteAllocation
                && request.SegregatedQuantityLitres.Value != collection.QuantityLitres)
                throw new OperationalOperationException("Unknown or incomplete animal allocation requires the entire collection quantity to be segregated.");
            if (declaration.SourceStatus == AnimalMilkSourceStatus.KnownAnimalContributions)
            {
                var linked = await Db.MilkWithdrawalBatchLinks.Where(x => x.TenantId == tenant && x.MilkCollectionId == collectionId)
                    .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
                if (linked != request.SegregatedQuantityLitres.Value)
                    throw new OperationalOperationException("Segregated volume must match the recorded restricted-animal contributions exactly.");
            }
            declaration.SegregatedQuantityLitres = request.SegregatedQuantityLitres.Value;
        }
        else if (request.Status == RestrictedMilkReviewStatus.Rejected)
        {
            declaration.SegregatedQuantityLitres = collection.QuantityLitres;
        }
        else throw new OperationalOperationException("Choose a supported veterinary review outcome.");

        declaration.ReviewStatus = request.Status; declaration.ReviewedBy = actor;
        declaration.ReviewedAtUtc = DateTimeOffset.UtcNow; declaration.ReviewReason = request.Reason.Trim();
        SetNewVersion(declaration);
        if (request.Status is RestrictedMilkReviewStatus.ClearedByVeterinarian or RestrictedMilkReviewStatus.SegregationApproved)
        {
            collection.IsWithdrawalHold = false;
            collection.ReviewReasons = declaration.PreWithdrawalReviewReasons;
            if (collection.SyncStatus != MilkCollectionSyncStatus.Conflict)
                collection.CollectionStatus = string.IsNullOrWhiteSpace(collection.ReviewReasons)
                    ? MilkCollectionStatus.Recorded : MilkCollectionStatus.RequiresReview;
        }
        AddAudit(tenant, "RestrictedMilkDeclaration", declaration.Id, request.Status.ToString(), actor,
            $"Veterinarian {vet.RegistrationNumber}; segregated {declaration.SegregatedQuantityLitres:0.###} L; {request.Reason.Trim()}");
        await Db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RestrictedMilkCollectionDetails>> GetRestrictedMilkCollectionsAsync(CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        return await (from collection in Db.MilkCollections.AsNoTracking()
                      join declaration in Db.RestrictedMilkDeclarations.AsNoTracking() on new { Id = collection.Id, collection.TenantId } equals new { Id = declaration.MilkCollectionId, declaration.TenantId }
                      join farmer in Db.Farmers.AsNoTracking() on new { Id = collection.FarmerId, collection.TenantId } equals new { farmer.Id, farmer.TenantId }
                      where collection.TenantId == tenant && collection.IsWithdrawalHold
                      orderby collection.CollectionDate descending
                      select new RestrictedMilkCollectionDetails(collection.Id, farmer.Id, farmer.FullName,
                          collection.CollectionDate, collection.ShiftType, collection.MilkType, collection.QuantityLitres,
                          declaration.ReviewStatus, declaration.ReviewReason, Convert.ToBase64String(declaration.RowVersion)))
            .Take(200).ToListAsync(ct);
    }

    public async Task<AnimalBreedingRecordDetails> RecordBreedingEventAsync(AnimalBreedingEventRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageBreeding, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (!Enum.IsDefined(request.Type)) throw new OperationalOperationException("Choose a valid breeding event.");
        if (request.VeterinaryProfessionalId.HasValue) await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId.Value, null, ct);
        var row = new AnimalBreedingEvent { TenantId = tenant, AnimalId = animal.Id, Type = request.Type,
            EventDate = request.EventDate, Details = CleanOptional(request.Details), VeterinaryProfessionalId = request.VeterinaryProfessionalId,
            RecordedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        Db.AnimalBreedingEvents.Add(row); AddAudit(tenant, "AnimalBreedingEvent", row.Id, "Recorded", actor, request.Type.ToString());
        await Db.SaveChangesAsync(ct); return new(row.Id, row.Type, row.EventDate, row.Details);
    }

    public async Task<IReadOnlyList<AnimalBreedingRecordDetails>> GetBreedingEventsAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalBreedingEvents.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        return await q.OrderByDescending(x => x.EventDate).Select(x => new AnimalBreedingRecordDetails(x.Id, x.Type, x.EventDate, x.Details))
            .Take(500).ToListAsync(ct);
    }

    public async Task<AnimalInseminationRecord> RecordInseminationAsync(AnimalInseminationRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageBreeding, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (request.VeterinaryProfessionalId.HasValue) await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId.Value, null, ct);
        var row = new AnimalInseminationRecord { TenantId = tenant, AnimalId = animal.Id, ServiceDate = request.ServiceDate,
            ArtificialInsemination = request.ArtificialInsemination, BullOrSemenReference = CleanOptional(request.BullOrSemenReference),
            TechnicianName = CleanRequired(request.TechnicianName, 160, "Technician name is required."),
            VeterinaryProfessionalId = request.VeterinaryProfessionalId, Notes = CleanOptional(request.Notes), CreatedBy = actor };
        Db.AnimalInseminationRecords.Add(row);
        Db.AnimalBreedingEvents.Add(new AnimalBreedingEvent { TenantId = tenant, AnimalId = animal.Id,
            Type = request.ArtificialInsemination ? AnimalBreedingEventType.ArtificialInsemination : AnimalBreedingEventType.NaturalService,
            EventDate = request.ServiceDate, Details = request.BullOrSemenReference, VeterinaryProfessionalId = request.VeterinaryProfessionalId,
            RecordedBy = actor });
        AddAudit(tenant, "AnimalInseminationRecord", row.Id, "Recorded", actor, request.ArtificialInsemination ? "Artificial insemination" : "Natural service");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<AnimalPregnancyCheck> RecordPregnancyCheckAsync(AnimalPregnancyCheckRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageBreeding, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        var vet = await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId, actor, ct);
        if (!Enum.IsDefined(request.Result) || request.Result == AnimalPregnancyResult.Pregnant && !request.EstimatedCalvingDate.HasValue)
            throw new OperationalOperationException("A pregnant result requires an estimated calving date.");
        var row = new AnimalPregnancyCheck { TenantId = tenant, AnimalId = animal.Id, CheckedOn = request.CheckedOn,
            Result = request.Result, VeterinaryProfessionalId = vet.Id, EstimatedCalvingDate = request.EstimatedCalvingDate,
            IsEstimatedCalvingDate = request.IsEstimatedCalvingDate, Notes = CleanOptional(request.Notes), CreatedBy = actor };
        Db.AnimalPregnancyChecks.Add(row);
        Db.AnimalBreedingEvents.Add(new AnimalBreedingEvent { TenantId = tenant, AnimalId = animal.Id,
            Type = AnimalBreedingEventType.PregnancyCheck, EventDate = request.CheckedOn, Details = request.Result.ToString(),
            VeterinaryProfessionalId = vet.Id, RecordedBy = actor });
        AddAudit(tenant, "AnimalPregnancyCheck", row.Id, "VeterinaryCheckRecorded", actor, request.Result.ToString());
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<AnimalPregnancyCheckDetails>> GetPregnancyChecksAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalPregnancyChecks.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        return await q.OrderByDescending(x => x.CheckedOn).Select(x => new AnimalPregnancyCheckDetails(x.Id, x.CheckedOn,
            x.Result, x.EstimatedCalvingDate, x.IsEstimatedCalvingDate, x.Notes)).Take(500).ToListAsync(ct);
    }

    public async Task<AnimalCalvingRecord> RecordCalvingAsync(AnimalCalvingRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageBreeding, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (request.VeterinaryProfessionalId.HasValue) await RequireVerifiedVeterinarianAsync(tenant, request.VeterinaryProfessionalId.Value, null, ct);
        if (request.CalfAnimalId.HasValue && !await Db.Animals.AnyAsync(x => x.TenantId == tenant && x.Id == request.CalfAnimalId && x.FarmerId == animal.FarmerId, ct))
            throw new OperationalOperationException("Calf record must belong to the same current farmer and dairy.");
        var row = new AnimalCalvingRecord { TenantId = tenant, AnimalId = animal.Id, CalvedOn = request.CalvedOn,
            Outcome = request.Outcome, CalfAnimalId = request.CalfAnimalId, VeterinaryProfessionalId = request.VeterinaryProfessionalId,
            Notes = CleanOptional(request.Notes), CreatedBy = actor };
        Db.AnimalCalvingRecords.Add(row); Db.AnimalBreedingEvents.Add(new AnimalBreedingEvent { TenantId = tenant,
            AnimalId = animal.Id, Type = AnimalBreedingEventType.Calving, EventDate = request.CalvedOn,
            Details = request.Outcome.ToString(), VeterinaryProfessionalId = request.VeterinaryProfessionalId, RecordedBy = actor });
        AddAudit(tenant, "AnimalCalvingRecord", row.Id, "Recorded", actor, request.Outcome.ToString());
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<AnimalCalvingDetails>> GetCalvingRecordsAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalCalvingRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        return await q.OrderByDescending(x => x.CalvedOn).Select(x => new AnimalCalvingDetails(x.Id, x.CalvedOn,
            x.Outcome, x.CalfAnimalId, x.Notes)).Take(500).ToListAsync(ct);
    }

    public async Task<AnimalLactationRecord> RecordLactationAsync(AnimalLactationRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageProduction, ct);
        var actor = RequireUserId(); var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (animal.Sex == AnimalSex.Male || request.LactationNumber <= 0 || request.LactationStartDate < request.CalvingDate
            || request.DryOffDate.HasValue && request.DryOffDate < request.LactationStartDate)
            throw new OperationalOperationException("Lactation dates or animal sex are invalid.");
        if (await Db.AnimalLactationRecords.AnyAsync(x => x.TenantId == tenant && x.AnimalId == animal.Id && x.LactationNumber == request.LactationNumber, ct))
            throw new OperationalOperationException("This lactation number already exists for the animal.");
        var row = new AnimalLactationRecord { TenantId = tenant, AnimalId = animal.Id, LactationNumber = request.LactationNumber,
            CalvingDate = request.CalvingDate, LactationStartDate = request.LactationStartDate, DryOffDate = request.DryOffDate,
            Status = request.Status, CreatedBy = actor };
        SetNewVersion(row); Db.AnimalLactationRecords.Add(row);
        AddAudit(tenant, "AnimalLactationRecord", row.Id, "Recorded", actor, $"Lactation {row.LactationNumber}.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<AnimalLactationDetails>> GetLactationRecordsAsync(Guid? animalId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var q = Db.AnimalLactationRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        return await q.OrderByDescending(x => x.LactationNumber).Select(x => new AnimalLactationDetails(x.Id, x.LactationNumber,
            x.CalvingDate, x.LactationStartDate, x.DryOffDate, x.Status)).Take(500).ToListAsync(ct);
    }

    public async Task<AnimalMilkProductionRecord> RecordMilkProductionAsync(AnimalMilkProductionRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageProduction, ct);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.QuantityLitres <= 0 || request.FatPercentage is < 0 or > 100
            || request.SNFPercentage is < 0 or > 100 || !Enum.IsDefined(request.Source))
            throw new OperationalOperationException("Production values and idempotency key are required.");
        var prior = await Db.AnimalMilkProductionRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null) return prior;
        var animal = await RequireAnimalAsync(tenant, request.AnimalId, ct);
        if (animal.Sex == AnimalSex.Male) throw new OperationalOperationException("Milk production cannot be recorded for a male animal.");
        if (request.Source == AnimalMilkProductionSource.CollectionContribution && !request.MilkCollectionId.HasValue)
            throw new OperationalOperationException("Collection contribution requires a milk collection reference.");
        if (request.Source == AnimalMilkProductionSource.Manual && request.MilkCollectionId.HasValue)
            throw new OperationalOperationException("Manual production cannot be linked to a dairy collection.");
        if (request.MilkCollectionId.HasValue)
        {
            var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.MilkCollectionId.Value
                && x.FarmerId == animal.FarmerId && x.CollectionDate == request.CollectionDate && x.ShiftType == request.ShiftType, ct)
                ?? throw new OperationalOperationException("Collection must belong to the animal's current farmer and match its date and shift.");
            var milkTypeMatches = animal.Species == AnimalSpecies.Cow ? collection.MilkType == MilkType.Cow : collection.MilkType == MilkType.Buffalo;
            if (!milkTypeMatches) throw new OperationalOperationException("Animal species does not match the linked milk type.");
            var already = await Db.AnimalMilkProductionRecords.Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (already + request.QuantityLitres > collection.QuantityLitres)
                throw new OperationalOperationException("Animal allocation exceeds the collection quantity.");
        }
        var row = new AnimalMilkProductionRecord { TenantId = tenant, AnimalId = animal.Id, MilkCollectionId = request.MilkCollectionId,
            CollectionDate = request.CollectionDate, ShiftType = request.ShiftType, QuantityLitres = request.QuantityLitres,
            FatPercentage = request.FatPercentage, SNFPercentage = request.SNFPercentage, Source = request.Source,
            IdempotencyKey = request.IdempotencyKey, CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        Db.AnimalMilkProductionRecords.Add(row); AddAudit(tenant, "AnimalMilkProductionRecord", row.Id, "Recorded", actor,
            $"Animal {animal.AnimalTagNumber}; {request.QuantityLitres:0.###} L; linked collection totals remain unchanged.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<AnimalMilkProductionDetails>> GetMilkProductionAsync(Guid? animalId, DateOnly? from,
        DateOnly? to, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        if (from.HasValue && to.HasValue && from > to) throw new OperationalOperationException("Start date must not follow end date.");
        var q = Db.AnimalMilkProductionRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        if (from.HasValue) q = q.Where(x => x.CollectionDate >= from.Value);
        if (to.HasValue) q = q.Where(x => x.CollectionDate <= to.Value);
        return await q.OrderByDescending(x => x.CollectionDate).ThenBy(x => x.ShiftType)
            .Select(x => new AnimalMilkProductionDetails(x.Id, x.CollectionDate, x.ShiftType, x.QuantityLitres,
                x.FatPercentage, x.SNFPercentage, x.Source)).Take(1000).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AnimalHealthAlertDetails>> GetAlertsAsync(bool includeResolved, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        var userId = RequireUserId();
        var alerts = Db.AnimalHealthAlerts.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!includeResolved) alerts = alerts.Where(x => x.Status != AnimalHealthAlertStatus.Resolved);
        var q = from alert in alerts
                join animal in Db.Animals.AsNoTracking() on new { Id = alert.AnimalId, alert.TenantId } equals new { animal.Id, animal.TenantId }
                join farmer in Db.Farmers.AsNoTracking() on new { Id = alert.FarmerId, alert.TenantId } equals new { farmer.Id, farmer.TenantId }
                select new { alert.Id, AnimalId = animal.Id, animal.AnimalTagNumber, FarmerName = farmer.FullName,
                    alert.Type, alert.Title, alert.Description, alert.DueDate, alert.Status, alert.CreatedAtUtc,
                    IsRead = Db.AnimalHealthAlertReads.Any(read => read.TenantId == tenant
                        && read.AnimalHealthAlertId == alert.Id && read.UserId == userId) };
        var rows = await q.OrderBy(x => x.DueDate).ThenBy(x => x.AnimalTagNumber).Take(500).ToListAsync(ct);
        return rows.Select(x => new AnimalHealthAlertDetails(x.Id, x.AnimalId, x.AnimalTagNumber, x.FarmerName,
            x.Type, x.Title, x.Description, x.DueDate, x.Status, x.CreatedAtUtc, x.IsRead)).ToArray();
    }

    public async Task MarkAlertReadAsync(Guid alertId, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct); var userId = RequireUserId();
        if (!await Db.AnimalHealthAlerts.AnyAsync(x => x.TenantId == tenant && x.Id == alertId, ct))
            throw new OperationalOperationException("Health alert was not found in this dairy.");
        if (await Db.AnimalHealthAlertReads.AnyAsync(x => x.TenantId == tenant && x.AnimalHealthAlertId == alertId && x.UserId == userId, ct)) return;
        Db.AnimalHealthAlertReads.Add(new AnimalHealthAlertRead { TenantId = tenant, AnimalHealthAlertId = alertId, UserId = userId, ReadAtUtc = DateTimeOffset.UtcNow });
        AddAudit(tenant, "AnimalHealthAlert", alertId, "MarkedRead", userId);
        await Db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AnimalHealthNotificationPreferenceDetails>> GetNotificationPreferencesAsync(CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct); var userId = RequireUserId();
        var stored = await Db.AnimalHealthNotificationPreferences.AsNoTracking().Where(x => x.TenantId == tenant && x.UserId == userId)
            .ToDictionaryAsync(x => x.AlertType, x => x.IsEnabled, ct);
        return Enum.GetValues<AnimalHealthAlertType>().Select(type => new AnimalHealthNotificationPreferenceDetails(type,
            !stored.TryGetValue(type, out var enabled) || enabled)).ToArray();
    }

    public async Task UpdateNotificationPreferenceAsync(AnimalHealthNotificationPreferenceRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct); var userId = RequireUserId();
        if (!Enum.IsDefined(request.AlertType)) throw new OperationalOperationException("Health alert type is invalid.");
        var row = await Db.AnimalHealthNotificationPreferences.SingleOrDefaultAsync(x => x.TenantId == tenant && x.UserId == userId && x.AlertType == request.AlertType, ct);
        if (row is null) Db.AnimalHealthNotificationPreferences.Add(new AnimalHealthNotificationPreference
            { TenantId = tenant, UserId = userId, AlertType = request.AlertType, IsEnabled = request.IsEnabled, UpdatedAtUtc = DateTimeOffset.UtcNow });
        else { row.IsEnabled = request.IsEnabled; row.UpdatedAtUtc = DateTimeOffset.UtcNow; }
        AddAudit(tenant, "AnimalHealthNotificationPreference", Guid.Empty, "Updated", userId, $"{request.AlertType}: {request.IsEnabled}.");
        await Db.SaveChangesAsync(ct);
    }

    public async Task<int> GenerateDueAlertsAsync(CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockManageSchedules, ct);
        var actor = RequireUserId(); var nowUtc = DateTimeOffset.UtcNow; var today = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        var inserted = 0;
        var expired = await Db.MilkWithdrawalRestrictions.Where(x => x.TenantId == tenant && x.Status == MilkWithdrawalStatus.Active
            && x.RestrictionEndAtUtc <= nowUtc).ToListAsync(ct);
        foreach (var restriction in expired)
        {
            restriction.Status = MilkWithdrawalStatus.AwaitingReview; SetNewVersion(restriction);
            var animal = await RequireAnimalAsync(tenant, restriction.AnimalId, ct);
            inserted += await AddAlertAsync(tenant, animal, AnimalHealthAlertType.WithdrawalReviewDue, restriction.Id,
                "Withdrawal review due", "The entered end time passed. Milk remains held until an authorized veterinarian reviews it.", today, ct);
        }
        var schedules = await Db.AnimalCareSchedules.Where(x => x.TenantId == tenant && x.IsActive
            && x.NextDueDate <= today.AddDays(x.ReminderLeadDays)).ToListAsync(ct);
        foreach (var schedule in schedules)
        {
            var animal = await RequireAnimalAsync(tenant, schedule.AnimalId, ct);
            var type = schedule.Type switch { AnimalCareScheduleType.Vaccination => schedule.NextDueDate < today ? AnimalHealthAlertType.VaccinationOverdue : AnimalHealthAlertType.VaccinationDue,
                AnimalCareScheduleType.Deworming => schedule.NextDueDate < today ? AnimalHealthAlertType.DewormingOverdue : AnimalHealthAlertType.DewormingDue, AnimalCareScheduleType.VeterinaryFollowUp => AnimalHealthAlertType.VeterinaryFollowUp,
                AnimalCareScheduleType.PregnancyCheck => AnimalHealthAlertType.PregnancyCheck, _ => AnimalHealthAlertType.VaccinationDue };
            inserted += await AddAlertAsync(tenant, animal, type, schedule.Id, $"{schedule.CareName} due",
                $"{schedule.CareName} is scheduled for {schedule.NextDueDate:yyyy-MM-dd}.", schedule.NextDueDate, ct);
        }
        var followups = await Db.AnimalHealthRecords.Where(x => x.TenantId == tenant && x.Status == AnimalHealthRecordStatus.Confirmed
            && x.FollowUpDate.HasValue && x.FollowUpDate <= today.AddDays(7)).ToListAsync(ct);
        foreach (var row in followups)
        {
            var animal = await RequireAnimalAsync(tenant, row.AnimalId, ct);
            inserted += await AddAlertAsync(tenant, animal, AnimalHealthAlertType.VeterinaryFollowUp, row.Id,
                "Veterinary follow-up due", $"Follow-up date: {row.FollowUpDate:yyyy-MM-dd}.", row.FollowUpDate!.Value, ct);
        }
        var activeRestrictions = await Db.MilkWithdrawalRestrictions.Where(x => x.TenantId == tenant
            && (x.Status == MilkWithdrawalStatus.Active || x.Status == MilkWithdrawalStatus.AwaitingReview)).ToListAsync(ct);
        foreach (var restriction in activeRestrictions)
        {
            var animal = await RequireAnimalAsync(tenant, restriction.AnimalId, ct);
            inserted += await AddAlertAsync(tenant, animal, AnimalHealthAlertType.MilkWithdrawal, restriction.Id,
                "Milk withdrawal restriction active", "Do not include this animal's milk in eligible saleable milk until veterinary clearance.",
                DateOnly.FromDateTime(restriction.RestrictionStartAtUtc.UtcDateTime), ct);
        }
        var activeTreatments = await Db.AnimalTreatments.Where(x => x.TenantId == tenant
            && (x.Status == AnimalTreatmentStatus.Prescribed || x.Status == AnimalTreatmentStatus.InProgress)).ToListAsync(ct);
        foreach (var treatment in activeTreatments)
        {
            var animal = await RequireAnimalAsync(tenant, treatment.AnimalId, ct);
            inserted += await AddAlertAsync(tenant, animal, AnimalHealthAlertType.ActiveTreatment, treatment.Id,
                "Active veterinary treatment", $"Treatment: {treatment.TreatmentName}. Follow the recorded veterinary instructions.",
                treatment.EndDate ?? treatment.StartDate, ct);
        }
        var pregnancyRows = await Db.AnimalPregnancyChecks.Where(x => x.TenantId == tenant && x.Result == AnimalPregnancyResult.Pregnant
            && x.EstimatedCalvingDate.HasValue && x.EstimatedCalvingDate >= today && x.EstimatedCalvingDate <= today.AddDays(60)).ToListAsync(ct);
        foreach (var pregnancy in pregnancyRows.GroupBy(x => x.AnimalId).Select(group => group.OrderByDescending(x => x.CheckedOn).First()))
        {
            var animal = await RequireAnimalAsync(tenant, pregnancy.AnimalId, ct);
            inserted += await AddAlertAsync(tenant, animal, AnimalHealthAlertType.ExpectedCalving, pregnancy.Id,
                "Expected calving", $"Expected calving date: {pregnancy.EstimatedCalvingDate:yyyy-MM-dd}{(pregnancy.IsEstimatedCalvingDate ? " (estimated)" : "")}.",
                pregnancy.EstimatedCalvingDate!.Value, ct);
        }
        if (inserted > 0) AddAudit(tenant, "AnimalHealthAlert", Guid.Empty, "DueAlertsGenerated", actor, $"Created {inserted} in-app alerts.");
        await Db.SaveChangesAsync(ct); return inserted;
    }

    public async Task<LivestockReportSummary> GetReportSummaryAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockView, ct);
        if (from > to) throw new OperationalOperationException("Start date must not follow end date.");
        var animals = Db.Animals.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive && x.Status == AnimalStatus.Active);
        var count = await animals.CountAsync(ct);
        var cows = await animals.CountAsync(x => x.Species == AnimalSpecies.Cow, ct);
        var buffalo = await animals.CountAsync(x => x.Species == AnimalSpecies.Buffalo, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var schedules = Db.AnimalCareSchedules.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive);
        var vaccinesDue = await schedules.CountAsync(x => x.Type == AnimalCareScheduleType.Vaccination && x.NextDueDate >= today && x.NextDueDate <= today.AddDays(x.ReminderLeadDays), ct);
        var vaccinesOverdue = await schedules.CountAsync(x => x.Type == AnimalCareScheduleType.Vaccination && x.NextDueDate < today, ct);
        var deworming = await schedules.CountAsync(x => x.Type == AnimalCareScheduleType.Deworming && x.NextDueDate <= today.AddDays(x.ReminderLeadDays), ct);
        var treatments = await Db.AnimalTreatments.CountAsync(x => x.TenantId == tenant
            && (x.Status == AnimalTreatmentStatus.Prescribed || x.Status == AnimalTreatmentStatus.InProgress), ct);
        var withdrawals = await Db.MilkWithdrawalRestrictions.CountAsync(x => x.TenantId == tenant && x.Status != MilkWithdrawalStatus.Cleared, ct);
        var pregnant = await Db.AnimalPregnancyChecks.Where(x => x.TenantId == tenant).GroupBy(x => x.AnimalId)
            .Select(g => g.OrderByDescending(x => x.CheckedOn).First()).CountAsync(x => x.Result == AnimalPregnancyResult.Pregnant, ct);
        var calvings = await Db.AnimalPregnancyChecks.CountAsync(x => x.TenantId == tenant && x.Result == AnimalPregnancyResult.Pregnant
            && x.EstimatedCalvingDate.HasValue && x.EstimatedCalvingDate >= today && x.EstimatedCalvingDate <= today.AddDays(60), ct);
        var production = await Db.AnimalMilkProductionRecords.Where(x => x.TenantId == tenant && x.CollectionDate >= from && x.CollectionDate <= to)
            .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        return new(count, cows, buffalo, vaccinesDue, vaccinesOverdue, deworming, treatments, withdrawals, pregnant, calvings,
            production, "Treatment and medicine costs are not reported until inventory issue costing is linked to administrations.");
    }

    public async Task<IReadOnlyList<AnimalCorrectionRequestDetails>> GetCorrectionRequestsAsync(
        AnimalCorrectionRequestStatus? status, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockReviewCorrectionRequests, ct);
        var query = from request in Db.AnimalRecordCorrectionRequests.AsNoTracking()
                    join animal in Db.Animals.AsNoTracking() on new { Id = request.AnimalId, request.TenantId } equals new { animal.Id, animal.TenantId }
                    join farmer in Db.Farmers.AsNoTracking() on new { Id = request.FarmerId, request.TenantId } equals new { farmer.Id, farmer.TenantId }
                    where request.TenantId == tenant
                    select new { request, animal, farmer };
        if (status.HasValue) query = query.Where(x => x.request.Status == status.Value);
        var rows = await query.OrderByDescending(x => x.request.SubmittedAtUtc).Take(200)
            .Select(x => new { x.request.Id, x.request.AnimalId, x.animal.AnimalTagNumber, x.request.FarmerId,
                FarmerName = x.farmer.FullName, x.request.TargetType, x.request.TargetRecordId, x.request.RequestText,
                x.request.Status, x.request.SubmittedAtUtc, x.request.ReviewNote, x.request.RowVersion })
            .ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray();
        var histories = await Db.AnimalRecordCorrectionStatusHistory.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.RequestId))
            .OrderBy(x => x.ChangedAtUtc).Select(x => new { x.RequestId, Entry = new AnimalCorrectionStatusHistoryDetails(
                x.PreviousStatus, x.NewStatus, x.Note, x.ChangedBy, x.ChangedAtUtc) }).ToListAsync(ct);
        return rows.Select(x => new AnimalCorrectionRequestDetails(x.Id, x.AnimalId, x.AnimalTagNumber, x.FarmerId,
            x.FarmerName, x.TargetType, x.TargetRecordId, x.RequestText, x.Status, x.SubmittedAtUtc, x.ReviewNote,
            Convert.ToBase64String(x.RowVersion), histories.Where(h => h.RequestId == x.Id).Select(h => h.Entry).ToArray())).ToArray();
    }

    public async Task ReviewCorrectionRequestAsync(Guid requestId, AnimalCorrectionReviewRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.LivestockReviewCorrectionRequests, ct);
        var actor = RequireUserId();
        var row = await Db.AnimalRecordCorrectionRequests.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == requestId, ct)
            ?? throw new OperationalOperationException("Correction request was not found in this dairy.");
        CheckVersion(request.ExpectedVersion, row.RowVersion);
        if (string.IsNullOrWhiteSpace(request.Note) || request.Note.Trim().Length > 1000)
            throw new OperationalOperationException("Add a review note of at most 1000 characters.");
        var valid = row.Status switch
        {
            AnimalCorrectionRequestStatus.Submitted => request.Status is AnimalCorrectionRequestStatus.InReview or AnimalCorrectionRequestStatus.Accepted or AnimalCorrectionRequestStatus.Rejected,
            AnimalCorrectionRequestStatus.InReview => request.Status is AnimalCorrectionRequestStatus.Accepted or AnimalCorrectionRequestStatus.Rejected or AnimalCorrectionRequestStatus.Closed,
            _ => false
        };
        if (!valid) throw new OperationalOperationException("This correction request is already in a final state or the requested transition is invalid.");
        var previous = row.Status; row.Status = request.Status; row.ReviewedBy = actor; row.ReviewedAtUtc = DateTimeOffset.UtcNow;
        row.ReviewNote = request.Note.Trim(); SetNewVersion(row);
        Db.AnimalRecordCorrectionStatusHistory.Add(new AnimalRecordCorrectionStatusHistory
        {
            TenantId = tenant, RequestId = row.Id, PreviousStatus = previous, NewStatus = row.Status,
            Note = row.ReviewNote, ChangedBy = actor, ChangedAtUtc = DateTimeOffset.UtcNow
        });
        AddAudit(tenant, "AnimalRecordCorrectionRequest", row.Id, "Reviewed", actor,
            $"{previous} → {row.Status}: {row.ReviewNote}. No animal or source record was changed.");
        await Db.SaveChangesAsync(ct);
    }

    private async Task<Guid> RequirePermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if ((TenantContext.IsManager || TenantContext.IsVeterinarian) && await permissions.HasAsync(permission, ct)) return tenant;
        throw new UnauthorizedAccessException("The required livestock permission has not been granted in this dairy.");
    }

    private async Task<Animal> RequireAnimalAsync(Guid tenant, Guid animalId, CancellationToken ct) =>
        await Db.Animals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == animalId, ct)
        ?? throw new OperationalOperationException("Animal was not found in this dairy.");

    private async Task<VeterinaryProfessional> RequireVerifiedVeterinarianAsync(Guid tenant, Guid professionalId,
        string? requiredUserId, CancellationToken ct)
    {
        var vet = await Db.VeterinaryProfessionals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == professionalId
            && x.Status == VeterinaryCredentialStatus.Verified
            && (!x.CredentialValidUntil.HasValue || x.CredentialValidUntil.Value >= DateOnly.FromDateTime(DateTime.UtcNow)), ct)
            ?? throw new OperationalOperationException("A current verified veterinary credential is required.");
        if (requiredUserId is not null && vet.ApplicationUserId != requiredUserId)
            throw new UnauthorizedAccessException("The action must be performed by the linked veterinary professional.");
        var user = await users.FindByIdAsync(vet.ApplicationUserId);
        if (user is null || !await users.IsInRoleAsync(user, DairyRoles.Veterinarian))
            throw new OperationalOperationException("The veterinary user no longer has the Veterinarian role.");
        return vet;
    }

    private async Task<VeterinaryProfessional> RequireVerifiedCurrentVeterinarianAsync(Guid tenant, string userId, CancellationToken ct)
    {
        var vet = await Db.VeterinaryProfessionals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.ApplicationUserId == userId
            && x.Status == VeterinaryCredentialStatus.Verified
            && (!x.CredentialValidUntil.HasValue || x.CredentialValidUntil.Value >= DateOnly.FromDateTime(DateTime.UtcNow)), ct)
            ?? throw new UnauthorizedAccessException("This login has no current verified veterinary credential in this dairy.");
        return await RequireVerifiedVeterinarianAsync(tenant, vet.Id, userId, ct);
    }

    private async Task<List<AnimalHealthRecordDetails>> GetHealthDetailsAsync(Guid tenant, Guid animalId, CancellationToken ct)
    {
        return await (from row in Db.AnimalHealthRecords.AsNoTracking()
            where row.TenantId == tenant && row.AnimalId == animalId
            join vet0 in Db.VeterinaryProfessionals.AsNoTracking() on new { Id = row.VeterinaryProfessionalId, row.TenantId } equals new { Id = (Guid?)vet0.Id, vet0.TenantId } into vets
            from vet in vets.DefaultIfEmpty()
            join user0 in Db.Users.AsNoTracking() on vet == null ? "" : vet.ApplicationUserId equals user0.Id into userJoin
            from user in userJoin.DefaultIfEmpty()
            orderby row.VisitDate descending, row.CreatedAtUtc descending
            select new AnimalHealthRecordDetails(row.Id, row.AnimalId, row.VisitDate, row.FarmerReportedSymptoms,
                row.ClinicalObservations, row.Diagnosis, row.TreatmentPlan, user == null ? null : user.FullName,
                row.Status, row.FollowUpDate, row.Notes, row.CreatedBy, row.CreatedAtUtc, Convert.ToBase64String(row.RowVersion)))
            .ToListAsync(ct);
    }

    private async Task<AnimalHealthRecordDetails> GetHealthRecordDetailsAsync(Guid tenant, AnimalHealthRecord row, CancellationToken ct) =>
        (await GetHealthDetailsAsync(tenant, row.AnimalId, ct)).Single(x => x.Id == row.Id);

    private async Task<IReadOnlyList<MilkWithdrawalDetails>> GetWithdrawalDetailsAsync(Guid tenant, Guid? animalId, bool activeOnly, CancellationToken ct)
    {
        var q = from r in Db.MilkWithdrawalRestrictions.AsNoTracking()
                join v in Db.VeterinaryProfessionals.AsNoTracking() on new { Id = r.PrescribedByVeterinarianId, r.TenantId } equals new { Id = v.Id, v.TenantId }
                join u in Db.Users.AsNoTracking() on v.ApplicationUserId equals u.Id
                where r.TenantId == tenant
                select new { r.Id, r.AnimalId, r.TreatmentId, r.RestrictionStartAtUtc, r.RestrictionEndAtUtc,
                    r.Reason, r.Status, VeterinarianName = u.FullName, r.RowVersion };
        if (animalId.HasValue) q = q.Where(x => x.AnimalId == animalId.Value);
        if (activeOnly) q = q.Where(x => x.Status == MilkWithdrawalStatus.Active || x.Status == MilkWithdrawalStatus.AwaitingReview);
        var rows = await q.OrderByDescending(x => x.RestrictionStartAtUtc).ToListAsync(ct);
        return rows.Select(x => new MilkWithdrawalDetails(x.Id, x.AnimalId, x.TreatmentId, x.RestrictionStartAtUtc,
            x.RestrictionEndAtUtc, x.Reason, x.Status, x.VeterinarianName, Convert.ToBase64String(x.RowVersion))).ToArray();
    }

    private async Task<AnimalListItem> GetListItemAsync(Guid tenant, Guid id, CancellationToken ct) =>
        await (from a in Db.Animals.AsNoTracking()
               join f in Db.Farmers.AsNoTracking() on new { Id = a.FarmerId, a.TenantId } equals new { f.Id, f.TenantId }
               join b0 in Db.AnimalBreeds.AsNoTracking() on new { Id = a.BreedId, a.TenantId } equals new { Id = (Guid?)b0.Id, b0.TenantId } into breeds
               from b in breeds.DefaultIfEmpty()
               where a.TenantId == tenant && a.Id == id
               select new AnimalListItem(a.Id, a.FarmerId, f.FarmerCode, f.FullName, a.AnimalTagNumber, a.Species,
                   b == null ? null : b.BreedName, a.Sex, a.DateOfBirth, a.IsDateOfBirthEstimated, a.Status, a.IsActive))
            .SingleAsync(ct);

    private async Task<int> AddAlertAsync(Guid tenant, Animal animal, AnimalHealthAlertType type, Guid sourceId,
        string title, string description, DateOnly dueDate, CancellationToken ct)
    {
        var key = $"{type}:{sourceId:N}:{dueDate:yyyyMMdd}";
        if (await Db.AnimalHealthAlerts.AnyAsync(x => x.TenantId == tenant && x.DeduplicationKey == key, ct)) return 0;
        Db.AnimalHealthAlerts.Add(new AnimalHealthAlert { TenantId = tenant, FarmerId = animal.FarmerId,
            AnimalId = animal.Id, SourceRecordId = sourceId, Type = type, DeduplicationKey = key,
            Title = title, Description = description, DueDate = dueDate, CreatedAtUtc = DateTimeOffset.UtcNow });
        return 1;
    }

    private void AddHoldLink(Guid tenant, MilkWithdrawalRestriction restriction, MilkCollection collection,
        decimal quantity, string reason)
    {
        if (!Db.MilkWithdrawalBatchLinks.Local.Any(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id && x.RestrictionId == restriction.Id))
            Db.MilkWithdrawalBatchLinks.Add(new MilkWithdrawalBatchLink { TenantId = tenant, RestrictionId = restriction.Id,
                MilkCollectionId = collection.Id, QuantityLitres = quantity, QuantityIsEstimated = true,
                HoldReason = reason, CreatedAtUtc = DateTimeOffset.UtcNow });
    }

    private static void ValidateSpeciesSex(AnimalSpecies species, AnimalSex sex)
    {
        if (!Enum.IsDefined(species) || !Enum.IsDefined(sex)) throw new OperationalOperationException("Choose a valid species and sex.");
    }
    private static void ValidateAmendmentValues(AnimalHealthAmendmentValues values)
    {
        if (values.VisitDate == default || values.VisitDate > DateOnly.FromDateTime(DateTime.UtcNow)
            || values.FollowUpDate.HasValue && values.FollowUpDate < values.VisitDate
            || values.FarmerReportedSymptoms?.Length > 2000 || values.ClinicalObservations?.Length > 4000
            || values.Diagnosis?.Length > 2000 || values.TreatmentPlan?.Length > 4000 || values.Notes?.Length > 2000)
            throw new OperationalOperationException("Amendment values contain an invalid date or exceed a supported field length.");
    }
    private static void ValidateIdentification(AnimalIdentificationRequest request)
    {
        if (!Enum.IsDefined(request.Type) || string.IsNullOrWhiteSpace(request.Value) || request.Value.Length > 100)
            throw new OperationalOperationException("Animal identification values are invalid.");
    }
    private static string CleanRequired(string? value, int max, string message)
    {
        var clean = value?.Trim();
        if (string.IsNullOrEmpty(clean) || clean.Length > max) throw new OperationalOperationException(message);
        return clean;
    }
    private static string Normalize(string value) => value.Trim().ToUpperInvariant();
    private static string JoinReason(string? old, string next) => string.IsNullOrWhiteSpace(old) ? next : $"{old.Trim()} {next}";
    private void SetNewVersion(Animal animal) { if (!Db.Database.IsSqlServer()) animal.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(VeterinaryProfessional item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(AnimalHealthRecord item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(AnimalHealthAmendment item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(AnimalCareSchedule item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(AnimalTreatment item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(MilkWithdrawalRestriction item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(RestrictedMilkDeclaration item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(AnimalLactationRecord item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void SetNewVersion(AnimalRecordCorrectionRequest item) { if (!Db.Database.IsSqlServer()) item.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private static string? ExpectedOrNull(string? value) => value;
    private static void CheckVersion(string? expected, byte[] actual)
    {
        if (string.IsNullOrWhiteSpace(expected)) throw new OperationalOperationException("Refresh this record before saving.");
        try { if (!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(expected), actual))
                throw new OperationalOperationException("This animal record changed. Refresh it before saving.", isConflict: true); }
        catch (FormatException) { throw new OperationalOperationException("Record version is invalid; refresh before saving."); }
    }
    private static AnimalVaccinationRecordDetails ToVaccinationDetails(AnimalVaccinationRecord row) =>
        new(row.Id, row.VaccineName, row.BatchNumber, row.AdministeredOn, row.DoseAsPrescribed, row.AdministeredBy, row.NextDueDate);
    private static AnimalDewormingRecordDetails ToDewormingDetails(AnimalDewormingRecord row) =>
        new(row.Id, row.MedicineName, row.DoseAsPrescribed, row.AdministeredOn, row.AdministeredBy, row.NextDueDate);
    private static AnimalTreatmentDetails ToTreatmentDetails(AnimalTreatment row) =>
        new(row.Id, row.TreatmentName, row.PrescriptionNotes, row.StartDate, row.EndDate, row.FollowUpDate, row.Status);
}
