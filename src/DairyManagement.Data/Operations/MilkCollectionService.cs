using System.Data;
using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DairyManagement.Data.Operations;

public sealed class MilkCollectionService(
    ApplicationDbContext db,
    ITenantContext tenantContext,
    IMilkRateCalculator rateCalculator)
    : TenantOperationsServiceBase(db, tenantContext), IMilkCollectionService
{
    private static readonly DateTimeOffsetToBinaryConverter PersistedTimestampConverter = new();

    public async Task<MilkCollectionSettingsDetails?> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var settings = await Db.TenantMilkCollectionSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken);
        return settings is null ? null : ToDetails(settings);
    }

    public async Task<MilkCollectionSettingsDetails> SaveSettingsAsync(MilkCollectionSettingsRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        ValidateSettings(request);
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(request.TimeZoneId.Trim()); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("Enter a time zone recognized by this server, such as Asia/Kolkata."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The selected time zone is not valid on this server."); }

        var settings = await Db.TenantMilkCollectionSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken);
        var settingsAreNew = settings is null;
        if (settings is null)
        {
            settings = new TenantMilkCollectionSettings { TenantId = tenantId, TimeZoneId = request.TimeZoneId.Trim(), UpdatedBy = actor };
            Db.TenantMilkCollectionSettings.Add(settings);
        }
        var gpsSettingsChanged = settings.GpsPolicy != request.GpsPolicy
            || settings.MaximumGpsAccuracyMeters != request.MaximumGpsAccuracyMeters
            || settings.GpsRetentionDays != request.GpsRetentionDays;
        settings.TimeZoneId = request.TimeZoneId.Trim();
        settings.AllowedPastEntryDays = request.AllowedPastEntryDays;
        settings.AllowedFutureEntryDays = request.AllowedFutureEntryDays;
        settings.MinimumFatPercentage = request.MinimumFatPercentage;
        settings.MaximumFatPercentage = request.MaximumFatPercentage;
        settings.ReviewMinimumFatPercentage = request.ReviewMinimumFatPercentage;
        settings.ReviewMaximumFatPercentage = request.ReviewMaximumFatPercentage;
        settings.MinimumSNFPercentage = request.MinimumSNFPercentage;
        settings.MaximumSNFPercentage = request.MaximumSNFPercentage;
        settings.ReviewMinimumSNFPercentage = request.ReviewMinimumSNFPercentage;
        settings.ReviewMaximumSNFPercentage = request.ReviewMaximumSNFPercentage;
        settings.ReviewAboveQuantityLitres = request.ReviewAboveQuantityLitres;
        settings.GpsPolicy = request.GpsPolicy;
        settings.MaximumGpsAccuracyMeters = request.MaximumGpsAccuracyMeters;
        settings.GpsRetentionDays = request.GpsRetentionDays;
        if (!settingsAreNew && gpsSettingsChanged) settings.GpsPolicyRevision++;
        settings.UpdatedAtUtc = DateTimeOffset.UtcNow;
        settings.UpdatedBy = actor;
        AddAudit(tenantId, "MilkCollectionSettings", tenantId, "CollectionRulesUpdated", actor);
        await Db.SaveChangesAsync(cancellationToken);
        return ToDetails(settings);
    }

    public async Task<IReadOnlyList<MilkCollectionFarmerOption>> SearchFarmersAsync(string? search, int take,
        CancellationToken cancellationToken, DateOnly? collectionDate = null)
    {
        var tenantId = RequireTenantId();
        take = Math.Clamp(take, 1, 25);
        var query = Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FarmerCode.Contains(term) || x.FullName.Contains(term) || x.MobileNumber.Contains(term));
        }
        else return [];

        if (TenantContext.IsCollector)
        {
            var settings = await GetSettingsAsync(cancellationToken);
            if (settings is null) return [];
            var date = collectionDate ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
                TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)).DateTime);
            query = await RestrictFarmersToCollectorRoutesAsync(query, tenantId, date, cancellationToken);
        }

        return await query.OrderBy(x => x.FarmerCode).Take(take)
            .Select(x => new MilkCollectionFarmerOption(x.Id, x.FarmerCode, x.FullName, x.MobileNumber, x.Village))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MilkCollectionFarmerOption>> GetOfflineFarmersAsync(DateOnly? collectionDate, int take,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        take = Math.Clamp(take, 1, 5000);
        var settings = await GetSettingsAsync(cancellationToken);
        if (settings is null) return [];
        var query = Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive);
        if (TenantContext.IsCollector)
        {
            var day = collectionDate ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
                TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)).DateTime);
            query = await RestrictFarmersToCollectorRoutesAsync(query, tenantId, day, cancellationToken);
        }
        return await query.OrderBy(x => x.FarmerCode).Take(take)
            .Select(x => new MilkCollectionFarmerOption(x.Id, x.FarmerCode, x.FullName, x.MobileNumber, x.Village))
            .ToListAsync(cancellationToken);
    }

    public async Task<MilkCollectionCreateResult> CreateAsync(CreateMilkCollectionRequest request, CancellationToken cancellationToken)
        => await CreateCoreAsync(request, offlineSubmission: false, cancellationToken);

    public async Task<MilkCollectionCreateResult> CreateOfflineAsync(CreateMilkCollectionRequest request, CancellationToken cancellationToken)
        => await CreateCoreAsync(request, offlineSubmission: true, cancellationToken);

    private async Task<MilkCollectionCreateResult> CreateCoreAsync(CreateMilkCollectionRequest request, bool offlineSubmission,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        ValidateEntry(request);

        Guid? ownCollectorId = null;
        if (TenantContext.IsCollector)
        {
            ownCollectorId = await GetCurrentCollectorIdAsync(tenantId, cancellationToken);
            if (request.CollectorId.HasValue && request.CollectorId.Value != ownCollectorId.Value)
                throw new UnauthorizedAccessException("Collectors can record milk only under their own profile.");
        }

        var existing = await Db.MilkCollections.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.ClientEntryId == request.ClientEntryId, cancellationToken);
        if (existing is not null)
        {
            if (ownCollectorId.HasValue && existing.CollectorId != ownCollectorId.Value)
                throw new UnauthorizedAccessException("This entry ID belongs to another collector.");
            return await ResolveDuplicateAsync(existing, request, cancellationToken);
        }

        var settings = await Db.TenantMilkCollectionSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Set this dairy's milk collection rules before recording milk.");
        var location = ValidateGpsPolicy(request, settings, offlineSubmission);
        if (request.FatPercentage < settings.MinimumFatPercentage || request.FatPercentage > settings.MaximumFatPercentage)
            throw new OperationalOperationException("Fat is outside this dairy's allowed range.");
        if (request.SNFPercentage < settings.MinimumSNFPercentage || request.SNFPercentage > settings.MaximumSNFPercentage)
            throw new OperationalOperationException("SNF is outside this dairy's allowed range.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
        var now = DateTimeOffset.UtcNow;
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        if (request.CollectionDate < localToday.AddDays(-settings.AllowedPastEntryDays)
            || request.CollectionDate > localToday.AddDays(settings.AllowedFutureEntryDays))
            throw new OperationalOperationException("Collection date is outside the dairy's allowed entry window.");

        var farmer = await Db.Farmers.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == request.FarmerId && x.TenantId == tenantId && x.IsActive, cancellationToken)
            ?? throw new OperationalOperationException("Choose an active farmer from this dairy.");

        var collectorId = request.CollectorId;
        var routeId = request.RouteId;
        if (ownCollectorId.HasValue)
        {
            collectorId = ownCollectorId.Value;
        }

        if (collectorId.HasValue)
        {
            var collector = await Db.Collectors.AsNoTracking().SingleOrDefaultAsync(
                x => x.Id == collectorId.Value && x.TenantId == tenantId && x.IsActive, cancellationToken)
                ?? throw new OperationalOperationException("Choose an active collector from this dairy.");
            var assignment = await Db.CollectorRouteAssignments.AsNoTracking().SingleOrDefaultAsync(
                x => x.TenantId == tenantId && x.CollectorId == collector.Id && x.ShiftType == request.ShiftType
                    && x.EffectiveFrom <= request.CollectionDate
                    && (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= request.CollectionDate), cancellationToken)
                ?? throw new OperationalOperationException("The selected collector has no route assignment for this date and shift.");
            if (routeId.HasValue && routeId.Value != assignment.RouteId)
                throw new OperationalOperationException("The route does not match the collector's assignment for this date and shift.");
            routeId = assignment.RouteId;
        }

        if (routeId.HasValue)
        {
            var routeExists = await Db.CollectionRoutes.AnyAsync(
                x => x.Id == routeId.Value && x.TenantId == tenantId && x.IsActive, cancellationToken);
            if (!routeExists) throw new OperationalOperationException("Choose an active route from this dairy.");
            var farmerOnRoute = await Db.RouteVillages.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.RouteId == routeId.Value && x.IsActive)
                .Join(Db.Villages.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive),
                    link => new { link.VillageId, link.TenantId }, village => new { VillageId = village.Id, village.TenantId },
                    (link, village) => village)
                .AnyAsync(x => x.VillageName == farmer.Village && x.District == farmer.District && x.State == farmer.State, cancellationToken);
            if (!farmerOnRoute)
                throw new OperationalOperationException("This farmer's village is not mapped to the selected route.");
        }

        var warnings = new List<string>();
        if (request.FatPercentage < settings.ReviewMinimumFatPercentage || request.FatPercentage > settings.ReviewMaximumFatPercentage)
            warnings.Add("Fat reading is outside this dairy's usual review range.");
        if (request.SNFPercentage < settings.ReviewMinimumSNFPercentage || request.SNFPercentage > settings.ReviewMaximumSNFPercentage)
            warnings.Add("SNF reading is outside this dairy's usual review range.");
        if (settings.ReviewAboveQuantityLitres.HasValue && request.QuantityLitres > settings.ReviewAboveQuantityLitres.Value)
            warnings.Add("Quantity is above this dairy's review threshold.");

        var pricingTimestamp = request.ClientCreatedAtUtc?.ToUniversalTime() ?? now;
        var ledgerGoLiveAtUtc = await Db.Tenants.AsNoTracking()
            .Where(x => x.Id == tenantId).Select(x => (DateTimeOffset?)x.LedgerGoLiveAtUtc)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new OperationalOperationException("Farmer ledger cutover settings are missing. Apply the Module 6 database migration before recording milk.");
        var qualityTestingRequired = await Db.TenantQualityConfigurations.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.EffectiveFrom <= request.CollectionDate)
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.VersionNumber)
            .Select(x => x.QualityTestingRequired).FirstOrDefaultAsync(cancellationToken);
        var pricing = qualityTestingRequired
            ? new MilkPricingResult(MilkPricingStatus.PendingPricing, null, null, null, null, null,
                pricingTimestamp, "Tenant policy requires an accepted quality decision before pricing.")
            : await rateCalculator.CalculateAsync(tenantId, pricingTimestamp, request.MilkType,
                request.QuantityLitres, request.FatPercentage, request.SNFPercentage, cancellationToken);
        var collection = new MilkCollection
        {
            TenantId = tenantId,
            FarmerId = farmer.Id,
            CollectorId = collectorId,
            RouteId = routeId,
            CollectionDate = request.CollectionDate,
            CollectionTimeUtc = now,
            ShiftType = request.ShiftType,
            MilkType = request.MilkType,
            QuantityLitres = request.QuantityLitres,
            FatPercentage = request.FatPercentage,
            SNFPercentage = request.SNFPercentage,
            Latitude = location.Latitude,
            Longitude = location.Longitude,
            LocationAccuracyMeters = location.AccuracyMeters,
            LocationCapturedAtUtc = location.CapturedAtUtc,
            LocationCaptureStatus = location.Status,
            GpsPolicyRevision = settings.GpsPolicyRevision,
            LocationRetentionDays = location.Latitude.HasValue ? settings.GpsRetentionDays : null,
            RatePerLitre = pricing.RatePerLitre,
            TotalAmount = pricing.TotalAmount,
            MilkRateChartId = pricing.MilkRateChartId,
            MilkRateChartDetailId = pricing.MilkRateChartDetailId,
            PricingStatus = pricing.Status,
            CollectionStatus = warnings.Count == 0 ? MilkCollectionStatus.Recorded : MilkCollectionStatus.RequiresReview,
            SyncStatus = MilkCollectionSyncStatus.ServerRecorded,
            ClientEntryId = request.ClientEntryId,
            DeviceId = string.IsNullOrWhiteSpace(request.DeviceId) ? null : request.DeviceId.Trim(),
            ClientCreatedAtUtc = request.ClientCreatedAtUtc?.ToUniversalTime(),
            ServerReceivedAtUtc = now,
            CreatedAtUtc = now,
            CreatedBy = actor,
            ReviewReasons = warnings.Count == 0 ? null : string.Join(" ", warnings)
        };
        if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);

        await ApplyAnimalSourceAndWithdrawalHoldAsync(tenantId, actor, farmer.Id, collection, request, zone, cancellationToken);

        var audit = new OperationalAuditLog
        {
            TenantId = tenantId,
            EntityType = "MilkCollection",
            EntityId = collection.Id,
            ActionName = request.ClientCreatedAtUtc.HasValue
                ? warnings.Count == 0 ? "OfflineCollectionSynchronized" : "OfflineCollectionSynchronizedForReview"
                : warnings.Count == 0 ? "CollectionRecorded" : "CollectionRecordedForReview",
            PerformedBy = actor,
            Timestamp = now,
            Details = $"Farmer {farmer.FarmerCode}; {request.CollectionDate:yyyy-MM-dd}; {request.ShiftType}; {request.MilkType}; {request.QuantityLitres:0.###} L"
        };
        var pricingHistory = new MilkPricingHistory
        {
            TenantId = tenantId,
            MilkCollectionId = collection.Id,
            MilkRateChartId = pricing.MilkRateChartId,
            MilkRateChartDetailId = pricing.MilkRateChartDetailId,
            MilkType = request.MilkType,
            PricingStatus = pricing.Status,
            PricingAction = pricing.Status == MilkPricingStatus.Priced
                ? MilkPricingAction.CollectionAutomaticallyPriced
                : MilkPricingAction.CollectionCreatedPending,
            PricingTimestampUtc = pricing.PricingTimestampUtc,
            AppliedQuantityLitres = request.QuantityLitres,
            AppliedFatPercentage = request.FatPercentage,
            AppliedSNFPercentage = request.SNFPercentage,
            AppliedRatePerLitre = pricing.RatePerLitre,
            CalculatedAmount = pricing.TotalAmount,
            PricingReason = pricing.PendingReason,
            CalculatedAtUtc = now,
            CalculatedBy = actor
        };
        FarmerLedgerEntry? ledgerEntry = null;
        if (collection.CreatedAtUtc >= ledgerGoLiveAtUtc && pricing.Status == MilkPricingStatus.Priced
            && pricing.TotalAmount is decimal earnedAmount && earnedAmount > 0)
        {
            ledgerEntry = new FarmerLedgerEntry
            {
                TenantId = tenantId,
                FarmerId = farmer.Id,
                EntryDate = request.CollectionDate,
                EntryType = FarmerLedgerEntryType.MilkEarning,
                SourceType = FarmerLedgerSourceType.MilkCollection,
                SourceId = collection.Id,
                CreditAmount = earnedAmount,
                Description = $"Milk collection · {request.MilkType} · {request.QuantityLitres:0.###} L",
                PostedAtUtc = now,
                PostedBy = actor
            };
        }

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var cycle = FarmerSettlementCycleCalculator.Calculate(collection.CollectionDate);
            var cycleAlreadyFinalized = await Db.FarmerSettlements.AsNoTracking().AnyAsync(x => x.TenantId == tenantId
                && x.FarmerId == collection.FarmerId && x.CycleStartDate == cycle.StartDate
                && x.CycleEndDate == cycle.EndDate && x.Status == FarmerSettlementStatus.Finalized, cancellationToken);
            if (cycleAlreadyFinalized)
            {
                collection.CollectionStatus = MilkCollectionStatus.RequiresReview;
                collection.SyncStatus = MilkCollectionSyncStatus.Conflict;
                collection.ReviewReasons = string.Join(" ", new[] { collection.ReviewReasons,
                    "This entry arrived after its 10-day payment cycle was finalized. Owner review and a separate financial adjustment are required." }
                    .Where(x => !string.IsNullOrWhiteSpace(x)));
                audit.ActionName = "CollectionArrivedAfterSettlementFinalized";
                audit.Details += "; stored as a conflict for authorized financial review";
                ledgerEntry = null;
            }
            Db.MilkCollections.Add(collection);
            Db.OperationalAuditLogs.Add(audit);
            Db.MilkPricingHistories.Add(pricingHistory);
            if (ledgerEntry is not null) Db.FarmerLedgerEntries.Add(ledgerEntry);
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            Db.Entry(collection).State = EntityState.Detached;
            Db.Entry(audit).State = EntityState.Detached;
            Db.Entry(pricingHistory).State = EntityState.Detached;
            if (ledgerEntry is not null) Db.Entry(ledgerEntry).State = EntityState.Detached;
            var duplicate = await Db.MilkCollections.AsNoTracking().SingleOrDefaultAsync(
                x => x.TenantId == tenantId && x.ClientEntryId == request.ClientEntryId, cancellationToken);
            if (duplicate is null) throw;
            return await ResolveDuplicateAsync(duplicate, request, cancellationToken);
        }

        return new MilkCollectionCreateResult((await GetAsync(collection.Id, cancellationToken))!, false);
    }

    private async Task ApplyAnimalSourceAndWithdrawalHoldAsync(Guid tenantId, string actor, Guid farmerId,
        MilkCollection collection, CreateMilkCollectionRequest request, TimeZoneInfo zone, CancellationToken ct)
    {
        var sourceStatus = request.AnimalSourceStatus ?? AnimalMilkSourceStatus.MixedUnknown;
        if (!Enum.IsDefined(sourceStatus)) throw new OperationalOperationException("Animal milk source declaration is invalid.");
        var contributions = request.AnimalContributions ?? [];
        if (sourceStatus == AnimalMilkSourceStatus.KnownAnimalContributions)
        {
            if (!request.AnimalAllocationComplete || contributions.Count == 0
                || contributions.Sum(x => x.QuantityLitres) != collection.QuantityLitres)
                throw new OperationalOperationException("Known animal contributions must completely allocate the collection quantity.");
            if (contributions.Select(x => x.AnimalId).Distinct().Count() != contributions.Count
                || contributions.Any(x => x.AnimalId == Guid.Empty || x.QuantityLitres <= 0))
                throw new OperationalOperationException("Each animal contribution must be positive and list an animal once.");
        }
        else if (contributions.Count > 0)
            throw new OperationalOperationException("Animal contribution rows require the Known animal contributions declaration.");

        var animals = new Dictionary<Guid, Animal>();
        if (contributions.Count > 0)
        {
            var animalIds = contributions.Select(x => x.AnimalId).ToArray();
            animals = await Db.Animals.Where(x => x.TenantId == tenantId && x.FarmerId == farmerId && x.IsActive
                && x.Status == AnimalStatus.Active && animalIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            if (animals.Count != animalIds.Length) throw new OperationalOperationException("Every contributing animal must be active and belong to the selected farmer.");
            foreach (var contribution in contributions)
            {
                var animal = animals[contribution.AnimalId];
                var typeMatches = animal.Species == AnimalSpecies.Cow ? collection.MilkType == MilkType.Cow : collection.MilkType == MilkType.Buffalo;
                if (!typeMatches) throw new OperationalOperationException("Contributing animal species must match the collection milk type.");
                Db.AnimalMilkProductionRecords.Add(new AnimalMilkProductionRecord
                {
                    TenantId = tenantId, AnimalId = animal.Id, MilkCollectionId = collection.Id,
                    CollectionDate = collection.CollectionDate, ShiftType = collection.ShiftType,
                    QuantityLitres = contribution.QuantityLitres, FatPercentage = contribution.FatPercentage,
                    SNFPercentage = contribution.SNFPercentage, Source = AnimalMilkProductionSource.CollectionContribution,
                    IdempotencyKey = DeterministicAnimalContributionId(collection.ClientEntryId, animal.Id),
                    CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow
                });
            }
        }

        var localStart = DateTime.SpecifyKind(collection.CollectionDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var localEnd = DateTime.SpecifyKind(collection.CollectionDate.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var dayStartUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, zone), TimeSpan.Zero);
        var dayEndUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localEnd, zone), TimeSpan.Zero);
        var potentialRestrictions = await (from restriction in Db.MilkWithdrawalRestrictions
            join animal in Db.Animals on new { Id = restriction.AnimalId, restriction.TenantId } equals new { animal.Id, animal.TenantId }
            where restriction.TenantId == tenantId && animal.FarmerId == farmerId
                && (restriction.Status == MilkWithdrawalStatus.Active || restriction.Status == MilkWithdrawalStatus.AwaitingReview)
                && restriction.RestrictionStartAtUtc < dayEndUtc && restriction.RestrictionEndAtUtc >= dayStartUtc
            select new { Restriction = restriction, Animal = animal }).ToListAsync(ct);
        var matchedRestrictions = potentialRestrictions.Where(x => contributions.Any(c => c.AnimalId == x.Animal.Id)).ToArray();
        var knownAllocationExcludesRestrictedAnimals = sourceStatus == AnimalMilkSourceStatus.KnownAnimalContributions
            && request.AnimalAllocationComplete && contributions.Sum(x => x.QuantityLitres) == collection.QuantityLitres
            && matchedRestrictions.Length == 0;
        var declarationContradictsRecords = sourceStatus == AnimalMilkSourceStatus.FarmerDeclaredNoRestrictedAnimal
            && potentialRestrictions.Count > 0;
        var requiresHold = potentialRestrictions.Count > 0 && !knownAllocationExcludesRestrictedAnimals;

        var declaration = new RestrictedMilkDeclaration
        {
            TenantId = tenantId, MilkCollectionId = collection.Id,
            SourceStatus = declarationContradictsRecords ? AnimalMilkSourceStatus.MixedUnknown : sourceStatus,
            AnimalAllocationComplete = request.AnimalAllocationComplete && contributions.Sum(x => x.QuantityLitres) == collection.QuantityLitres,
            DeclaredBy = actor, DeclaredAtUtc = DateTimeOffset.UtcNow,
            PreWithdrawalReviewReasons = collection.ReviewReasons,
            Notes = declarationContradictsRecords
                ? "Farmer source declaration conflicts with recorded active withdrawal restrictions; marked mixed/unknown."
                : "Source declaration recorded at milk collection."
        };
        if (requiresHold)
        {
            declaration.SourceStatus = sourceStatus == AnimalMilkSourceStatus.KnownAnimalContributions
                ? AnimalMilkSourceStatus.IncompleteAllocation : declaration.SourceStatus;
            collection.IsWithdrawalHold = true;
            collection.CollectionStatus = MilkCollectionStatus.RequiresReview;
            var holdReason = declarationContradictsRecords
                ? "Farmer declared no restricted animals, but active restriction records overlap this collection date."
                : "Milk may include an animal under withdrawal restriction; veterinarian review is required before chilling receipt.";
            collection.ReviewReasons = string.IsNullOrWhiteSpace(collection.ReviewReasons)
                ? holdReason : $"{collection.ReviewReasons} {holdReason}";
            declaration.Notes = holdReason;
            foreach (var item in potentialRestrictions)
            {
                var contribution = contributions.SingleOrDefault(x => x.AnimalId == item.Animal.Id);
                var quantity = sourceStatus == AnimalMilkSourceStatus.KnownAnimalContributions && contribution is not null
                    ? contribution.QuantityLitres : collection.QuantityLitres;
                Db.MilkWithdrawalBatchLinks.Add(new MilkWithdrawalBatchLink
                {
                    TenantId = tenantId, RestrictionId = item.Restriction.Id, MilkCollectionId = collection.Id,
                    QuantityLitres = quantity, QuantityIsEstimated = contribution is null,
                    HoldReason = holdReason, CreatedAtUtc = DateTimeOffset.UtcNow
                });
            }
        }
        Db.RestrictedMilkDeclarations.Add(declaration);
    }

    private static Guid DeterministicAnimalContributionId(Guid collectionClientId, Guid animalId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{collectionClientId:N}:{animalId:N}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    public async Task<MilkCollectionPage> SearchAsync(string? search, DateOnly? from, DateOnly? to, Guid? farmerId, Guid? collectorId,
        Guid? routeId, ShiftType? shiftType, MilkType? milkType, MilkCollectionStatus? status,
        string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new OperationalOperationException("Start date must be on or before end date.");
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (TenantContext.IsCollector)
        {
            var ownCollector = await GetCurrentCollectorIdAsync(tenantId, cancellationToken);
            query = query.Where(x => x.CollectorId == ownCollector);
            if (collectorId.HasValue && collectorId.Value != ownCollector)
                throw new UnauthorizedAccessException("Collectors can view only their own entries.");
        }
        else if (collectorId.HasValue) query = query.Where(x => x.CollectorId == collectorId.Value);
        if (from.HasValue) query = query.Where(x => x.CollectionDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.CollectionDate <= to.Value);
        if (farmerId.HasValue) query = query.Where(x => x.FarmerId == farmerId.Value);
        if (routeId.HasValue) query = query.Where(x => x.RouteId == routeId.Value);
        if (shiftType.HasValue) query = query.Where(x => x.ShiftType == shiftType.Value);
        if (milkType.HasValue) query = query.Where(x => x.MilkType == milkType.Value);
        if (status.HasValue) query = query.Where(x => x.CollectionStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => Db.Farmers.Any(f => f.Id == c.FarmerId && f.TenantId == tenantId
                && (f.FarmerCode.Contains(term) || f.FullName.Contains(term) || f.MobileNumber.Contains(term))));
        }

        var total = await query.CountAsync(cancellationToken);
        query = ApplySort(query, sortBy, descending);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await query.Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        if (rows.Count == 0) return new MilkCollectionPage([], page, pageSize, total);

        var farmerIds = rows.Select(x => x.FarmerId).Distinct().ToArray();
        var collectorIds = rows.Where(x => x.CollectorId.HasValue).Select(x => x.CollectorId!.Value).Distinct().ToArray();
        var routeIds = rows.Where(x => x.RouteId.HasValue).Select(x => x.RouteId!.Value).Distinct().ToArray();
        var farmers = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && farmerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var collectors = await Db.Collectors.AsNoTracking().Where(x => x.TenantId == tenantId && collectorIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var routes = await Db.CollectionRoutes.AsNoTracking().Where(x => x.TenantId == tenantId && routeIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var items = rows.Select(x => new MilkCollectionListItem(x.Id, x.FarmerId, farmers[x.FarmerId].FarmerCode,
            farmers[x.FarmerId].FullName,
            x.CollectorId.HasValue && collectors.TryGetValue(x.CollectorId.Value, out var collector) ? collector.FullName : null,
            x.RouteId.HasValue && routes.TryGetValue(x.RouteId.Value, out var route) ? route.RouteName : null,
            x.CollectionDate, x.ShiftType, x.MilkType, x.QuantityLitres, x.FatPercentage, x.SNFPercentage,
            x.RatePerLitre, x.TotalAmount, x.PricingStatus, x.CollectionStatus, x.SyncStatus)).ToArray();
        return new MilkCollectionPage(items, page, pageSize, total);
    }

    public async Task<MilkCollectionDailySummary> GetDailySummaryAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var query = Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId && x.CollectionDate == date);
        if (TenantContext.IsCollector)
        {
            var ownCollector = await GetCurrentCollectorIdAsync(tenantId, cancellationToken);
            query = query.Where(x => x.CollectorId == ownCollector);
        }
        var rows = await query.Select(x => new { x.MilkType, x.QuantityLitres, x.CollectionStatus, x.PricingStatus, x.TotalAmount })
            .ToListAsync(cancellationToken);
        var pricedRows = rows.Where(x => x.PricingStatus == MilkPricingStatus.Priced).ToArray();
        return new MilkCollectionDailySummary(date, rows.Count, rows.Sum(x => x.QuantityLitres),
            rows.Where(x => x.MilkType == MilkType.Cow).Sum(x => x.QuantityLitres),
            rows.Where(x => x.MilkType == MilkType.Buffalo).Sum(x => x.QuantityLitres),
            rows.Count(x => x.CollectionStatus == MilkCollectionStatus.RequiresReview),
            rows.Count(x => x.PricingStatus == MilkPricingStatus.PendingPricing),
            pricedRows.Length == 0 ? null : pricedRows.Sum(x => x.TotalAmount));
    }

    public async Task<MilkCollectionDetails?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var query = Db.MilkCollections.AsNoTracking().Where(x => x.Id == id && x.TenantId == tenantId);
        if (TenantContext.IsCollector)
        {
            var ownCollector = await GetCurrentCollectorIdAsync(tenantId, cancellationToken);
            query = query.Where(x => x.CollectorId == ownCollector);
        }
        var item = await query.SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : await ToDetailsAsync(item, cancellationToken);
    }

    private async Task<MilkCollectionCreateResult> ResolveDuplicateAsync(MilkCollection existing, CreateMilkCollectionRequest request, CancellationToken cancellationToken)
    {
        var differentFields = new List<string>();
        if (existing.FarmerId != request.FarmerId) differentFields.Add(nameof(request.FarmerId));
        if (existing.CollectionDate != request.CollectionDate) differentFields.Add(nameof(request.CollectionDate));
        if (existing.ShiftType != request.ShiftType) differentFields.Add(nameof(request.ShiftType));
        if (existing.MilkType != request.MilkType) differentFields.Add(nameof(request.MilkType));
        if (existing.QuantityLitres != request.QuantityLitres) differentFields.Add(nameof(request.QuantityLitres));
        if (existing.FatPercentage != request.FatPercentage) differentFields.Add(nameof(request.FatPercentage));
        if (existing.SNFPercentage != request.SNFPercentage) differentFields.Add(nameof(request.SNFPercentage));
        if (existing.Latitude != request.Latitude) differentFields.Add(nameof(request.Latitude));
        if (existing.Longitude != request.Longitude) differentFields.Add(nameof(request.Longitude));
        if (existing.LocationAccuracyMeters != request.LocationAccuracyMeters) differentFields.Add(nameof(request.LocationAccuracyMeters));
        if (existing.LocationCapturedAtUtc != NormalizePersistedTimestamp(request.LocationCapturedAtUtc)) differentFields.Add(nameof(request.LocationCapturedAtUtc));
        if (existing.DeviceId != (string.IsNullOrWhiteSpace(request.DeviceId) ? null : request.DeviceId.Trim())) differentFields.Add(nameof(request.DeviceId));
        if (existing.ClientCreatedAtUtc != NormalizePersistedTimestamp(request.ClientCreatedAtUtc)) differentFields.Add(nameof(request.ClientCreatedAtUtc));
        if (request.CollectorId.HasValue && existing.CollectorId != request.CollectorId) differentFields.Add(nameof(request.CollectorId));
        if (request.RouteId.HasValue && existing.RouteId != request.RouteId) differentFields.Add(nameof(request.RouteId));
        if (differentFields.Count > 0)
            throw new OperationalOperationException($"This client entry ID was already used for different collection data ({string.Join(", ", differentFields)}).", isConflict: true);
        return new MilkCollectionCreateResult((await ToDetailsAsync(existing, cancellationToken)), true);
    }

    // SQLite tests use DateTimeOffsetToBinaryConverter, which trims sub-millisecond ticks.
    // SQL Server stores datetimeoffset at full precision, so keep the normalized UTC value there.
    private DateTimeOffset? NormalizePersistedTimestamp(DateTimeOffset? value)
    {
        if (!value.HasValue) return null;
        var utc = value.Value.ToUniversalTime();
        return string.Equals(Db.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal)
            ? PersistedTimestampConverter.ConvertFromProviderTyped(PersistedTimestampConverter.ConvertToProviderTyped(utc))
            : utc;
    }

    private async Task<MilkCollectionDetails> ToDetailsAsync(MilkCollection item, CancellationToken cancellationToken)
    {
        var canViewGps = await HasPermissionAsync(TenantMilkCollectionPermission.ViewGps, cancellationToken);
        var farmer = await Db.Farmers.AsNoTracking().Where(x => x.Id == item.FarmerId && x.TenantId == item.TenantId)
            .Select(x => new { x.FarmerCode, x.FullName }).SingleAsync(cancellationToken);
        var collectorName = item.CollectorId.HasValue
            ? await Db.Collectors.AsNoTracking().Where(x => x.Id == item.CollectorId && x.TenantId == item.TenantId)
                .Select(x => x.FullName).SingleOrDefaultAsync(cancellationToken)
            : null;
        var routeName = item.RouteId.HasValue
            ? await Db.CollectionRoutes.AsNoTracking().Where(x => x.Id == item.RouteId && x.TenantId == item.TenantId)
                .Select(x => x.RouteName).SingleOrDefaultAsync(cancellationToken)
            : null;
        return new MilkCollectionDetails(item.Id, item.TenantId, item.FarmerId, farmer.FarmerCode, farmer.FullName,
            item.CollectorId, collectorName, item.RouteId, routeName, item.CollectionDate, item.CollectionTimeUtc,
            item.ShiftType, item.MilkType, item.QuantityLitres, item.FatPercentage, item.SNFPercentage,
            item.RatePerLitre, item.TotalAmount, item.MilkRateChartId, item.MilkRateChartDetailId,
            item.PricingStatus, item.CollectionStatus, item.SyncStatus,
            canViewGps ? item.Latitude : null, canViewGps ? item.Longitude : null,
            canViewGps ? item.LocationAccuracyMeters : null, canViewGps ? item.LocationCapturedAtUtc : null,
            canViewGps ? item.LocationCaptureStatus : GpsCaptureStatus.NotProvided,
            canViewGps ? item.GpsPolicyRevision : 0, canViewGps ? item.LocationScrubbedAtUtc : null, item.ClientEntryId,
            item.DeviceId, item.ClientCreatedAtUtc, item.ServerReceivedAtUtc, item.CreatedAtUtc, item.CreatedBy,
            item.ReviewReasons, Convert.ToBase64String(item.RowVersion), item.IsWithdrawalHold);
    }

    private async Task<Guid> GetCurrentCollectorIdAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        return await Db.Collectors.AsNoTracking().Where(x => x.TenantId == tenantId && x.ApplicationUserId == userId && x.IsActive)
            .Select(x => x.Id).SingleOrDefaultAsync(cancellationToken) is var id && id != Guid.Empty
                ? id
                : throw new UnauthorizedAccessException("This login is not linked to an active collector profile.");
    }

    private async Task<IQueryable<Farmer>> RestrictFarmersToCollectorRoutesAsync(IQueryable<Farmer> query,
        Guid tenantId, DateOnly date, CancellationToken cancellationToken)
    {
        var collectorId = await GetCurrentCollectorIdAsync(tenantId, cancellationToken);
        return query.Where(farmer => Db.CollectorRouteAssignments.AsNoTracking().Any(assignment =>
            assignment.TenantId == tenantId && assignment.CollectorId == collectorId
            && assignment.EffectiveFrom <= date && (!assignment.EffectiveTo.HasValue || assignment.EffectiveTo.Value >= date)
            && Db.RouteVillages.AsNoTracking().Any(link => link.TenantId == tenantId && link.RouteId == assignment.RouteId
                && link.IsActive && Db.Villages.AsNoTracking().Any(village => village.TenantId == tenantId
                    && village.Id == link.VillageId && village.IsActive
                    && village.VillageName == farmer.Village && village.District == farmer.District && village.State == farmer.State))));
    }

    private static void ValidateEntry(CreateMilkCollectionRequest request)
    {
        if (request.FarmerId == Guid.Empty) throw new OperationalOperationException("Choose a farmer.");
        if (request.ClientEntryId == Guid.Empty) throw new OperationalOperationException("A client entry ID is required.");
        if (!Enum.IsDefined(request.ShiftType)) throw new OperationalOperationException("Choose Morning or Evening shift.");
        if (!Enum.IsDefined(request.MilkType)) throw new OperationalOperationException("Choose Cow or Buffalo milk.");
        if (request.QuantityLitres <= 0) throw new OperationalOperationException("Quantity must be greater than zero litres.");
        if (request.FatPercentage is < 0 or > 100) throw new OperationalOperationException("Fat must be between 0 and 100 percent.");
        if (request.SNFPercentage is < 0 or > 100) throw new OperationalOperationException("SNF must be between 0 and 100 percent.");
        if (request.Latitude.HasValue != request.Longitude.HasValue)
            throw new OperationalOperationException("Latitude and longitude must be supplied together.");
        if (request.Latitude.HasValue != request.LocationAccuracyMeters.HasValue
            || request.Latitude.HasValue != request.LocationCapturedAtUtc.HasValue)
            throw new OperationalOperationException("A GPS fix must include latitude, longitude, accuracy, and capture time together.");
        if (request.Latitude.HasValue && (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180))
            throw new OperationalOperationException("GPS coordinates are outside their valid ranges.");
        if (request.LocationAccuracyMeters is < 0 or > 1_000_000)
            throw new OperationalOperationException("GPS accuracy must be a non-negative number of metres.");
        if (!Enum.IsDefined(request.LocationCaptureStatus)) throw new OperationalOperationException("GPS capture status is invalid.");
        if (request.GpsPolicyRevision is < 1) throw new OperationalOperationException("GPS policy revision is invalid.");
        if (request.LocationCapturedAtUtc.HasValue && request.LocationCapturedAtUtc.Value > DateTimeOffset.UtcNow.AddMinutes(5))
            throw new OperationalOperationException("GPS capture time cannot be in the future.");
        if (request.DeviceId?.Length > 128) throw new OperationalOperationException("Device ID is too long.");
    }

    private static void ValidateSettings(MilkCollectionSettingsRequest request)
    {
        if (request.AllowedPastEntryDays is < 0 or > 3650 || request.AllowedFutureEntryDays is < 0 or > 3650)
            throw new OperationalOperationException("Entry windows must be between 0 and 3650 days.");
        if (request.ReviewAboveQuantityLitres is <= 0)
            throw new OperationalOperationException("The quantity review threshold must be greater than zero litres.");
        if (!Enum.IsDefined(request.GpsPolicy)) throw new OperationalOperationException("Choose a valid GPS policy.");
        if (request.MaximumGpsAccuracyMeters is <= 0 or > 1_000_000)
            throw new OperationalOperationException("Maximum GPS accuracy must be greater than zero metres.");
        if (request.GpsRetentionDays is < 1 or > 36_500)
            throw new OperationalOperationException("GPS retention must be between 1 and 36,500 days.");
        if (!request.GpsRetentionDays.HasValue)
            throw new OperationalOperationException("Set a GPS retention period for this dairy, including when GPS is optional.");
        if (request.GpsPolicy is TenantGpsPolicy.RequireWhenAvailable or TenantGpsPolicy.Strict
            && !request.MaximumGpsAccuracyMeters.HasValue)
            throw new OperationalOperationException("Required GPS policies need a maximum accepted accuracy.");
        ValidateBand(request.MinimumFatPercentage, request.MaximumFatPercentage,
            request.ReviewMinimumFatPercentage, request.ReviewMaximumFatPercentage, "Fat");
        ValidateBand(request.MinimumSNFPercentage, request.MaximumSNFPercentage,
            request.ReviewMinimumSNFPercentage, request.ReviewMaximumSNFPercentage, "SNF");
        if (string.IsNullOrWhiteSpace(request.TimeZoneId)) throw new OperationalOperationException("Choose the dairy's time zone.");
    }

    private static void ValidateBand(decimal hardMin, decimal hardMax, decimal reviewMin, decimal reviewMax, string label)
    {
        if (hardMin > hardMax || reviewMin > reviewMax || reviewMin < hardMin || reviewMax > hardMax)
            throw new OperationalOperationException($"{label} review limits must fit within the allowed {label} limits.");
    }

    private static MilkCollectionSettingsDetails ToDetails(TenantMilkCollectionSettings x) => new(x.TenantId,
        x.TimeZoneId, x.AllowedPastEntryDays, x.AllowedFutureEntryDays, x.MinimumFatPercentage,
        x.MaximumFatPercentage, x.ReviewMinimumFatPercentage, x.ReviewMaximumFatPercentage,
        x.MinimumSNFPercentage, x.MaximumSNFPercentage, x.ReviewMinimumSNFPercentage,
        x.ReviewMaximumSNFPercentage, x.ReviewAboveQuantityLitres, x.UpdatedAtUtc,
        x.GpsPolicy, x.GpsPolicyRevision, x.MaximumGpsAccuracyMeters, x.GpsRetentionDays);

    private static (decimal? Latitude, decimal? Longitude, decimal? AccuracyMeters, DateTimeOffset? CapturedAtUtc,
        GpsCaptureStatus Status) ValidateGpsPolicy(CreateMilkCollectionRequest request,
        TenantMilkCollectionSettings settings, bool offlineSubmission)
    {
        if (offlineSubmission && (settings.GpsPolicy == TenantGpsPolicy.Strict || request.GpsPolicyRevision.HasValue)
            && request.GpsPolicyRevision != settings.GpsPolicyRevision)
            throw new OperationalOperationException("The dairy GPS policy changed while this entry was offline. Keep the entry on this device, review the current policy, and resubmit it.", isConflict: true);

        var hasCoordinates = request.Latitude.HasValue;
        var status = request.LocationCaptureStatus;
        if (hasCoordinates && status == GpsCaptureStatus.NotProvided) status = GpsCaptureStatus.Captured;
        if (hasCoordinates && (request.LocationAccuracyMeters is null || request.LocationCapturedAtUtc is null))
            throw new OperationalOperationException("A GPS fix must include coordinates, accuracy, and capture time.");
        if (!hasCoordinates && status == GpsCaptureStatus.Captured)
            throw new OperationalOperationException("GPS status says a fix was captured, but its coordinates are missing.");
        if (settings.GpsPolicy == TenantGpsPolicy.Strict && (!hasCoordinates || status != GpsCaptureStatus.Captured))
            throw new OperationalOperationException("This dairy requires a valid GPS fix before a collection can be saved.");
        if (settings.GpsPolicy == TenantGpsPolicy.RequireWhenAvailable && !hasCoordinates
            && status is not (GpsCaptureStatus.PermissionDenied or GpsCaptureStatus.Unavailable or GpsCaptureStatus.Inaccurate))
            throw new OperationalOperationException("Record whether GPS permission was denied, GPS was unavailable, or the fix was too inaccurate.");
        if (status == GpsCaptureStatus.Inaccurate)
        {
            if (settings.GpsPolicy == TenantGpsPolicy.Strict)
                throw new OperationalOperationException("The GPS fix does not meet this dairy's accuracy requirement.");
            return hasCoordinates
                ? (request.Latitude, request.Longitude, request.LocationAccuracyMeters,
                    request.LocationCapturedAtUtc?.ToUniversalTime(), GpsCaptureStatus.Inaccurate)
                : (null, null, null, null, GpsCaptureStatus.Inaccurate);
        }
        if (hasCoordinates && !settings.GpsRetentionDays.HasValue)
            throw new OperationalOperationException("Set a GPS retention period before saving location data.");

        var accuracyTooLow = hasCoordinates && settings.MaximumGpsAccuracyMeters.HasValue
            && request.LocationAccuracyMeters > settings.MaximumGpsAccuracyMeters.Value;
        if (accuracyTooLow)
        {
            if (settings.GpsPolicy == TenantGpsPolicy.Strict)
                throw new OperationalOperationException("The GPS fix does not meet this dairy's accuracy requirement.");
            return (request.Latitude, request.Longitude, request.LocationAccuracyMeters,
                request.LocationCapturedAtUtc?.ToUniversalTime(), GpsCaptureStatus.Inaccurate);
        }
        if (!hasCoordinates) return (null, null, null, null, status);
        return (request.Latitude, request.Longitude, request.LocationAccuracyMeters,
            request.LocationCapturedAtUtc?.ToUniversalTime(), GpsCaptureStatus.Captured);
    }

    private async Task<bool> HasPermissionAsync(TenantMilkCollectionPermission permission, CancellationToken cancellationToken)
    {
        var tenantId = TenantContext.TenantId;
        var userId = TenantContext.UserId;
        return tenantId.HasValue && !string.IsNullOrWhiteSpace(userId)
            && await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId.Value
                && x.UserId == userId && x.Permission == permission && x.RevokedAtUtc == null, cancellationToken);
    }

    private IQueryable<MilkCollection> ApplySort(IQueryable<MilkCollection> query, string? sortBy, bool descending) =>
        (sortBy?.Trim().ToLowerInvariant(), descending) switch
        {
            ("quantity", false) => query.OrderBy(x => x.QuantityLitres).ThenByDescending(x => x.CollectionTimeUtc),
            ("quantity", true) => query.OrderByDescending(x => x.QuantityLitres).ThenByDescending(x => x.CollectionTimeUtc),
            ("farmer", false) => query.OrderBy(x => Db.Farmers.Where(f => f.Id == x.FarmerId && f.TenantId == x.TenantId)
                .Select(f => f.FarmerCode).First()).ThenByDescending(x => x.CollectionTimeUtc),
            ("farmer", true) => query.OrderByDescending(x => Db.Farmers.Where(f => f.Id == x.FarmerId && f.TenantId == x.TenantId)
                .Select(f => f.FarmerCode).First()).ThenByDescending(x => x.CollectionTimeUtc),
            ("date", false) => query.OrderBy(x => x.CollectionDate).ThenBy(x => x.ShiftType),
            ("date", true) => query.OrderByDescending(x => x.CollectionDate).ThenBy(x => x.ShiftType),
            _ => query.OrderByDescending(x => x.CollectionDate).ThenBy(x => x.ShiftType).ThenByDescending(x => x.CollectionTimeUtc)
        };
}

