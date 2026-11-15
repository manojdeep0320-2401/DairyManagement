using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class MilkQualityService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions, IMilkRateCalculator rateCalculator)
    : TenantOperationsServiceBase(db, tenantContext), IMilkQualityService
{
    public async Task<IReadOnlyList<MilkQualityCollectionDetails>> SearchAsync(DateOnly? from, DateOnly? to,
        Guid? farmerId, bool? unresolvedOnly, int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await RequireViewAsync(tenant, ct);
        if (from.HasValue && to.HasValue && to < from) throw new OperationalOperationException("End date must be on or after the start date.");
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);
        var query = Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenant);
        if (from.HasValue) query = query.Where(x => x.CollectionDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.CollectionDate <= to.Value);
        if (farmerId.HasValue) query = query.Where(x => x.FarmerId == farmerId.Value);
        if (TenantContext.IsCollector)
        {
            var actor = RequireUserId();
            query = query.Where(x => Db.Collectors.Any(c => c.TenantId == tenant && c.ApplicationUserId == actor && c.Id == x.CollectorId));
        }
        if (unresolvedOnly == true)
        {
            query = query.Where(x => x.PricingStatus != MilkPricingStatus.Priced ||
                (Db.TenantQualityConfigurations.Where(c => c.TenantId == tenant && c.EffectiveFrom <= x.CollectionDate)
                    .OrderByDescending(c => c.EffectiveFrom).ThenByDescending(c => c.VersionNumber)
                    .Select(c => c.QualityTestingRequired).FirstOrDefault() &&
                 !Db.MilkQualityDecisions.Any(d => d.TenantId == tenant && d.MilkCollectionId == x.Id)) ||
                Db.MilkQualityDecisions.Where(d => d.TenantId == tenant && d.MilkCollectionId == x.Id)
                    .OrderByDescending(d => d.SequenceNumber).Select(d => d.HeldQuantityLitres).FirstOrDefault() > 0 ||
                x.CollectionStatus == MilkCollectionStatus.RequiresReview || x.SyncStatus == MilkCollectionSyncStatus.Conflict);
        }
        var rows = await query.OrderByDescending(x => x.CollectionDate).ThenByDescending(x => x.CollectionTimeUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(x => x.Id).ToListAsync(ct);
        var results = new List<MilkQualityCollectionDetails>(rows.Count);
        foreach (var id in rows)
        {
            var detail = await GetCollectionCoreAsync(tenant, id, ct);
            if (detail is not null) results.Add(detail);
        }
        return results;
    }

    public async Task<MilkQualityCollectionDetails?> GetCollectionAsync(Guid collectionId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await RequireViewAsync(tenant, ct);
        var collection = await Db.MilkCollections.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == collectionId, ct);
        if (collection is null) return null;
        if (TenantContext.IsCollector && !await IsAssignedCollectorAsync(tenant, collection, ct)) return null;
        return await GetCollectionCoreAsync(tenant, collectionId, ct);
    }

    public async Task<IReadOnlyList<MilkQualityAlertDetails>> SearchAlertsAsync(DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken ct)
    {
        var rows = await SearchAsync(from, to, null, false, 1, 100, ct);
        var standardIds = rows.SelectMany(x => x.Samples).SelectMany(x => x.Attempts)
            .Where(x => x.StandardId.HasValue).Select(x => x.StandardId!.Value).Distinct().ToArray();
        var standards = standardIds.Length == 0 ? new Dictionary<Guid, MilkQualityStandard>()
            : await Db.MilkQualityStandards.AsNoTracking().Where(x => x.TenantId == RequireTenantId() && standardIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
        var alerts = new List<MilkQualityAlertDetails>();
        foreach (var collection in rows)
        {
            if (collection.CurrentDecision is { HeldQuantityLitres: > 0 } decision)
                alerts.Add(new($"{collection.CollectionId:N}:held:{decision.Id:N}", MilkQualityAlertType.HeldQuantity,
                    collection.CollectionId, collection.FarmerCode, collection.FarmerName, collection.CollectionDate,
                    $"{decision.HeldQuantityLitres:0.000} L is on quality hold. Decision: {decision.Reason}",
                    null, null, null, decision.DecidedAtUtc));
            if (collection.CurrentDecision is { RejectedQuantityLitres: > 0 } rejected)
                alerts.Add(new($"{collection.CollectionId:N}:rejected:{rejected.Id:N}", MilkQualityAlertType.RejectedQuantity,
                    collection.CollectionId, collection.FarmerCode, collection.FarmerName, collection.CollectionDate,
                    $"{rejected.RejectedQuantityLitres:0.000} L was rejected. Decision: {rejected.Reason}",
                    null, null, null, rejected.DecidedAtUtc));
            var pendingReasons = new List<string>();
            if (collection.QualityTestingRequired && collection.CurrentDecision is null) pendingReasons.Add("Required quality decision is missing.");
            if (collection.PricingStatus == MilkPricingStatus.RequiresReview) pendingReasons.Add("Pricing requires review.");
            if (collection.CollectionRequiresReview) pendingReasons.Add("The original collection requires operational review.");
            if (collection.SyncConflict) pendingReasons.Add("Offline synchronization has a conflict.");
            if (collection.CurrentDecision is { HeldQuantityLitres: > 0 }) pendingReasons.Add("Held milk must be resolved before settlement.");
            if (collection.Samples.SelectMany(x => x.Attempts).Any(x => x.AssessmentStatus == MilkQualityAssessmentStatus.Incomplete))
                pendingReasons.Add("A test is incomplete or uses units that do not match the approved standard.");
            if (pendingReasons.Count > 0)
                alerts.Add(new($"{collection.CollectionId:N}:pending-review", MilkQualityAlertType.PendingReview,
                    collection.CollectionId, collection.FarmerCode, collection.FarmerName, collection.CollectionDate,
                    string.Join(" ", pendingReasons), null, null, null,
                    collection.CurrentDecision?.DecidedAtUtc ?? collection.Samples.SelectMany(x => x.Attempts)
                        .Select(x => (DateTimeOffset?)x.TestedAtUtc).Max()
                        ?? new DateTimeOffset(collection.CollectionDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)));

            foreach (var sample in collection.Samples)
            foreach (var attempt in sample.Attempts)
            {
                if (attempt.StandardId is Guid standardId && standards.TryGetValue(standardId, out var standard))
                {
                    AddMeasurementAlert(MilkQualityAlertType.FatOutsideStandard, "Fat is outside the approved standard.",
                        attempt.FatPercentage, standard.MinimumFatPercentage, standard.MaximumFatPercentage);
                    AddMeasurementAlert(MilkQualityAlertType.SNFOutsideStandard, "SNF is outside the approved standard.",
                        attempt.SNFPercentage, standard.MinimumSNFPercentage, standard.MaximumSNFPercentage);
                    AddMeasurementAlert(MilkQualityAlertType.TemperatureOutsideStandard, "Temperature is outside the approved standard.",
                        attempt.TemperatureCelsius, standard.MinimumTemperatureCelsius, standard.MaximumTemperatureCelsius);
                    AddMeasurementAlert(MilkQualityAlertType.OtherMeasurementOutsideStandard, "Density is outside the approved standard.",
                        attempt.Density, standard.MinimumDensity, standard.MaximumDensity,
                        UnitMatches(attempt.DensityUnit, standard.DensityUnit));
                    AddMeasurementAlert(MilkQualityAlertType.OtherMeasurementOutsideStandard, "Acidity is outside the approved standard.",
                        attempt.Acidity, standard.MinimumAcidity, standard.MaximumAcidity,
                        UnitMatches(attempt.AcidityUnit, standard.AcidityUnit)
                            && string.Equals(attempt.AcidityMethod?.Trim(), standard.AcidityMethod?.Trim(), StringComparison.OrdinalIgnoreCase));
                }
                foreach (var assay in attempt.AdulterationTests ?? [])
                    if (assay.Result == MilkAdulterationResult.Positive)
                        alerts.Add(new($"{collection.CollectionId:N}:positive-assay:{assay.Id:N}", MilkQualityAlertType.PositiveAdulteration,
                            collection.CollectionId, collection.FarmerCode, collection.FarmerName, collection.CollectionDate,
                            $"Positive {assay.TestType} result was recorded. Review the result manually.", sample.Id,
                            attempt.Id, assay.Id, assay.TestedAtUtc));

                void AddMeasurementAlert(MilkQualityAlertType type, string summary, decimal? value, decimal? min, decimal? max,
                    bool unitMatches = true)
                {
                    if (unitMatches && value.HasValue && (min.HasValue && value < min || max.HasValue && value > max))
                        alerts.Add(new($"{collection.CollectionId:N}:standard:{attempt.Id:N}:{type}", type,
                            collection.CollectionId, collection.FarmerCode, collection.FarmerName, collection.CollectionDate,
                            summary, sample.Id, attempt.Id, null, attempt.TestedAtUtc));
                }
            }
        }
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);
        return alerts.DistinctBy(x => x.AlertKey).OrderByDescending(x => x.DetectedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray();
    }

    public async Task<Guid?> GetCollectionIdForSampleAsync(Guid sampleId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await RequireViewAsync(tenant, ct);
        var collectionId = await Db.MilkQualitySamples.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == sampleId)
            .Select(x => (Guid?)x.MilkCollectionId).SingleOrDefaultAsync(ct);
        if (!collectionId.HasValue) return null;
        var collection = await Db.MilkCollections.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == collectionId.Value, ct);
        if (TenantContext.IsCollector && !await IsAssignedCollectorAsync(tenant, collection, ct)) return null;
        return collectionId;
    }

    public async Task<MilkQualitySampleDetails> CreateSampleAsync(CreateMilkQualitySampleRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireRecordTestsAsync(tenant, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A unique sample request key is required.");
        var replay = await Db.MilkQualitySamples.AsNoTracking().Include(x => x.Attempts).ThenInclude(x => x.AdulterationTests)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (replay is not null)
        {
            if (replay.MilkCollectionId != request.MilkCollectionId || replay.SampleNumber != CleanOptional(request.SampleNumber)
                    && !string.IsNullOrWhiteSpace(request.SampleNumber))
                throw new OperationalOperationException("This sample request key was already used for different details.");
            return ToSampleDetails(replay, replay.Attempts.OrderBy(x => x.AttemptNumber).Select(ToTestDetails).ToArray());
        }
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.MilkCollectionId, ct)
            ?? throw new OperationalOperationException("Milk collection not found in this dairy.");
        if (TenantContext.IsCollector && !await IsAssignedCollectorAsync(tenant, collection, ct))
            throw new UnauthorizedAccessException("Collectors can record quality samples only for their assigned collection entries.");
        await EnsureCollectionOpenAsync(tenant, collection, ct);
        var collectedAt = request.CollectedAtUtc?.ToUniversalTime() ?? DateTimeOffset.UtcNow;
        if (collectedAt > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Sample time cannot be in the future.");
        var sampleNo = string.IsNullOrWhiteSpace(request.SampleNumber)
            ? $"Q-{collection.CollectionDate:yyyyMMdd}-{Guid.NewGuid():N}"[..26]
            : request.SampleNumber.Trim();
        if (sampleNo.Length > 80) throw new OperationalOperationException("Sample number cannot exceed 80 characters.");
        if (await Db.MilkQualitySamples.AnyAsync(x => x.TenantId == tenant && x.SampleNumber == sampleNo, ct))
            throw new OperationalOperationException("That sample number is already used in this dairy.");
        var item = new MilkQualitySample
        {
            TenantId = tenant, MilkCollectionId = collection.Id, IdempotencyKey = request.IdempotencyKey, SampleNumber = sampleNo,
            SampleType = MilkQualitySampleType.Routine, CollectedAtUtc = collectedAt,
            CollectedBy = actor, CreatedBy = actor, Notes = CleanOptional(request.Notes)
        };
        Touch(item);
        Db.MilkQualitySamples.Add(item);
        AddAudit(tenant, "MilkQualitySample", item.Id, "SampleCreated", actor,
            $"Collection {collection.Id}; sample {sampleNo}; collection quantity {collection.QuantityLitres:0.000} L.");
        await Db.SaveChangesAsync(ct);
        return ToSampleDetails(item, []);
    }

    public async Task<MilkQualityTestAttemptDetails> RecordTestAsync(Guid sampleId,
        RecordMilkQualityTestRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireRecordTestsAsync(tenant, ct);
        ValidateTestRequest(request);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A unique test attempt request key is required.");
        var replay = await Db.MilkQualityTestAttempts.AsNoTracking().Include(x => x.AdulterationTests)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (replay is not null)
        {
            var replayAssay = replay.AdulterationTests.SingleOrDefault(x => x.TestType == request.AdulterationTestType);
            if (replay.MilkQualitySampleId != sampleId || replay.FatPercentage != request.FatPercentage
                || replay.SNFPercentage != request.SNFPercentage || replay.TemperatureCelsius != request.TemperatureCelsius
                || replay.Density != request.Density || replay.DensityUnit != CleanOptional(request.DensityUnit)
                || replay.Acidity != request.Acidity || replay.AcidityUnit != CleanOptional(request.AcidityUnit)
                || replay.AcidityMethod != CleanOptional(request.AcidityMethod)
                || replayAssay?.Result != request.AdulterationResult
                || replayAssay?.Method != CleanOptional(request.AdulterationMethod)
                || replay.TestMethod != request.TestMethod.Trim() || replay.DeviceId != CleanOptional(request.DeviceId)
                || replay.TestedAtUtc != request.TestedAtUtc.ToUniversalTime()
                || replay.Notes != CleanOptional(request.Notes) || replay.TestedBy != actor)
                throw new OperationalOperationException("This test request key was already used for different result details.");
            return ToTestDetails(replay);
        }
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var sample = await Db.MilkQualitySamples.Include(x => x.Attempts)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == sampleId, ct)
            ?? throw new OperationalOperationException("Quality sample not found in this dairy.");
        if (sample.Status == MilkQualitySampleStatus.Cancelled) throw new OperationalOperationException("A cancelled sample cannot be tested.");
        var collection = await Db.MilkCollections.SingleAsync(x => x.TenantId == tenant && x.Id == sample.MilkCollectionId, ct);
        if (TenantContext.IsCollector && !await IsAssignedCollectorAsync(tenant, collection, ct))
            throw new UnauthorizedAccessException("Collectors can record quality tests only for their assigned collection entries.");
        await EnsureCollectionOpenAsync(tenant, collection, ct);
        MilkQualityRetestRequest? retest = null;
        var attemptNumber = sample.Attempts.Count + 1;
        if (attemptNumber > 1)
        {
            retest = await Db.MilkQualityRetestRequests.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.MilkQualitySampleId == sample.Id && x.Status == MilkQualityRetestStatus.Approved, ct);
            if (retest is null) throw new OperationalOperationException("A new test attempt requires an approved retest request.");
        }
        var standard = await Db.MilkQualityStandards.AsNoTracking().Where(x => x.TenantId == tenant
                && x.MilkType == collection.MilkType && x.EffectiveFrom <= collection.CollectionDate
                && (!x.EffectiveTo.HasValue || collection.CollectionDate < x.EffectiveTo.Value)
                && (x.Status == MilkQualityStandardStatus.Approved || x.Status == MilkQualityStandardStatus.Retired))
            .SingleOrDefaultAsync(ct);
        var assessment = Assess(request, standard);
        var testedAt = request.TestedAtUtc.ToUniversalTime();
        if (testedAt > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Test time cannot be in the future.");
        var test = new MilkQualityTestAttempt
        {
            TenantId = tenant, MilkQualitySampleId = sample.Id, IdempotencyKey = request.IdempotencyKey, AttemptNumber = attemptNumber,
            MilkQualityStandardId = standard?.Id, AssessmentStatus = assessment,
            FatPercentage = request.FatPercentage, SNFPercentage = request.SNFPercentage,
            TemperatureCelsius = request.TemperatureCelsius, Density = request.Density,
            DensityUnit = CleanOptional(request.DensityUnit), Acidity = request.Acidity,
            AcidityUnit = CleanOptional(request.AcidityUnit), AcidityMethod = CleanOptional(request.AcidityMethod),
            TestMethod = request.TestMethod.Trim(), DeviceId = CleanOptional(request.DeviceId),
            TestedAtUtc = testedAt, TestedBy = actor, Notes = CleanOptional(request.Notes)
        };
        var adulterationTest = new MilkAdulterationTest
        {
            TenantId = tenant, MilkQualityTestAttemptId = test.Id, IdempotencyKey = request.IdempotencyKey,
            TestType = request.AdulterationTestType, Result = request.AdulterationResult,
            Method = CleanOptional(request.AdulterationMethod), Notes = CleanOptional(request.Notes),
            TestedAtUtc = testedAt, TestedBy = actor
        };
        test.AdulterationTests.Add(adulterationTest);
        Db.MilkQualityTestAttempts.Add(test);
        sample.Status = MilkQualitySampleStatus.Tested;
        Touch(sample);
        if (retest is not null)
        {
            retest.Status = MilkQualityRetestStatus.Consumed;
            retest.ConsumedAtUtc = DateTimeOffset.UtcNow;
            retest.ConsumedTestAttemptId = test.Id;
            if (!Db.Database.IsSqlServer()) retest.RowVersion = RandomNumberGenerator.GetBytes(8);
            Db.MilkQualityRetestHistories.Add(new MilkQualityRetestHistory
            {
                TenantId = tenant, MilkQualityRetestRequestId = retest.Id,
                Action = MilkQualityRetestHistoryAction.Consumed, PerformedBy = actor,
                PerformedAtUtc = retest.ConsumedAtUtc.Value, Reason = retest.ReviewReason,
                MilkQualityTestAttemptId = test.Id
            });
        }
        AddAudit(tenant, "MilkQualityTestAttempt", test.Id, "TestRecorded", actor,
            $"Sample {sample.SampleNumber}; attempt {attemptNumber}; adulteration {adulterationTest.TestType}={adulterationTest.Result}; assessment {assessment}.");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToTestDetails(test);
    }

    public async Task<MilkAdulterationTestDetails> RecordAdulterationTestAsync(Guid sampleId, Guid testAttemptId,
        RecordMilkAdulterationTestRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireRecordTestsAsync(tenant, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A unique adulteration test request key is required.");
        if (!Enum.IsDefined(request.TestType) || !Enum.IsDefined(request.Result))
            throw new OperationalOperationException("Choose a valid adulteration test type and result.");
        if (request.TestedAtUtc == DateTimeOffset.MinValue || request.TestedAtUtc > DateTimeOffset.UtcNow.AddMinutes(5))
            throw new OperationalOperationException("Enter a valid test timestamp that is not in the future.");
        var testedAt = request.TestedAtUtc.ToUniversalTime();
        var method = CleanOptional(request.Method);
        var notes = CleanOptional(request.Notes);
        var evidence = CleanOptional(request.EvidenceReference);
        var replay = await Db.MilkAdulterationTests.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (replay is not null)
        {
            if (replay.MilkQualityTestAttemptId != testAttemptId || replay.TestType != request.TestType
                || replay.Result != request.Result || replay.Method != method || replay.TestedAtUtc != testedAt
                || replay.Notes != notes || replay.EvidenceReference != evidence || replay.TestedBy != actor)
                throw new OperationalOperationException("This adulteration request key was already used for different details.");
            return ToAdulterationDetails(replay);
        }

        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var attempt = await Db.MilkQualityTestAttempts.Include(x => x.AdulterationTests)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == testAttemptId && x.MilkQualitySampleId == sampleId, ct)
            ?? throw new OperationalOperationException("Test attempt not found for this sample.");
        var sample = await Db.MilkQualitySamples.SingleAsync(x => x.TenantId == tenant && x.Id == sampleId, ct);
        var collection = await Db.MilkCollections.SingleAsync(x => x.TenantId == tenant && x.Id == sample.MilkCollectionId, ct);
        if (TenantContext.IsCollector && !await IsAssignedCollectorAsync(tenant, collection, ct))
            throw new UnauthorizedAccessException("Collectors can record assays only for their assigned collection entries.");
        await EnsureCollectionOpenAsync(tenant, collection, ct);
        if (attempt.AdulterationTests.Any(x => x.TestType == request.TestType))
            throw new OperationalOperationException("This adulteration assay type already has an immutable result for this attempt. Use an approved retest to record a new attempt.");

        var assay = new MilkAdulterationTest
        {
            TenantId = tenant, MilkQualityTestAttemptId = attempt.Id, IdempotencyKey = request.IdempotencyKey,
            TestType = request.TestType, Result = request.Result, Method = method, Notes = notes,
            EvidenceReference = evidence, TestedAtUtc = testedAt, TestedBy = actor
        };
        attempt.AdulterationTests.Add(assay);
        Db.MilkAdulterationTests.Add(assay);
        AddAudit(tenant, "MilkAdulterationTest", assay.Id, "AdulterationTestRecorded", actor,
            $"Collection {collection.Id}; attempt {attempt.AttemptNumber}; {assay.TestType}={assay.Result}; method {assay.Method ?? "unspecified"}.");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToAdulterationDetails(assay);
    }

    public async Task<MilkQualityRetestDetails> RequestRetestAsync(Guid sampleId,
        RequestMilkRetestRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireRetestRequestAsync(tenant, ct);
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Reason))
            throw new OperationalOperationException("A unique request key and reason are required.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var sample = await Db.MilkQualitySamples.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == sampleId, ct)
            ?? throw new OperationalOperationException("Quality sample not found in this dairy.");
        var collection = await Db.MilkCollections.SingleAsync(x => x.TenantId == tenant && x.Id == sample.MilkCollectionId, ct);
        await EnsureCollectionOpenAsync(tenant, collection, ct);
        var replay = await Db.MilkQualityRetestRequests.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (replay is not null)
        {
            if (replay.MilkQualitySampleId != sampleId || replay.RequiredReason != request.Reason.Trim())
                throw new OperationalOperationException("This request key was already used for different retest details.");
            await tx.CommitAsync(ct);
            return await GetRetestDetailsAsync(tenant, replay.Id, ct);
        }
        var active = await Db.MilkQualityRetestRequests.AnyAsync(x => x.TenantId == tenant && x.MilkQualitySampleId == sampleId
            && (x.Status == MilkQualityRetestStatus.PendingApproval || x.Status == MilkQualityRetestStatus.Approved), ct);
        if (active) throw new OperationalOperationException("This sample already has a pending or unused approved retest request.");
        if (!await Db.MilkQualityTestAttempts.AnyAsync(x => x.TenantId == tenant && x.MilkQualitySampleId == sampleId, ct))
            throw new OperationalOperationException("A retest request can be created only after an initial test attempt.");
        var item = new MilkQualityRetestRequest
        {
            TenantId = tenant, MilkQualitySampleId = sampleId, IdempotencyKey = request.IdempotencyKey,
            RequiredReason = request.Reason.Trim(), RequestedBy = actor
        };
        Touch(item);
        Db.MilkQualityRetestRequests.Add(item);
        Db.MilkQualityRetestHistories.Add(new MilkQualityRetestHistory
        {
            TenantId = tenant, MilkQualityRetestRequestId = item.Id, Action = MilkQualityRetestHistoryAction.Requested,
            PerformedBy = actor, PerformedAtUtc = item.RequestedAtUtc, Reason = item.RequiredReason
        });
        AddAudit(tenant, "MilkQualityRetestRequest", item.Id, "RetestRequested", actor,
            $"Sample {sample.SampleNumber}; reason: {item.RequiredReason}");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetRetestDetailsAsync(tenant, item.Id, ct);
    }

    public async Task<MilkQualityRetestDetails> ReviewRetestAsync(Guid requestId,
        ReviewMilkRetestRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireRetestApprovalAsync(tenant, ct);
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new OperationalOperationException("Enter the review reason.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await Db.MilkQualityRetestRequests.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == requestId, ct)
            ?? throw new OperationalOperationException("Retest request not found in this dairy.");
        if (item.Status != MilkQualityRetestStatus.PendingApproval)
            throw new OperationalOperationException("Only a pending retest request can be reviewed.");
        CheckVersion(request.ExpectedRowVersion, item.RowVersion);
        item.Status = request.Approve ? MilkQualityRetestStatus.Approved : MilkQualityRetestStatus.Rejected;
        item.ReviewedBy = actor;
        item.ReviewedAtUtc = DateTimeOffset.UtcNow;
        item.ReviewReason = request.Reason.Trim();
        Touch(item);
        Db.MilkQualityRetestHistories.Add(new MilkQualityRetestHistory
        {
            TenantId = tenant, MilkQualityRetestRequestId = item.Id,
            Action = request.Approve ? MilkQualityRetestHistoryAction.Approved : MilkQualityRetestHistoryAction.Rejected,
            PerformedBy = actor, PerformedAtUtc = item.ReviewedAtUtc.Value, Reason = item.ReviewReason
        });
        AddAudit(tenant, "MilkQualityRetestRequest", item.Id, request.Approve ? "RetestApproved" : "RetestRejected", actor,
            item.ReviewReason);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetRetestDetailsAsync(tenant, item.Id, ct);
    }

    public async Task<MilkQualityDecisionDetails> RecordDecisionAsync(Guid collectionId,
        RecordMilkQualityDecisionRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        await RequireDecisionAsync(tenant, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A unique decision request key is required.");
        if (request.Allocations is null) throw new OperationalOperationException("Provide accepted test allocations, or use zero accepted litres.");
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new OperationalOperationException("A decision reason is required.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var replay = await Db.MilkQualityDecisions.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (replay is not null)
        {
            if (replay.MilkCollectionId != collectionId || replay.RejectedQuantityLitres != request.RejectedQuantityLitres
                || replay.HeldQuantityLitres != request.HeldQuantityLitres || replay.RequiredReason != request.Reason.Trim()
                || replay.RetestRequestId != request.RetestRequestId)
                throw new OperationalOperationException("This decision request key was already used for different details.");
            var priorAllocations = await Db.MilkQualityDecisionAllocations.AsNoTracking().Where(x => x.TenantId == tenant
                && x.MilkQualityDecisionId == replay.Id).ToListAsync(ct);
            if (priorAllocations.Count != request.Allocations.Count || priorAllocations.Any(x => !request.Allocations.Any(a =>
                    a.TestAttemptId == x.MilkQualityTestAttemptId && a.AcceptedQuantityLitres == x.AcceptedQuantityLitres)))
                throw new OperationalOperationException("This decision request key was already used for different test allocations.");
            await tx.CommitAsync(ct);
            return await GetDecisionDetailsAsync(tenant, replay.Id, ct);
        }
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == collectionId, ct)
            ?? throw new OperationalOperationException("Milk collection not found in this dairy.");
        await EnsureCollectionOpenAsync(tenant, collection, ct);
        if (string.IsNullOrWhiteSpace(request.ExpectedCollectionRowVersion))
            throw new OperationalOperationException("Refresh the collection and submit its concurrency token before deciding.");
        CheckVersion(request.ExpectedCollectionRowVersion, collection.RowVersion);
        var total = request.Allocations.Sum(x => x.AcceptedQuantityLitres) + request.RejectedQuantityLitres + request.HeldQuantityLitres;
        if (total != collection.QuantityLitres)
            throw new OperationalOperationException($"Accepted, rejected, and held quantities must total exactly {collection.QuantityLitres:0.000} L.");
        if (request.Allocations.Any(x => x.AcceptedQuantityLitres <= 0)
            || request.Allocations.Select(x => x.TestAttemptId).Distinct().Count() != request.Allocations.Count)
            throw new OperationalOperationException("Accepted test allocations must be positive and each test may appear once.");
        if (request.RejectedQuantityLitres < 0 || request.HeldQuantityLitres < 0)
            throw new OperationalOperationException("Rejected and held quantities cannot be negative.");
        var tests = await (from test in Db.MilkQualityTestAttempts
            join sample in Db.MilkQualitySamples on new { test.MilkQualitySampleId, test.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            where test.TenantId == tenant && request.Allocations.Select(a => a.TestAttemptId).Contains(test.Id)
                && sample.MilkCollectionId == collection.Id
            select test).ToListAsync(ct);
        if (tests.Count != request.Allocations.Count)
            throw new OperationalOperationException("Every accepted quantity must reference a test from this collection.");
        if (request.Allocations.Any(a => tests.Single(t => t.Id == a.TestAttemptId).FatPercentage is null
                || tests.Single(t => t.Id == a.TestAttemptId).SNFPercentage is null))
            throw new OperationalOperationException("Accepted milk can be priced only from a test with both Fat and SNF results.");
        if (request.Allocations.Any(a => tests.Single(t => t.Id == a.TestAttemptId).AssessmentStatus == MilkQualityAssessmentStatus.Incomplete))
            throw new OperationalOperationException("Accepted milk has incomplete measurements or unit mismatches under its approved standard. Complete a valid test attempt before acceptance.");
        if (!await Db.MilkQualityTestAttempts.AnyAsync(x => x.TenantId == tenant &&
                Db.MilkQualitySamples.Any(s => s.TenantId == tenant && s.Id == x.MilkQualitySampleId && s.MilkCollectionId == collection.Id), ct))
            throw new OperationalOperationException("At least one quality test result is required before deciding this collection.");
        if (request.RetestRequestId.HasValue)
        {
            var retest = await Db.MilkQualityRetestRequests.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.Id == request.RetestRequestId.Value && x.Status == MilkQualityRetestStatus.Consumed, ct);
            if (retest is null || !await Db.MilkQualitySamples.AnyAsync(x => x.TenantId == tenant
                    && x.Id == retest.MilkQualitySampleId && x.MilkCollectionId == collection.Id, ct))
                throw new OperationalOperationException("The selected retest must be approved, completed, and linked to this collection.");
            if (request.Allocations.Count > 0 && !tests.Any(t => t.MilkQualitySampleId == retest.MilkQualitySampleId))
                throw new OperationalOperationException("Accepted allocation must include the completed approved retest result.");
        }
        var latest = await Db.MilkQualityDecisions.Where(x => x.TenantId == tenant && x.MilkCollectionId == collection.Id)
            .OrderByDescending(x => x.SequenceNumber).Select(x => (int?)x.SequenceNumber).FirstOrDefaultAsync(ct) ?? 0;
        var accepted = request.Allocations.Sum(x => x.AcceptedQuantityLitres);
        var status = accepted == collection.QuantityLitres ? MilkQualityDecisionStatus.Accepted
            : accepted == 0 && request.HeldQuantityLitres == collection.QuantityLitres ? MilkQualityDecisionStatus.OnHold
            : accepted == 0 && request.RejectedQuantityLitres == collection.QuantityLitres ? MilkQualityDecisionStatus.Rejected
            : MilkQualityDecisionStatus.PartiallyAccepted;
        var decision = new MilkQualityDecision
        {
            TenantId = tenant, MilkCollectionId = collection.Id, IdempotencyKey = request.IdempotencyKey, SequenceNumber = latest + 1,
            Status = status, AcceptedQuantityLitres = accepted, RejectedQuantityLitres = request.RejectedQuantityLitres,
            HeldQuantityLitres = request.HeldQuantityLitres, RequiredReason = request.Reason.Trim(),
            RetestRequestId = request.RetestRequestId, DecidedBy = actor
        };
        Db.MilkQualityDecisions.Add(decision);
        foreach (var allocation in request.Allocations)
            decision.Allocations.Add(new MilkQualityDecisionAllocation
            {
                TenantId = tenant, MilkQualityDecisionId = decision.Id,
                MilkQualityTestAttemptId = allocation.TestAttemptId,
                AcceptedQuantityLitres = allocation.AcceptedQuantityLitres
            });
        AddAudit(tenant, "MilkQualityDecision", decision.Id, "DecisionRecorded", actor,
            $"Collection {collection.Id}; accepted {accepted:0.000} L, rejected {request.RejectedQuantityLitres:0.000} L, held {request.HeldQuantityLitres:0.000} L; {decision.RequiredReason}");
        collection.UpdatedAtUtc = DateTimeOffset.UtcNow;
        collection.UpdatedBy = actor;
        if (!Db.Database.IsSqlServer()) collection.RowVersion = RandomNumberGenerator.GetBytes(8);
        await Db.SaveChangesAsync(ct);
        var priced = await PriceDecisionInTransactionAsync(tenant, collection, decision, actor, ct);
        await Db.SaveChangesAsync(ct);
        var target = priced ? await GetDecisionAmountAsync(tenant, decision.Id, ct) : 0m;
        await PostLedgerDeltaAsync(tenant, collection, decision.Id, FarmerLedgerSourceType.MilkQualityDecision,
            target, actor, ct);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetDecisionDetailsAsync(tenant, decision.Id, ct);
    }

    public async Task<bool> PriceAcceptedDecisionAsync(Guid collectionId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var actor = RequireUserId();
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and Managers can process quality pricing.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == collectionId, ct);
        if (collection is null) return false;
        await EnsureCollectionOpenAsync(tenant, collection, ct);
        var decision = await Db.MilkQualityDecisions.Include(x => x.Allocations)
            .Where(x => x.TenantId == tenant && x.MilkCollectionId == collectionId)
            .OrderByDescending(x => x.SequenceNumber).FirstOrDefaultAsync(ct);
        if (decision is null || decision.AcceptedQuantityLitres <= 0 || collection.PricingStatus != MilkPricingStatus.PendingPricing)
        {
            await tx.RollbackAsync(ct);
            return false;
        }
        var alreadyPriced = await Db.MilkQualityPriceSegments.AnyAsync(x => x.TenantId == tenant
            && x.MilkQualityDecisionId == decision.Id && x.Status == MilkPricingStatus.Priced, ct);
        if (alreadyPriced) { await tx.CommitAsync(ct); return true; }
        var priced = await PriceDecisionInTransactionAsync(tenant, collection, decision, actor, ct);
        if (!priced) { await tx.CommitAsync(ct); return false; }
        await Db.SaveChangesAsync(ct);
        var amount = await GetDecisionAmountAsync(tenant, decision.Id, ct);
        await PostLedgerDeltaAsync(tenant, collection, decision.Id, FarmerLedgerSourceType.MilkQualityPricing,
            amount, actor, ct);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task<bool> PriceDecisionInTransactionAsync(Guid tenant, MilkCollection collection,
        MilkQualityDecision decision, string actor, CancellationToken ct)
    {
        if (decision.AcceptedQuantityLitres <= 0)
        {
            collection.PricingStatus = MilkPricingStatus.PendingPricing;
            collection.RatePerLitre = null;
            collection.TotalAmount = null;
            collection.MilkRateChartId = null;
            collection.MilkRateChartDetailId = null;
            collection.UpdatedAtUtc = DateTimeOffset.UtcNow;
            collection.UpdatedBy = actor;
            AddPricingHistory(tenant, collection, decision, null, null, actor,
                "No accepted quantity is payable under the current decision.", MilkPricingStatus.PendingPricing);
            return false;
        }
        var allocations = await (from allocation in Db.MilkQualityDecisionAllocations
            join test in Db.MilkQualityTestAttempts on new { allocation.MilkQualityTestAttemptId, allocation.TenantId } equals new { MilkQualityTestAttemptId = test.Id, test.TenantId }
            where allocation.TenantId == tenant && allocation.MilkQualityDecisionId == decision.Id
            orderby allocation.Id
            select new { Allocation = allocation, Test = test }).ToListAsync(ct);
        if (allocations.Sum(x => x.Allocation.AcceptedQuantityLitres) != decision.AcceptedQuantityLitres)
            throw new OperationalOperationException("Accepted test allocations no longer reconcile with the saved quality decision.");
        var timestamp = collection.ClientCreatedAtUtc ?? collection.CollectionTimeUtc;
        var quotes = new List<(MilkQualityDecisionAllocation Allocation, MilkQualityTestAttempt Test, MilkPricingResult Quote)>();
        foreach (var row in allocations)
        {
            var quote = await rateCalculator.CalculateAsync(tenant, timestamp, collection.MilkType,
                row.Allocation.AcceptedQuantityLitres, row.Test.FatPercentage!.Value, row.Test.SNFPercentage!.Value, ct);
            quotes.Add((row.Allocation, row.Test, quote));
        }
        if (quotes.Any(x => x.Quote.Status != MilkPricingStatus.Priced || !x.Quote.TotalAmount.HasValue || !x.Quote.RatePerLitre.HasValue))
        {
            collection.PricingStatus = MilkPricingStatus.PendingPricing;
            collection.RatePerLitre = null;
            collection.TotalAmount = null;
            collection.MilkRateChartId = null;
            collection.MilkRateChartDetailId = null;
            collection.UpdatedAtUtc = DateTimeOffset.UtcNow;
            collection.UpdatedBy = actor;
            var reasons = string.Join(" ", quotes.Where(x => x.Quote.Status != MilkPricingStatus.Priced)
                .Select(x => x.Quote.PendingReason).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
            AddPricingHistory(tenant, collection, decision, null, null, actor,
                string.IsNullOrWhiteSpace(reasons) ? "No effective rate chart matches the accepted test results." : reasons,
                MilkPricingStatus.PendingPricing);
            return false;
        }
        var amount = quotes.Sum(x => x.Quote.TotalAmount!.Value);
        var quantity = decision.AcceptedQuantityLitres;
        var rate = decimal.Round(amount / quantity, 2, MidpointRounding.AwayFromZero);
        var now = DateTimeOffset.UtcNow;
        foreach (var row in quotes)
        {
            Db.MilkQualityPriceSegments.Add(new MilkQualityPriceSegment
            {
                TenantId = tenant, MilkCollectionId = collection.Id, MilkQualityDecisionId = decision.Id,
                MilkQualityDecisionAllocationId = row.Allocation.Id,
                MilkRateChartId = row.Quote.MilkRateChartId, MilkRateChartDetailId = row.Quote.MilkRateChartDetailId,
                PricingTimestampUtc = row.Quote.PricingTimestampUtc,
                AppliedQuantityLitres = row.Allocation.AcceptedQuantityLitres,
                AppliedFatPercentage = row.Test.FatPercentage!.Value, AppliedSNFPercentage = row.Test.SNFPercentage!.Value,
                RatePerLitre = row.Quote.RatePerLitre, Amount = row.Quote.TotalAmount,
                Status = MilkPricingStatus.Priced, CalculatedAtUtc = now, CalculatedBy = actor
            });
        }
        collection.PricingStatus = MilkPricingStatus.Priced;
        collection.RatePerLitre = rate;
        collection.TotalAmount = amount;
        collection.MilkRateChartId = quotes.Select(x => x.Quote.MilkRateChartId).Distinct().Count() == 1 ? quotes[0].Quote.MilkRateChartId : null;
        collection.MilkRateChartDetailId = quotes.Select(x => x.Quote.MilkRateChartDetailId).Distinct().Count() == 1 ? quotes[0].Quote.MilkRateChartDetailId : null;
        collection.UpdatedAtUtc = now;
        collection.UpdatedBy = actor;
        AddPricingHistory(tenant, collection, decision, rate, amount, actor, null, MilkPricingStatus.Priced);
        return true;
    }

    private void AddPricingHistory(Guid tenant, MilkCollection collection, MilkQualityDecision decision,
        decimal? rate, decimal? amount, string actor, string? reason, MilkPricingStatus status)
    {
        var quantity = decision.AcceptedQuantityLitres;
        var allocations = Db.MilkQualityDecisionAllocations.Where(x => x.TenantId == tenant && x.MilkQualityDecisionId == decision.Id);
        var testValues = (from allocation in allocations
            join test in Db.MilkQualityTestAttempts on new { allocation.MilkQualityTestAttemptId, allocation.TenantId } equals new { MilkQualityTestAttemptId = test.Id, test.TenantId }
            select new { allocation.AcceptedQuantityLitres, test.FatPercentage, test.SNFPercentage }).ToArray();
        var fat = quantity > 0 ? testValues.Sum(x => x.AcceptedQuantityLitres * (x.FatPercentage ?? 0m)) / quantity : collection.FatPercentage;
        var snf = quantity > 0 ? testValues.Sum(x => x.AcceptedQuantityLitres * (x.SNFPercentage ?? 0m)) / quantity : collection.SNFPercentage;
        Db.MilkPricingHistories.Add(new MilkPricingHistory
        {
            TenantId = tenant, MilkCollectionId = collection.Id, MilkType = collection.MilkType,
            PricingStatus = status, PricingAction = status == MilkPricingStatus.Priced
                ? MilkPricingAction.QualityDecisionPriced : MilkPricingAction.QualityDecisionPending,
            PricingTimestampUtc = collection.ClientCreatedAtUtc ?? collection.CollectionTimeUtc,
            AppliedQuantityLitres = quantity, AppliedFatPercentage = fat, AppliedSNFPercentage = snf,
            AppliedRatePerLitre = rate, CalculatedAmount = amount, PricingReason = reason,
            CalculatedAtUtc = DateTimeOffset.UtcNow, CalculatedBy = actor
        });
    }

    private async Task PostLedgerDeltaAsync(Guid tenant, MilkCollection collection, Guid sourceId,
        FarmerLedgerSourceType sourceType, decimal target, string actor, CancellationToken ct)
    {
        var goLive = await Db.Tenants.AsNoTracking().Where(x => x.Id == tenant)
            .Select(x => (DateTimeOffset?)x.LedgerGoLiveAtUtc).SingleOrDefaultAsync(ct);
        if (!goLive.HasValue || collection.CreatedAtUtc < goLive.Value) return;
        var exists = await Db.FarmerLedgerEntries.AnyAsync(x => x.TenantId == tenant && x.SourceType == sourceType
            && x.SourceId == sourceId, ct);
        if (exists) return;
        var net = await Db.FarmerLedgerEntries.AsNoTracking().Where(x => x.TenantId == tenant
                && x.FarmerId == collection.FarmerId &&
                ((x.SourceType == FarmerLedgerSourceType.MilkCollection && x.SourceId == collection.Id)
                 || (x.SourceType == FarmerLedgerSourceType.MilkQualityDecision && Db.MilkQualityDecisions.Any(d => d.TenantId == tenant
                     && d.Id == x.SourceId && d.MilkCollectionId == collection.Id))
                 || (x.SourceType == FarmerLedgerSourceType.MilkQualityPricing &&
                     (Db.MilkQualityDecisions.Any(d => d.TenantId == tenant && d.Id == x.SourceId && d.MilkCollectionId == collection.Id)
                      || Db.MilkQualityPriceSegments.Any(s => s.TenantId == tenant && s.Id == x.SourceId && s.MilkCollectionId == collection.Id)))))
            .SumAsync(x => x.CreditAmount - x.DebitAmount, ct);
        var delta = decimal.Round(target - net, 2, MidpointRounding.AwayFromZero);
        if (delta == 0) return;
        Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry
        {
            TenantId = tenant, FarmerId = collection.FarmerId, EntryDate = collection.CollectionDate,
            EntryType = delta > 0 ? FarmerLedgerEntryType.CreditAdjustment : FarmerLedgerEntryType.DebitAdjustment,
            SourceType = sourceType, SourceId = sourceId,
            CreditAmount = Math.Max(0, delta), DebitAmount = Math.Max(0, -delta),
            Description = "Milk quality decision payable adjustment",
            Reason = "Append-only adjustment to reflect the accepted quality quantity and its priced test results.",
            PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor
        });
    }

    private async Task<decimal> GetDecisionAmountAsync(Guid tenant, Guid decisionId, CancellationToken ct) =>
        await Db.MilkQualityPriceSegments.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkQualityDecisionId == decisionId
            && x.Status == MilkPricingStatus.Priced).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;

    private async Task EnsureCollectionOpenAsync(Guid tenant, MilkCollection collection, CancellationToken ct)
    {
        if (collection.CollectionStatus == MilkCollectionStatus.Settled)
            throw new OperationalOperationException("Quality records cannot change after settlement. Use the Owner-approved settlement reversal workflow first.");
        var cycle = FarmerSettlementCycleCalculator.Calculate(collection.CollectionDate);
        if (await Db.FarmerSettlements.AnyAsync(x => x.TenantId == tenant && x.FarmerId == collection.FarmerId
                && x.CycleStartDate == cycle.StartDate && x.CycleEndDate == cycle.EndDate
                && x.Status == FarmerSettlementStatus.Finalized, ct))
            throw new OperationalOperationException("This payment cycle is finalized. Use the Owner-approved settlement reversal workflow before changing quality history.");
    }

    private async Task<MilkQualityCollectionDetails?> GetCollectionCoreAsync(Guid tenant, Guid collectionId, CancellationToken ct)
    {
        var row = await (from collection in Db.MilkCollections.AsNoTracking()
            join farmer in Db.Farmers.AsNoTracking() on new { collection.FarmerId, collection.TenantId } equals new { FarmerId = farmer.Id, farmer.TenantId }
            where collection.TenantId == tenant && collection.Id == collectionId
            select new { Collection = collection, farmer.FarmerCode, farmer.FullName }).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        var policy = await Db.TenantQualityConfigurations.AsNoTracking().Where(x => x.TenantId == tenant && x.EffectiveFrom <= row.Collection.CollectionDate)
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.VersionNumber)
            .Select(x => (bool?)x.QualityTestingRequired).FirstOrDefaultAsync(ct) ?? false;
        var sampleEntities = await Db.MilkQualitySamples.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkCollectionId == collectionId)
            .Include(x => x.Attempts).ThenInclude(x => x.AdulterationTests).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
        var sampleRows = sampleEntities.Select(x => ToSampleDetails(x,
            x.Attempts.OrderBy(a => a.AttemptNumber).Select(ToTestDetails).ToArray())).ToArray();
        var decisions = await Db.MilkQualityDecisions.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkCollectionId == collectionId)
            .OrderByDescending(x => x.SequenceNumber).FirstOrDefaultAsync(ct);
        var decisionDetails = decisions is null ? null : await GetDecisionDetailsAsync(tenant, decisions.Id, ct);
        var retestRows = await (from retest in Db.MilkQualityRetestRequests.AsNoTracking()
            join sample in Db.MilkQualitySamples.AsNoTracking() on new { retest.MilkQualitySampleId, retest.TenantId } equals new { MilkQualitySampleId = sample.Id, sample.TenantId }
            where retest.TenantId == tenant && sample.MilkCollectionId == collectionId
            orderby retest.RequestedAtUtc descending
            select retest).ToListAsync(ct);
        var retestIds = retestRows.Select(x => x.Id).ToArray();
        var retestHistory = await Db.MilkQualityRetestHistories.AsNoTracking().Where(x => x.TenantId == tenant
                && retestIds.Contains(x.MilkQualityRetestRequestId))
            .OrderBy(x => x.PerformedAtUtc).ToListAsync(ct);
        var historyByRequest = retestHistory.GroupBy(x => x.MilkQualityRetestRequestId)
            .ToDictionary(x => x.Key, x => (IReadOnlyList<MilkQualityRetestHistoryDetails>)x.Select(h =>
                new MilkQualityRetestHistoryDetails(h.Action, h.PerformedBy, h.PerformedAtUtc, h.Reason, h.MilkQualityTestAttemptId)).ToArray());
        var retests = retestRows.Select(x => ToRetestDetails(x) with
            { History = historyByRequest.GetValueOrDefault(x.Id, []) }).ToArray();
        return new MilkQualityCollectionDetails(row.Collection.Id, row.FarmerCode, row.FullName,
            row.Collection.CollectionDate, row.Collection.MilkType, row.Collection.QuantityLitres,
            row.Collection.FatPercentage, row.Collection.SNFPercentage, policy, row.Collection.PricingStatus,
            decisionDetails?.AcceptedQuantityLitres, decisionDetails is not null && row.Collection.PricingStatus == MilkPricingStatus.Priced
                ? row.Collection.TotalAmount : null,
            decisionDetails, sampleRows, retests, Convert.ToBase64String(row.Collection.RowVersion),
            row.Collection.CollectionStatus == MilkCollectionStatus.RequiresReview,
            row.Collection.SyncStatus == MilkCollectionSyncStatus.Conflict, row.Collection.FarmerId);
    }

    private async Task<MilkQualityDecisionDetails> GetDecisionDetailsAsync(Guid tenant, Guid decisionId, CancellationToken ct)
    {
        var decision = await Db.MilkQualityDecisions.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == decisionId, ct);
        var allocations = await Db.MilkQualityDecisionAllocations.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkQualityDecisionId == decisionId)
            .OrderBy(x => x.Id).Select(x => new MilkQualityDecisionAllocationRequest(x.MilkQualityTestAttemptId, x.AcceptedQuantityLitres)).ToListAsync(ct);
        return new MilkQualityDecisionDetails(decision.Id, decision.SequenceNumber, decision.Status,
            decision.AcceptedQuantityLitres, decision.RejectedQuantityLitres, decision.HeldQuantityLitres,
            decision.RequiredReason, decision.RetestRequestId, decision.DecidedBy, decision.DecidedAtUtc, allocations);
    }

    private async Task<MilkQualityRetestDetails> GetRetestDetailsAsync(Guid tenant, Guid requestId, CancellationToken ct)
    {
        var item = await Db.MilkQualityRetestRequests.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == requestId, ct);
        var history = await Db.MilkQualityRetestHistories.AsNoTracking().Where(x => x.TenantId == tenant
                && x.MilkQualityRetestRequestId == requestId).OrderBy(x => x.PerformedAtUtc)
            .Select(x => new MilkQualityRetestHistoryDetails(x.Action, x.PerformedBy, x.PerformedAtUtc,
                x.Reason, x.MilkQualityTestAttemptId)).ToListAsync(ct);
        return ToRetestDetails(item) with { History = history };
    }

    private async Task RequireViewAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (TenantContext.IsCollector)
        {
            if (await permissions.HasAsync(TenantMilkCollectionPermission.QualityView, ct)
                || await permissions.HasAsync(TenantMilkCollectionPermission.QualityRecordTests, ct)) return;
            throw new UnauthorizedAccessException("Collectors need a quality view or test-entry permission for assigned records.");
        }
        if (!TenantContext.IsManager) throw new UnauthorizedAccessException("Tenant quality access is required.");
        foreach (var permission in new[] { TenantMilkCollectionPermission.QualityView,
                     TenantMilkCollectionPermission.QualityRecordTests, TenantMilkCollectionPermission.QualityDecide,
                     TenantMilkCollectionPermission.QualityConfigure, TenantMilkCollectionPermission.QualityStandardsManage,
                     TenantMilkCollectionPermission.QualityStandardsApprove })
            if (await permissions.HasAsync(permission, ct)) return;
        throw new UnauthorizedAccessException("A quality-specific tenant permission is required.");
    }

    private async Task RequireRecordTestsAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!(TenantContext.IsManager || TenantContext.IsCollector)
            || !await permissions.HasAsync(TenantMilkCollectionPermission.QualityRecordTests, ct))
            throw new UnauthorizedAccessException("Owner access or Quality.RecordTests permission is required.");
    }

    private async Task RequireDecisionAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.QualityDecide, ct))
            throw new UnauthorizedAccessException("Owner access or Quality.Decide permission is required.");
    }

    private async Task RequireRetestRequestAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager
            || !await permissions.HasAsync(TenantMilkCollectionPermission.QualityRecordTests, ct)
                && !await permissions.HasAsync(TenantMilkCollectionPermission.QualityDecide, ct))
            throw new UnauthorizedAccessException("Owner access or quality test/decision permission is required to request a retest.");
    }

    private async Task RequireRetestApprovalAsync(Guid tenant, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.QualityRetestApprove, ct))
            throw new UnauthorizedAccessException("Owner access or Quality.RetestApprove permission is required.");
    }

    private async Task<bool> IsAssignedCollectorAsync(Guid tenant, MilkCollection collection, CancellationToken ct)
    {
        if (!TenantContext.IsCollector) return false;
        var actor = RequireUserId();
        return collection.CollectorId.HasValue && await Db.Collectors.AsNoTracking().AnyAsync(x => x.TenantId == tenant
            && x.Id == collection.CollectorId.Value && x.ApplicationUserId == actor, ct);
    }

    internal static MilkQualityAssessmentStatus Assess(RecordMilkQualityTestRequest request, MilkQualityStandard? standard)
    {
        if (standard is null) return MilkQualityAssessmentStatus.NotConfigured;
        var hasThreshold = standard.MinimumFatPercentage.HasValue || standard.MaximumFatPercentage.HasValue
            || standard.MinimumSNFPercentage.HasValue || standard.MaximumSNFPercentage.HasValue
            || standard.MinimumTemperatureCelsius.HasValue || standard.MaximumTemperatureCelsius.HasValue
            || standard.MinimumDensity.HasValue || standard.MaximumDensity.HasValue
            || standard.MinimumAcidity.HasValue || standard.MaximumAcidity.HasValue;
        if (!hasThreshold) return MilkQualityAssessmentStatus.NotConfigured;
        if ((standard.MinimumFatPercentage.HasValue || standard.MaximumFatPercentage.HasValue) && !request.FatPercentage.HasValue
            || (standard.MinimumSNFPercentage.HasValue || standard.MaximumSNFPercentage.HasValue) && !request.SNFPercentage.HasValue
            || (standard.MinimumTemperatureCelsius.HasValue || standard.MaximumTemperatureCelsius.HasValue) && !request.TemperatureCelsius.HasValue
            || (standard.MinimumDensity.HasValue || standard.MaximumDensity.HasValue) && !request.Density.HasValue
            || (standard.MinimumAcidity.HasValue || standard.MaximumAcidity.HasValue) && !request.Acidity.HasValue)
            return MilkQualityAssessmentStatus.Incomplete;
        if ((standard.MinimumDensity.HasValue || standard.MaximumDensity.HasValue)
                && !UnitMatches(request.DensityUnit, standard.DensityUnit)
            || (standard.MinimumAcidity.HasValue || standard.MaximumAcidity.HasValue)
                && (!UnitMatches(request.AcidityUnit, standard.AcidityUnit)
                    || !string.Equals(request.AcidityMethod?.Trim(), standard.AcidityMethod?.Trim(), StringComparison.OrdinalIgnoreCase)))
            return MilkQualityAssessmentStatus.Incomplete;
        if (Outside(request.FatPercentage, standard.MinimumFatPercentage, standard.MaximumFatPercentage)
            || Outside(request.SNFPercentage, standard.MinimumSNFPercentage, standard.MaximumSNFPercentage)
            || Outside(request.TemperatureCelsius, standard.MinimumTemperatureCelsius, standard.MaximumTemperatureCelsius)
            || Outside(request.Density, standard.MinimumDensity, standard.MaximumDensity)
            || Outside(request.Acidity, standard.MinimumAcidity, standard.MaximumAcidity))
            return MilkQualityAssessmentStatus.OutsideStandard;
        return MilkQualityAssessmentStatus.WithinStandard;
    }

    private static bool Outside(decimal? value, decimal? min, decimal? max) => value.HasValue
        && (min.HasValue && value.Value < min.Value || max.HasValue && value.Value > max.Value);

    private static bool UnitMatches(string? actual, string? required) =>
        string.Equals(actual?.Trim(), required?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static void ValidateTestRequest(RecordMilkQualityTestRequest r)
    {
        if (r.FatPercentage is < 0 or > 100 || r.SNFPercentage is < 0 or > 100)
            throw new OperationalOperationException("Fat and SNF must be between 0 and 100 when provided.");
        if (!Enum.IsDefined(r.AdulterationTestType) || !Enum.IsDefined(r.AdulterationResult))
            throw new OperationalOperationException("Choose an explicit adulteration test type and result.");
        if (string.IsNullOrWhiteSpace(r.TestMethod)) throw new OperationalOperationException("Enter the test method.");
        if (r.TestedAtUtc == DateTimeOffset.MinValue) throw new OperationalOperationException("Enter the test date and time.");
        if (r.Density.HasValue != !string.IsNullOrWhiteSpace(r.DensityUnit))
            throw new OperationalOperationException("A density result must include its unit.");
        if (r.Acidity.HasValue != (!string.IsNullOrWhiteSpace(r.AcidityUnit) && !string.IsNullOrWhiteSpace(r.AcidityMethod)))
            throw new OperationalOperationException("An acidity result must include its unit and test method.");
    }

    private static MilkQualitySampleDetails ToSampleDetails(MilkQualitySample sample, IReadOnlyList<MilkQualityTestAttemptDetails> attempts) =>
        new(sample.Id, sample.MilkCollectionId, sample.SampleNumber, sample.SampleType, sample.Status,
            sample.CollectedAtUtc, sample.CollectedBy, sample.Notes, attempts);

    private static MilkQualityTestAttemptDetails ToTestDetails(MilkQualityTestAttempt x)
    {
        var assays = x.AdulterationTests.OrderBy(a => a.TestType).Select(ToAdulterationDetails).ToArray();
        var first = assays.FirstOrDefault();
        return new(x.Id, x.AttemptNumber, x.MilkQualitySampleId, x.MilkQualityStandardId, x.AssessmentStatus,
            x.FatPercentage, x.SNFPercentage, x.TemperatureCelsius, x.Density, x.DensityUnit,
            x.Acidity, x.AcidityUnit, x.AcidityMethod, first?.Result ?? MilkAdulterationResult.NotTested,
            first?.Method, x.TestMethod, x.DeviceId, x.TestedAtUtc, x.TestedBy, x.Notes, assays);
    }

    private static MilkAdulterationTestDetails ToAdulterationDetails(MilkAdulterationTest x) =>
        new(x.Id, x.TestType, x.Result, x.Method, x.TestedAtUtc, x.TestedBy, x.Notes, x.EvidenceReference);

    private static MilkQualityRetestDetails ToRetestDetails(MilkQualityRetestRequest x) =>
        new(x.Id, x.MilkQualitySampleId, x.Status, x.RequiredReason, x.RequestedBy, x.RequestedAtUtc,
            x.ReviewedBy, x.ReviewedAtUtc, x.ReviewReason, Convert.ToBase64String(x.RowVersion));

    private static void CheckVersion(string expected, byte[] current)
    {
        byte[] bytes;
        try { bytes = Convert.FromBase64String(expected); }
        catch (FormatException) { throw new OperationalOperationException("The record version token is invalid. Refresh and try again."); }
        if (!CryptographicOperations.FixedTimeEquals(bytes, current))
            throw new OperationalOperationException("This record changed. Refresh it before continuing.");
    }

    private void Touch(MilkQualitySample x)
    {
        if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8);
    }

    private void Touch(MilkQualityRetestRequest x)
    {
        if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8);
    }
}
