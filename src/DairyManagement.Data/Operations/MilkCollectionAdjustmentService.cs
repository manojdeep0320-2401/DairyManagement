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

public sealed class MilkCollectionAdjustmentService(ApplicationDbContext db, ITenantContext tenantContext)
    : TenantOperationsServiceBase(db, tenantContext), IMilkCollectionAdjustmentService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    public async Task<MilkCollectionAdjustmentResult> RequestAsync(Guid collectionId,
        MilkCollectionAdjustmentRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        EnsureOwnerOrManager();
        await EnsurePermissionAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            throw new OperationalOperationException("Enter an adjustment reason with at least five characters.");
        var expected = DecodeVersion(request.ExpectedRowVersion);
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == collectionId, cancellationToken)
            ?? throw new OperationalOperationException("Milk collection was not found.");
        if (collection.CollectionStatus != MilkCollectionStatus.Settled)
            throw new OperationalOperationException("Separate settlement adjustments are only for settled collections.");
        if (!collection.RowVersion.SequenceEqual(expected))
            throw new OperationalOperationException("The settled collection changed. Reload it before proposing an adjustment.", isConflict: true);
        ValidateValues(request);
        var farmer = await Db.Farmers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Id == request.FarmerId, cancellationToken)
            ?? throw new OperationalOperationException("The adjustment farmer must belong to this dairy.");
        if (request.FarmerId != collection.FarmerId && !farmer.IsActive)
            throw new OperationalOperationException("A changed farmer must be active.");
        var routeId = request.RouteId;
        if (request.CollectorId.HasValue)
        {
            var collectorExists = await Db.Collectors.AnyAsync(x => x.Id == request.CollectorId.Value
                && x.TenantId == tenantId && x.IsActive, cancellationToken);
            if (!collectorExists) throw new OperationalOperationException("The adjustment collector must be active in this dairy.");
            var assignment = await Db.CollectorRouteAssignments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.CollectorId == request.CollectorId.Value && x.ShiftType == request.ShiftType
                && x.EffectiveFrom <= request.CollectionDate
                && (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= request.CollectionDate), cancellationToken)
                ?? throw new OperationalOperationException("The adjustment collector has no route assignment for this date and shift.");
            if (routeId.HasValue && routeId.Value != assignment.RouteId)
                throw new OperationalOperationException("The adjustment route does not match the collector's assignment.");
            routeId = assignment.RouteId;
        }
        if (routeId.HasValue)
        {
            if (!await Db.CollectionRoutes.AnyAsync(x => x.Id == routeId.Value && x.TenantId == tenantId && x.IsActive, cancellationToken))
                throw new OperationalOperationException("The adjustment route must be active in this dairy.");
            var farmerOnRoute = await Db.RouteVillages.AsNoTracking().Where(x => x.TenantId == tenantId
                    && x.RouteId == routeId.Value && x.IsActive)
                .Join(Db.Villages.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive),
                    link => new { link.VillageId, link.TenantId }, village => new { VillageId = village.Id, village.TenantId },
                    (link, village) => village)
                .AnyAsync(x => x.VillageName == farmer.Village && x.District == farmer.District && x.State == farmer.State, cancellationToken);
            if (!farmerOnRoute) throw new OperationalOperationException("The adjustment farmer's village is not mapped to the proposed route.");
        }

        var before = ToValues(collection);
        var proposed = new MilkCollectionValues(request.FarmerId, request.CollectorId, request.RouteId,
            request.CollectionDate, request.ShiftType, request.MilkType, request.QuantityLitres,
            request.FatPercentage, request.SNFPercentage) with { RouteId = routeId };
        var now = DateTimeOffset.UtcNow;
        var isOwner = TenantContext.IsOwner;
        var adjustment = new MilkCollectionAdjustment
        {
            TenantId = tenantId, MilkCollectionId = collection.Id, Reason = request.Reason.Trim(),
            OriginalValuesJson = JsonSerializer.Serialize(before, JsonOptions),
            ProposedValuesJson = JsonSerializer.Serialize(proposed, JsonOptions),
            ExpectedCollectionRowVersion = expected,
            Status = isOwner ? MilkCollectionAdjustmentStatus.Approved : MilkCollectionAdjustmentStatus.PendingApproval,
            RequestedBy = actor, RequestedAtUtc = now,
            ReviewedBy = isOwner ? actor : null, ReviewedAtUtc = isOwner ? now : null,
            ReviewNotes = isOwner ? "Recorded as a separate adjustment by an Owner; the settled collection remains unchanged." : null
        };
        if (!Db.Database.IsSqlServer()) adjustment.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.MilkCollectionAdjustments.Add(adjustment);
        AddAudit(tenantId, "MilkCollectionAdjustment", adjustment.Id,
            isOwner ? "SettledCollectionAdjustmentApproved" : "SettledCollectionAdjustmentRequested", actor,
            $"Collection {collection.Id}; reason: {adjustment.Reason}");
        await Db.SaveChangesAsync(cancellationToken);
        return new MilkCollectionAdjustmentResult(Map(adjustment));
    }

    public async Task<IReadOnlyList<MilkCollectionAdjustmentDetails>> SearchAsync(MilkCollectionAdjustmentStatus? status,
        CancellationToken cancellationToken)
    {
        RequireTenantId();
        EnsureOwnerOrManager();
        await EnsurePermissionAsync(cancellationToken);
        var query = Db.MilkCollectionAdjustments.AsNoTracking().Where(x => x.TenantId == TenantContext.TenantId);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var rows = await query.OrderByDescending(x => x.RequestedAtUtc).Take(500).ToListAsync(cancellationToken);
        return rows.Select(Map).ToArray();
    }

    public async Task<MilkCollectionAdjustmentResult?> ApproveAsync(Guid adjustmentId,
        ReviewMilkCollectionCorrectionRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only an Owner can approve settled adjustments.");
        await EnsurePermissionAsync(cancellationToken);
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var adjustment = await Db.MilkCollectionAdjustments.SingleOrDefaultAsync(x => x.Id == adjustmentId
            && x.TenantId == tenantId, cancellationToken);
        if (adjustment is null) return null;
        if (adjustment.Status != MilkCollectionAdjustmentStatus.PendingApproval)
            throw new OperationalOperationException("This adjustment is no longer waiting for approval.", isConflict: true);
        var collection = await Db.MilkCollections.AsNoTracking().SingleOrDefaultAsync(x => x.Id == adjustment.MilkCollectionId
            && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("The settled collection for this adjustment no longer exists.");
        if (collection.CollectionStatus != MilkCollectionStatus.Settled
            || !collection.RowVersion.SequenceEqual(adjustment.ExpectedCollectionRowVersion))
            throw new OperationalOperationException("The settled collection changed after this adjustment was submitted. Reject it and submit a new proposal.", isConflict: true);

        adjustment.Status = MilkCollectionAdjustmentStatus.Approved;
        adjustment.ReviewedBy = actor;
        adjustment.ReviewedAtUtc = DateTimeOffset.UtcNow;
        adjustment.ReviewNotes = CleanOptional(request.ReviewNotes);
        BumpToken(adjustment);
        AddAudit(tenantId, "MilkCollectionAdjustment", adjustment.Id, "SettledCollectionAdjustmentApproved", actor,
            $"Collection {collection.Id}; the settled collection was not modified.");
        await Db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new MilkCollectionAdjustmentResult(Map(adjustment));
    }

    public async Task<bool> RejectAsync(Guid adjustmentId, ReviewMilkCollectionCorrectionRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only an Owner can reject settled adjustments.");
        await EnsurePermissionAsync(cancellationToken);
        var adjustment = await Db.MilkCollectionAdjustments.SingleOrDefaultAsync(x => x.Id == adjustmentId
            && x.TenantId == tenantId, cancellationToken);
        if (adjustment is null) return false;
        if (adjustment.Status != MilkCollectionAdjustmentStatus.PendingApproval)
            throw new OperationalOperationException("This adjustment is no longer waiting for review.", isConflict: true);
        adjustment.Status = MilkCollectionAdjustmentStatus.Rejected;
        adjustment.ReviewedBy = actor;
        adjustment.ReviewedAtUtc = DateTimeOffset.UtcNow;
        adjustment.ReviewNotes = CleanOptional(request.ReviewNotes);
        BumpToken(adjustment);
        AddAudit(tenantId, "MilkCollectionAdjustment", adjustment.Id, "SettledCollectionAdjustmentRejected", actor,
            $"Collection {adjustment.MilkCollectionId}; {adjustment.ReviewNotes ?? "No review note"}");
        await Db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsurePermissionAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        if (!await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId
            && x.UserId == userId && x.Permission == TenantMilkCollectionPermission.CorrectCollections
            && x.RevokedAtUtc == null, cancellationToken))
            throw new UnauthorizedAccessException("The dairy Owner must grant you the Correct Collections permission first.");
    }

    private void EnsureOwnerOrManager()
    {
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only a dairy Owner or Manager can request settled adjustments.");
    }

    private static void ValidateValues(MilkCollectionAdjustmentRequest request)
    {
        if (request.FarmerId == Guid.Empty || request.CollectionDate == default
            || !Enum.IsDefined(request.ShiftType) || !Enum.IsDefined(request.MilkType)
            || request.QuantityLitres <= 0 || request.FatPercentage is < 0 or > 100 || request.SNFPercentage is < 0 or > 100)
            throw new OperationalOperationException("Adjustment farmer, date, shift, milk type, quantity, Fat, and SNF values must be valid.");
    }

    private void BumpToken(MilkCollectionAdjustment adjustment)
    {
        if (!Db.Database.IsSqlServer()) Db.Entry(adjustment).Property(x => x.RowVersion).CurrentValue = RandomNumberGenerator.GetBytes(8);
    }

    private static byte[] DecodeVersion(string value)
    {
        try { var bytes = Convert.FromBase64String(value); if (bytes.Length == 8) return bytes; }
        catch (FormatException) { }
        throw new OperationalOperationException("The collection version is invalid. Reload and try again.", isConflict: true);
    }

    private static MilkCollectionValues ToValues(MilkCollection x) => new(x.FarmerId, x.CollectorId, x.RouteId,
        x.CollectionDate, x.ShiftType, x.MilkType, x.QuantityLitres, x.FatPercentage, x.SNFPercentage);

    private static MilkCollectionAdjustmentDetails Map(MilkCollectionAdjustment x) => new(x.Id, x.MilkCollectionId,
        x.Reason, x.Status,
        JsonSerializer.Deserialize<MilkCollectionValues>(x.OriginalValuesJson, JsonOptions)
            ?? throw new InvalidOperationException("The original adjustment snapshot is invalid."),
        JsonSerializer.Deserialize<MilkCollectionValues>(x.ProposedValuesJson, JsonOptions)
            ?? throw new InvalidOperationException("The proposed adjustment snapshot is invalid."),
        x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc, x.ReviewNotes,
        Convert.ToBase64String(x.ExpectedCollectionRowVersion));
}
