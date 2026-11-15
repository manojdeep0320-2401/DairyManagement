using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class MilkCollectionCorrectionService(
    ApplicationDbContext db,
    ITenantContext tenantContext,
    IMilkCollectionService collections)
    : TenantOperationsServiceBase(db, tenantContext), IMilkCollectionCorrectionService
{
    private static readonly JsonSerializerOptions SnapshotJson = new() { Converters = { new JsonStringEnumConverter() } };

    public async Task<MilkCollectionCorrectionResult> RequestAsync(Guid collectionId,
        CreateMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        EnsureOwnerOrManager();
        await EnsureCorrectionGrantAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            throw new OperationalOperationException("Enter a correction reason with at least five characters.");

        var expectedVersion = DecodeRowVersion(request.ExpectedRowVersion);
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(
            x => x.Id == collectionId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Milk collection was not found.");
        EnsureCorrectable(collection);
        if (!collection.RowVersion.SequenceEqual(expectedVersion))
            throw new OperationalOperationException("This collection changed after it was opened. Reload it before correcting.", isConflict: true);

        var before = ToValues(collection);
        var proposed = new MilkCollectionValues(request.FarmerId, request.CollectorId, request.RouteId,
            request.CollectionDate, request.ShiftType, request.MilkType, request.QuantityLitres,
            request.FatPercentage, request.SNFPercentage);
        proposed = await ValidateAndResolveAsync(collection, before, proposed, tenantId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var isOwner = TenantContext.IsOwner;
        var correction = new MilkCollectionCorrection
        {
            TenantId = tenantId,
            MilkCollectionId = collection.Id,
            Reason = request.Reason.Trim(),
            BeforeValuesJson = JsonSerializer.Serialize(before, SnapshotJson),
            ProposedValuesJson = JsonSerializer.Serialize(proposed, SnapshotJson),
            ExpectedCollectionRowVersion = expectedVersion,
            Status = isOwner ? MilkCollectionCorrectionStatus.Applied : MilkCollectionCorrectionStatus.PendingApproval,
            RequestedBy = actor,
            RequestedAtUtc = now,
            ReviewedBy = isOwner ? actor : null,
            ReviewedAtUtc = isOwner ? now : null
        };
        if (!Db.Database.IsSqlServer()) correction.RowVersion = RandomNumberGenerator.GetBytes(8);

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (isOwner)
        {
            var reviewReasons = await GetReviewReasonsAsync(proposed, tenantId, cancellationToken);
            ApplyValues(collection, proposed, now, actor, reviewReasons);
            SetCollectionConcurrencyToken(collection, expectedVersion);
            correction.ReviewNotes = "Applied directly by an Owner.";
            AddAudit(tenantId, "MilkCollection", collection.Id, "CollectionCorrected", actor,
                $"Correction {correction.Id}: {correction.Reason}");
        }
        else
        {
            AddAudit(tenantId, "MilkCollection", collection.Id, "CorrectionRequested", actor,
                $"Correction {correction.Id} submitted for Owner approval.");
        }

        Db.MilkCollectionCorrections.Add(correction);
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new OperationalOperationException("This collection changed while the correction was being saved. Reload and try again.", isConflict: true);
        }

        var details = await GetAsync(correction.Id, cancellationToken)
            ?? throw new InvalidOperationException("Saved correction could not be reloaded.");
        return new MilkCollectionCorrectionResult(details, isOwner);
    }

    public async Task<MilkCollectionCorrectionPage> SearchAsync(MilkCollectionCorrectionStatus? status,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        EnsureOwnerOrManager();
        await EnsureCorrectionGrantAsync(cancellationToken);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkCollectionCorrections.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .Join(Db.MilkCollections.AsNoTracking(), correction => new { correction.MilkCollectionId, correction.TenantId },
                collection => new { MilkCollectionId = collection.Id, collection.TenantId },
                (correction, collection) => new { correction, collection })
            .Join(Db.Farmers.AsNoTracking(), row => new { row.collection.FarmerId, row.collection.TenantId },
                farmer => new { FarmerId = farmer.Id, farmer.TenantId },
                (row, farmer) => new { row.correction, farmer.FarmerCode, farmer.FullName })
            .OrderByDescending(x => x.correction.RequestedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        var items = rows.Select(x => Map(x.correction, x.FarmerCode, x.FullName)).ToArray();
        return new MilkCollectionCorrectionPage(items, page, pageSize, total);
    }

    public async Task<MilkCollectionCorrectionDetails?> GetAsync(Guid correctionId, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        EnsureOwnerOrManager();
        await EnsureCorrectionGrantAsync(cancellationToken);
        var row = await Db.MilkCollectionCorrections.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Id == correctionId)
            .Join(Db.MilkCollections.AsNoTracking(), correction => new { correction.MilkCollectionId, correction.TenantId },
                collection => new { MilkCollectionId = collection.Id, collection.TenantId },
                (correction, collection) => new { correction, collection })
            .Join(Db.Farmers.AsNoTracking(), x => new { x.collection.FarmerId, x.collection.TenantId },
                farmer => new { FarmerId = farmer.Id, farmer.TenantId },
                (x, farmer) => new { x.correction, farmer.FarmerCode, farmer.FullName })
            .SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : Map(row.correction, row.FarmerCode, row.FullName);
    }

    public async Task<MilkCollectionCorrectionResult?> ApproveAsync(Guid correctionId,
        ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only an Owner can approve correction requests.");
        await EnsureCorrectionGrantAsync(cancellationToken);
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var correction = await Db.MilkCollectionCorrections.SingleOrDefaultAsync(
            x => x.Id == correctionId && x.TenantId == tenantId, cancellationToken);
        if (correction is null) return null;
        if (correction.Status != MilkCollectionCorrectionStatus.PendingApproval)
            throw new OperationalOperationException("This correction is no longer waiting for approval.", isConflict: true);
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(
            x => x.Id == correction.MilkCollectionId && x.TenantId == tenantId, cancellationToken);
        if (collection is null) throw new OperationalOperationException("The collection for this correction no longer exists.");
        EnsureCorrectable(collection);
        if (!collection.RowVersion.SequenceEqual(correction.ExpectedCollectionRowVersion))
            throw new OperationalOperationException("The collection changed after this correction was requested. Reject it and submit a new correction.", isConflict: true);

        var before = ToValues(collection);
        var proposed = JsonSerializer.Deserialize<MilkCollectionValues>(correction.ProposedValuesJson, SnapshotJson)
            ?? throw new InvalidOperationException("The saved correction values are invalid.");
        proposed = await ValidateAndResolveAsync(collection, before, proposed, tenantId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var reviewReasons = await GetReviewReasonsAsync(proposed, tenantId, cancellationToken);
        ApplyValues(collection, proposed, now, actor, reviewReasons);
        SetCollectionConcurrencyToken(collection, correction.ExpectedCollectionRowVersion);
        correction.ProposedValuesJson = JsonSerializer.Serialize(proposed, SnapshotJson);
        correction.Status = MilkCollectionCorrectionStatus.Applied;
        correction.ReviewedBy = actor;
        correction.ReviewedAtUtc = now;
        correction.ReviewNotes = CleanOptional(request.ReviewNotes);
        BumpCorrectionToken(correction);
        AddAudit(tenantId, "MilkCollection", collection.Id, "CollectionCorrectionApproved", actor,
            $"Correction {correction.Id}: {correction.Reason}");
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new OperationalOperationException("The collection or correction changed while approval was being saved. Reload and retry.", isConflict: true);
        }
        var details = await GetAsync(correction.Id, cancellationToken)
            ?? throw new InvalidOperationException("Approved correction could not be reloaded.");
        return new MilkCollectionCorrectionResult(details, true);
    }

    public async Task<bool> RejectAsync(Guid correctionId, ReviewMilkCollectionCorrectionRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only an Owner can reject correction requests.");
        await EnsureCorrectionGrantAsync(cancellationToken);
        var correction = await Db.MilkCollectionCorrections.SingleOrDefaultAsync(
            x => x.Id == correctionId && x.TenantId == tenantId, cancellationToken);
        if (correction is null) return false;
        if (correction.Status != MilkCollectionCorrectionStatus.PendingApproval)
            throw new OperationalOperationException("This correction is no longer waiting for review.", isConflict: true);
        correction.Status = MilkCollectionCorrectionStatus.Rejected;
        correction.ReviewedBy = actor;
        correction.ReviewedAtUtc = DateTimeOffset.UtcNow;
        correction.ReviewNotes = CleanOptional(request.ReviewNotes);
        BumpCorrectionToken(correction);
        AddAudit(tenantId, "MilkCollection", correction.MilkCollectionId, "CollectionCorrectionRejected", actor,
            $"Correction {correction.Id}: {correction.ReviewNotes ?? "No review note"}");
        try { await Db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        { throw new OperationalOperationException("This correction was reviewed by another user. Reload the queue.", isConflict: true); }
        return true;
    }

    public async Task<IReadOnlyList<MilkCollectionCorrectionDetails>> HistoryAsync(Guid collectionId,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (!TenantContext.IsOwner && !TenantContext.IsManager && !TenantContext.IsCollector)
            throw new UnauthorizedAccessException("A dairy collection role is required.");
        var visibleCollection = await collections.GetAsync(collectionId, cancellationToken);
        if (visibleCollection is null) return [];
        var rows = await Db.MilkCollectionCorrections.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.MilkCollectionId == collectionId)
            .Join(Db.MilkCollections.AsNoTracking(), correction => new { correction.MilkCollectionId, correction.TenantId },
                collection => new { MilkCollectionId = collection.Id, collection.TenantId },
                (correction, collection) => new { correction, collection })
            .Join(Db.Farmers.AsNoTracking(), row => new { row.collection.FarmerId, row.collection.TenantId },
                farmer => new { FarmerId = farmer.Id, farmer.TenantId },
                (row, farmer) => new { row.correction, farmer.FarmerCode, farmer.FullName })
            .OrderByDescending(x => x.correction.RequestedAtUtc)
            .ToListAsync(cancellationToken);
        if (rows.Count > 0) return rows.Select(x => Map(x.correction, x.FarmerCode, x.FullName)).ToArray();
        return [];
    }

    private async Task<MilkCollectionValues> ValidateAndResolveAsync(MilkCollection collection, MilkCollectionValues before,
        MilkCollectionValues proposed, Guid tenantId, CancellationToken cancellationToken)
    {
        if (proposed.FarmerId == Guid.Empty || !Enum.IsDefined(proposed.ShiftType) || !Enum.IsDefined(proposed.MilkType)
            || proposed.QuantityLitres <= 0 || proposed.FatPercentage is < 0 or > 100 || proposed.SNFPercentage is < 0 or > 100)
            throw new OperationalOperationException("Corrected farmer, date, shift, milk type, quantity, Fat, and SNF values must be valid.");
        if (collection.PricingStatus != MilkPricingStatus.PendingPricing)
            throw new OperationalOperationException("Priced collections require a price-preserving adjustment workflow before correction.");

        var farmer = await Db.Farmers.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == proposed.FarmerId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Corrected farmer must belong to this dairy.");
        if (proposed.FarmerId != before.FarmerId && !farmer.IsActive)
            throw new OperationalOperationException("A corrected farmer must be active.");

        var settings = await Db.TenantMilkCollectionSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Milk collection rules are not configured.");
        if (proposed.FatPercentage != before.FatPercentage
            && (proposed.FatPercentage < settings.MinimumFatPercentage || proposed.FatPercentage > settings.MaximumFatPercentage))
            throw new OperationalOperationException("Corrected Fat is outside this dairy's allowed range.");
        if (proposed.SNFPercentage != before.SNFPercentage
            && (proposed.SNFPercentage < settings.MinimumSNFPercentage || proposed.SNFPercentage > settings.MaximumSNFPercentage))
            throw new OperationalOperationException("Corrected SNF is outside this dairy's allowed range.");

        var routeContextChanged = proposed.FarmerId != before.FarmerId || proposed.CollectionDate != before.CollectionDate
            || proposed.ShiftType != before.ShiftType || proposed.CollectorId != before.CollectorId || proposed.RouteId != before.RouteId;
        if (proposed.CollectionDate != before.CollectionDate)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
            if (proposed.CollectionDate < today.AddDays(-settings.AllowedPastEntryDays)
                || proposed.CollectionDate > today.AddDays(settings.AllowedFutureEntryDays))
                throw new OperationalOperationException("Corrected date is outside this dairy's allowed entry window.");
        }
        if (!routeContextChanged) return proposed;

        Guid? routeId = proposed.RouteId;
        if (proposed.CollectorId.HasValue)
        {
            var collector = await Db.Collectors.AsNoTracking().SingleOrDefaultAsync(
                x => x.Id == proposed.CollectorId.Value && x.TenantId == tenantId && x.IsActive, cancellationToken)
                ?? throw new OperationalOperationException("Corrected collector must be active in this dairy.");
            var assignment = await Db.CollectorRouteAssignments.AsNoTracking().SingleOrDefaultAsync(
                x => x.TenantId == tenantId && x.CollectorId == collector.Id && x.ShiftType == proposed.ShiftType
                    && x.EffectiveFrom <= proposed.CollectionDate
                    && (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= proposed.CollectionDate), cancellationToken)
                ?? throw new OperationalOperationException("Corrected collector has no assignment for the corrected date and shift.");
            if (routeId.HasValue && routeId.Value != assignment.RouteId)
                throw new OperationalOperationException("Corrected route does not match the collector's assignment.");
            routeId = assignment.RouteId;
        }

        if (routeId.HasValue)
        {
            var routeExists = await Db.CollectionRoutes.AnyAsync(x => x.Id == routeId.Value && x.TenantId == tenantId && x.IsActive, cancellationToken);
            if (!routeExists) throw new OperationalOperationException("Corrected route must be active in this dairy.");
            var farmerOnRoute = await Db.RouteVillages.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.RouteId == routeId.Value && x.IsActive)
                .Join(Db.Villages.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive),
                    link => new { link.VillageId, link.TenantId }, village => new { VillageId = village.Id, village.TenantId },
                    (link, village) => village)
                .AnyAsync(x => x.VillageName == farmer.Village && x.District == farmer.District && x.State == farmer.State, cancellationToken);
            if (!farmerOnRoute) throw new OperationalOperationException("Corrected farmer's village is not mapped to the corrected route.");
        }
        return proposed with { RouteId = routeId };
    }

    private async Task<string?> GetReviewReasonsAsync(MilkCollectionValues values, Guid tenantId, CancellationToken cancellationToken)
    {
        var settings = await Db.TenantMilkCollectionSettings.AsNoTracking()
            .SingleAsync(x => x.TenantId == tenantId, cancellationToken);
        var reasons = new List<string>();
        if (values.FatPercentage < settings.ReviewMinimumFatPercentage || values.FatPercentage > settings.ReviewMaximumFatPercentage)
            reasons.Add("Fat reading is outside this dairy's usual review range.");
        if (values.SNFPercentage < settings.ReviewMinimumSNFPercentage || values.SNFPercentage > settings.ReviewMaximumSNFPercentage)
            reasons.Add("SNF reading is outside this dairy's usual review range.");
        if (settings.ReviewAboveQuantityLitres.HasValue && values.QuantityLitres > settings.ReviewAboveQuantityLitres.Value)
            reasons.Add("Quantity is above this dairy's review threshold.");
        return reasons.Count == 0 ? null : string.Join(" ", reasons);
    }

    private void ApplyValues(MilkCollection collection, MilkCollectionValues values, DateTimeOffset now, string actor, string? reviewReasons)
    {
        collection.FarmerId = values.FarmerId;
        collection.CollectorId = values.CollectorId;
        collection.RouteId = values.RouteId;
        collection.CollectionDate = values.CollectionDate;
        collection.ShiftType = values.ShiftType;
        collection.MilkType = values.MilkType;
        collection.QuantityLitres = values.QuantityLitres;
        collection.FatPercentage = values.FatPercentage;
        collection.SNFPercentage = values.SNFPercentage;
        collection.UpdatedAtUtc = now;
        collection.UpdatedBy = actor;
        collection.CollectionStatus = reviewReasons is null ? MilkCollectionStatus.Corrected : MilkCollectionStatus.RequiresReview;
        collection.ReviewReasons = reviewReasons;
    }

    private void SetCollectionConcurrencyToken(MilkCollection collection, byte[] expected)
    {
        var token = Db.Entry(collection).Property(x => x.RowVersion);
        token.OriginalValue = expected;
        if (!Db.Database.IsSqlServer()) token.CurrentValue = RandomNumberGenerator.GetBytes(8);
    }

    private void BumpCorrectionToken(MilkCollectionCorrection correction)
    {
        if (!Db.Database.IsSqlServer())
            Db.Entry(correction).Property(x => x.RowVersion).CurrentValue = RandomNumberGenerator.GetBytes(8);
    }

    private static void EnsureCorrectable(MilkCollection collection)
    {
        if (collection.CollectionStatus == MilkCollectionStatus.Settled)
            throw new OperationalOperationException("Settled collections are locked. The audited reversal or adjustment workflow must be added with billing before a settled record can be changed.");
        if (collection.PricingStatus != MilkPricingStatus.PendingPricing)
            throw new OperationalOperationException("Priced collections require a price-preserving adjustment workflow before correction.");
    }

    private static byte[] DecodeRowVersion(string value)
    {
        try
        {
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length != 8) throw new FormatException();
            return bytes;
        }
        catch (FormatException) { throw new OperationalOperationException("The collection version is invalid. Reload the collection and try again.", isConflict: true); }
    }

    private static MilkCollectionValues ToValues(MilkCollection x) => new(x.FarmerId, x.CollectorId, x.RouteId,
        x.CollectionDate, x.ShiftType, x.MilkType, x.QuantityLitres, x.FatPercentage, x.SNFPercentage);

    private static MilkCollectionCorrectionDetails Map(MilkCollectionCorrection x, string farmerCode, string farmerName)
    {
        var before = JsonSerializer.Deserialize<MilkCollectionValues>(x.BeforeValuesJson, SnapshotJson)
            ?? throw new InvalidOperationException("Correction's original values are invalid.");
        var proposed = JsonSerializer.Deserialize<MilkCollectionValues>(x.ProposedValuesJson, SnapshotJson)
            ?? throw new InvalidOperationException("Correction's proposed values are invalid.");
        return new MilkCollectionCorrectionDetails(x.Id, x.MilkCollectionId, farmerCode, farmerName, x.Reason,
            x.Status, before, proposed, x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc,
            x.ReviewNotes, Convert.ToBase64String(x.ExpectedCollectionRowVersion));
    }

    private void EnsureOwnerOrManager()
    {
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only a dairy Owner or Manager can request or review corrections.");
    }

    private async Task EnsureCorrectionGrantAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        if (!await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId
            && x.UserId == userId && x.Permission == TenantMilkCollectionPermission.CorrectCollections
            && x.RevokedAtUtc == null, cancellationToken))
            throw new UnauthorizedAccessException("The dairy Owner must grant you the Correct Collections permission first.");
    }
}
