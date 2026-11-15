using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Analytics;

/// <summary>Read-only portal projection, scoped to the verified membership selected for this session.</summary>
public sealed class FarmerLivestockPortalQueryService(ApplicationDbContext db,
    IFarmerPortalAuthenticationService authentication) : IFarmerLivestockPortalQueryService
{
    public async Task<FarmerPortalAnimalsPage> GetAnimalsAsync(Guid portalSessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(portalSessionId, true, ct);
        var tenant = context.TenantId!.Value; var farmer = context.FarmerId!.Value;
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from animal in db.Animals.IgnoreQueryFilters().AsNoTracking()
                    join breed0 in db.AnimalBreeds.IgnoreQueryFilters().AsNoTracking()
                        on new { Id = animal.BreedId, animal.TenantId } equals new { Id = (Guid?)breed0.Id, breed0.TenantId } into breeds
                    from breed in breeds.DefaultIfEmpty()
                    where animal.TenantId == tenant && animal.FarmerId == farmer
                    select new FarmerPortalAnimalSummary(animal.Id, animal.AnimalTagNumber, animal.Species,
                        breed == null ? null : breed.BreedName, animal.Sex, animal.Status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.AnimalTagNumber).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var alerts = await (from alert in db.AnimalHealthAlerts.IgnoreQueryFilters().AsNoTracking()
                            join animal in db.Animals.IgnoreQueryFilters().AsNoTracking()
                                on new { Id = alert.AnimalId, alert.TenantId } equals new { animal.Id, animal.TenantId }
                            where alert.TenantId == tenant && alert.FarmerId == farmer && alert.Status != AnimalHealthAlertStatus.Resolved
                            orderby alert.DueDate
                            select new AnimalHealthAlertDetails(alert.Id, animal.Id, animal.AnimalTagNumber, "",
                                alert.Type, alert.Title, alert.Description, alert.DueDate, alert.Status, alert.CreatedAtUtc,
                                db.AnimalHealthAlertReads.IgnoreQueryFilters().Any(read => read.TenantId == tenant
                                    && read.AnimalHealthAlertId == alert.Id && read.UserId == context.IdentityUserId)))
            .Take(100).ToListAsync(ct);
        return new(items, alerts, page, pageSize, total);
    }

    public async Task<FarmerPortalAnimalDetails?> GetAnimalAsync(Guid portalSessionId, Guid animalId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(portalSessionId, true, ct);
        var tenant = context.TenantId!.Value; var farmerId = context.FarmerId!.Value;
        var animal = await (from a in db.Animals.IgnoreQueryFilters().AsNoTracking()
                            join b0 in db.AnimalBreeds.IgnoreQueryFilters().AsNoTracking()
                                on new { Id = a.BreedId, a.TenantId } equals new { Id = (Guid?)b0.Id, b0.TenantId } into breeds
                            from b in breeds.DefaultIfEmpty()
                            where a.Id == animalId && a.TenantId == tenant && a.FarmerId == farmerId
                            select new FarmerPortalAnimalSummary(a.Id, a.AnimalTagNumber, a.Species,
                                b == null ? null : b.BreedName, a.Sex, a.Status)).SingleOrDefaultAsync(ct);
        if (animal is null) return null;
        var health = await (from h in db.AnimalHealthRecords.IgnoreQueryFilters().AsNoTracking()
                            where h.TenantId == tenant && h.AnimalId == animalId
                                && (h.Status == AnimalHealthRecordStatus.Confirmed || h.FarmerReportedSymptoms != null)
                            orderby h.VisitDate descending
                            select new AnimalHealthRecordDetails(h.Id, h.AnimalId, h.VisitDate, h.FarmerReportedSymptoms,
                                h.ClinicalObservations, h.Diagnosis, h.TreatmentPlan, null, h.Status, h.FollowUpDate,
                                h.Notes, h.CreatedBy, h.CreatedAtUtc, Convert.ToBase64String(h.RowVersion))).Take(100).ToListAsync(ct);
        var vaccinations = await db.AnimalVaccinationRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.AdministeredOn).Select(x => new AnimalVaccinationRecordDetails(x.Id, x.VaccineName,
                x.BatchNumber, x.AdministeredOn, x.DoseAsPrescribed, x.AdministeredBy, x.NextDueDate)).Take(100).ToListAsync(ct);
        var deworming = await db.AnimalDewormingRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.AdministeredOn).Select(x => new AnimalDewormingRecordDetails(x.Id, x.MedicineName,
                x.DoseAsPrescribed, x.AdministeredOn, x.AdministeredBy, x.NextDueDate)).Take(100).ToListAsync(ct);
        var treatments = await db.AnimalTreatments.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.StartDate).Select(x => new AnimalTreatmentDetails(x.Id, x.TreatmentName,
                x.PrescriptionNotes, x.StartDate, x.EndDate, x.FollowUpDate, x.Status)).Take(100).ToListAsync(ct);
        var breeding = await db.AnimalBreedingEvents.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.EventDate).Select(x => new AnimalBreedingRecordDetails(x.Id, x.Type, x.EventDate, x.Details)).Take(100).ToListAsync(ct);
        var pregnancy = await db.AnimalPregnancyChecks.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.CheckedOn).Select(x => new AnimalPregnancyCheckDetails(x.Id, x.CheckedOn, x.Result,
                x.EstimatedCalvingDate, x.IsEstimatedCalvingDate, x.Notes)).Take(100).ToListAsync(ct);
        var calvings = await db.AnimalCalvingRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.CalvedOn).Select(x => new AnimalCalvingDetails(x.Id, x.CalvedOn, x.Outcome, x.CalfAnimalId, x.Notes)).Take(100).ToListAsync(ct);
        var lactations = await db.AnimalLactationRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.LactationNumber).Select(x => new AnimalLactationDetails(x.Id, x.LactationNumber,
                x.CalvingDate, x.LactationStartDate, x.DryOffDate, x.Status)).Take(100).ToListAsync(ct);
        var production = await db.AnimalMilkProductionRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenant && x.AnimalId == animalId)
            .OrderByDescending(x => x.CollectionDate).Select(x => new AnimalMilkProductionDetails(x.Id, x.CollectionDate,
                x.ShiftType, x.QuantityLitres, x.FatPercentage, x.SNFPercentage, x.Source)).Take(100).ToListAsync(ct);
        var withdrawals = await (from r in db.MilkWithdrawalRestrictions.IgnoreQueryFilters().AsNoTracking()
                                 join v in db.VeterinaryProfessionals.IgnoreQueryFilters().AsNoTracking()
                                     on new { Id = r.PrescribedByVeterinarianId, r.TenantId } equals new { Id = v.Id, v.TenantId }
                                 join u in db.Users.AsNoTracking() on v.ApplicationUserId equals u.Id
                                 where r.TenantId == tenant && r.AnimalId == animalId
                                     && r.Status != MilkWithdrawalStatus.Cleared && r.Status != MilkWithdrawalStatus.Rejected
                                 select new MilkWithdrawalDetails(r.Id, r.AnimalId, r.TreatmentId, r.RestrictionStartAtUtc,
                                     r.RestrictionEndAtUtc, r.Reason, r.Status, u.FullName, Convert.ToBase64String(r.RowVersion)))
            .Take(100).ToListAsync(ct);
        return new(animal, health, vaccinations, deworming, treatments, breeding, pregnancy, calvings,
            lactations, production, withdrawals);
    }

    public async Task SubmitCorrectionRequestAsync(Guid portalSessionId, FarmerAnimalCorrectionRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(portalSessionId, true, ct);
        var tenant = context.TenantId!.Value; var farmerId = context.FarmerId!.Value;
        var animal = await db.Animals.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == request.AnimalId
            && x.TenantId == tenant && x.FarmerId == farmerId, ct)
            ?? throw new UnauthorizedAccessException("This animal is not part of your selected farmer membership.");
        if (string.IsNullOrWhiteSpace(request.RequestText) || request.RequestText.Trim().Length < 5 || request.RequestText.Trim().Length > 2000)
            throw new ArgumentException("Describe the correction in 5 to 2000 characters.");
        if (request.IdempotencyKey == Guid.Empty) throw new ArgumentException("The request key is required.");
        if (request.TargetType == AnimalCorrectionTargetType.Animal)
        {
            if (request.TargetRecordId.HasValue && request.TargetRecordId != animal.Id)
                throw new UnauthorizedAccessException("The selected record does not belong to this animal.");
        }
        else
        {
            if (!request.TargetRecordId.HasValue) throw new ArgumentException("Select the record that needs correction.");
            var recordId = request.TargetRecordId.Value;
            var belongs = request.TargetType switch
            {
                AnimalCorrectionTargetType.HealthRecord => await db.AnimalHealthRecords.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.Vaccination => await db.AnimalVaccinationRecords.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.Deworming => await db.AnimalDewormingRecords.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.Treatment => await db.AnimalTreatments.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.Breeding => await db.AnimalBreedingEvents.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.PregnancyCheck => await db.AnimalPregnancyChecks.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.Calving => await db.AnimalCalvingRecords.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.Lactation => await db.AnimalLactationRecords.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                AnimalCorrectionTargetType.MilkProduction => await db.AnimalMilkProductionRecords.IgnoreQueryFilters().AnyAsync(x => x.Id == recordId && x.TenantId == tenant && x.AnimalId == animal.Id, ct),
                _ => false
            };
            if (!belongs) throw new UnauthorizedAccessException("The selected record does not belong to this animal in the active dairy.");
        }
        var existing = await db.AnimalRecordCorrectionRequests.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null)
        {
            if (existing.FarmerId != farmerId || existing.AnimalId != animal.Id)
                throw new UnauthorizedAccessException("The request key is already associated with another farmer record.");
            return;
        }
        var row = new AnimalRecordCorrectionRequest
        {
            TenantId = tenant, AnimalId = animal.Id, FarmerId = farmerId, TargetType = request.TargetType,
            TargetRecordId = request.TargetRecordId, RequestText = request.RequestText.Trim(),
            SubmittedBy = context.IdentityUserId, SubmittedAtUtc = DateTimeOffset.UtcNow,
            IdempotencyKey = request.IdempotencyKey
        };
        if (!db.Database.IsSqlServer()) row.RowVersion = RandomNumberGenerator.GetBytes(8);
        db.AnimalRecordCorrectionRequests.Add(row);
        db.AnimalRecordCorrectionStatusHistory.Add(new AnimalRecordCorrectionStatusHistory
        {
            TenantId = tenant, RequestId = row.Id, PreviousStatus = null, NewStatus = row.Status,
            Note = "Correction request submitted by farmer. No source record was changed.",
            ChangedBy = context.IdentityUserId, ChangedAtUtc = row.SubmittedAtUtc
        });
        db.OperationalAuditLogs.Add(new OperationalAuditLog
        {
            TenantId = tenant, EntityType = "AnimalRecordCorrectionRequest", EntityId = row.Id,
            ActionName = "SubmittedByFarmer", PerformedBy = context.IdentityUserId,
            Timestamp = row.SubmittedAtUtc, Details = $"Animal {animal.AnimalTagNumber}; target {row.TargetType}; request logged without changing source records."
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAlertReadAsync(Guid portalSessionId, Guid alertId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(portalSessionId, true, ct);
        var tenant = context.TenantId!.Value; var farmerId = context.FarmerId!.Value;
        if (!await db.AnimalHealthAlerts.IgnoreQueryFilters().AnyAsync(x => x.TenantId == tenant && x.FarmerId == farmerId && x.Id == alertId, ct))
            throw new UnauthorizedAccessException("This alert is not available to your selected farmer membership.");
        if (await db.AnimalHealthAlertReads.IgnoreQueryFilters().AnyAsync(x => x.TenantId == tenant && x.AnimalHealthAlertId == alertId && x.UserId == context.IdentityUserId, ct)) return;
        db.AnimalHealthAlertReads.Add(new AnimalHealthAlertRead { TenantId = tenant, AnimalHealthAlertId = alertId,
            UserId = context.IdentityUserId, ReadAtUtc = DateTimeOffset.UtcNow });
        db.OperationalAuditLogs.Add(new OperationalAuditLog { TenantId = tenant, EntityType = "AnimalHealthAlert", EntityId = alertId,
            ActionName = "MarkedReadByFarmer", PerformedBy = context.IdentityUserId, Timestamp = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AnimalHealthNotificationPreferenceDetails>> GetNotificationPreferencesAsync(Guid portalSessionId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(portalSessionId, true, ct);
        var stored = await db.AnimalHealthNotificationPreferences.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == context.TenantId && x.UserId == context.IdentityUserId)
            .ToDictionaryAsync(x => x.AlertType, x => x.IsEnabled, ct);
        return Enum.GetValues<AnimalHealthAlertType>().Select(type => new AnimalHealthNotificationPreferenceDetails(type,
            !stored.TryGetValue(type, out var enabled) || enabled)).ToArray();
    }

    public async Task UpdateNotificationPreferenceAsync(Guid portalSessionId, AnimalHealthNotificationPreferenceRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(portalSessionId, true, ct);
        if (!Enum.IsDefined(request.AlertType)) throw new ArgumentException("Health alert type is invalid.");
        var tenant = context.TenantId!.Value;
        var row = await db.AnimalHealthNotificationPreferences.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.TenantId == tenant && x.UserId == context.IdentityUserId && x.AlertType == request.AlertType, ct);
        if (row is null) db.AnimalHealthNotificationPreferences.Add(new AnimalHealthNotificationPreference
            { TenantId = tenant, UserId = context.IdentityUserId, AlertType = request.AlertType,
                IsEnabled = request.IsEnabled, UpdatedAtUtc = DateTimeOffset.UtcNow });
        else { row.IsEnabled = request.IsEnabled; row.UpdatedAtUtc = DateTimeOffset.UtcNow; }
        db.OperationalAuditLogs.Add(new OperationalAuditLog { TenantId = tenant, EntityType = "AnimalHealthNotificationPreference",
            EntityId = Guid.Empty, ActionName = "UpdatedByFarmer", PerformedBy = context.IdentityUserId,
            Timestamp = DateTimeOffset.UtcNow, Details = $"{request.AlertType}: {request.IsEnabled}." });
        await db.SaveChangesAsync(ct);
    }
}
