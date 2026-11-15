using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class DistributionService
{
    public async Task<DeliveryConfirmation> ConfirmDeliveryAsync(DeliveryConfirmationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionConfirmDelivery, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A delivery idempotency key is required.");
        var replay = await Db.DeliveryConfirmations.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (replay is not null) return replay;
        if (request.Items is null || request.Items.Select(x => x.DispatchItemId).Distinct().Count() != request.Items.Count
            || request.Items.Any(x => x.DeliveredQuantityLitres < 0 || x.ReturnedQuantityLitres < 0)) throw new OperationalOperationException("Delivery lines must be unique and quantities cannot be negative.");
        if (request.Status == DeliveryStatus.Failed && (!request.FailureReason.HasValue || string.IsNullOrWhiteSpace(request.Reason))) throw new OperationalOperationException("Failed deliveries require a reason and failure category.");
        if (request.Status == DeliveryStatus.PartiallyDelivered && string.IsNullOrWhiteSpace(request.Reason)) throw new OperationalOperationException("Partial delivery requires a reason.");
        if (request.Latitude.HasValue != request.Longitude.HasValue || request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180
            || request.GpsAccuracyMeters < 0 || (request.Latitude.HasValue && !request.GpsCapturedAtUtc.HasValue)) throw new OperationalOperationException("GPS values must be a valid coordinate pair with accuracy and capture time.");
        if (request.ConfirmedAtUtc > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Delivery confirmation time cannot be in the future.");
        var dispatch = await Db.DistributionDispatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DispatchId, ct) ?? throw new OperationalOperationException("Dispatch not found.");
        await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct); await EnsureCentreScopeAsync(dispatch.CentreId, ct);
        if (dispatch.Status is not (DistributionDispatchStatus.InTransit or DistributionDispatchStatus.PartiallyDelivered or DistributionDispatchStatus.Delivered)) throw new OperationalOperationException("This dispatch is not in transit or awaiting confirmation.");
        _ = await CustomerAsync(tenant, request.CustomerId, ct);
        if (!await Db.DistributionCustomerAddresses.AnyAsync(x => x.TenantId == tenant && x.Id == request.AddressId && x.CustomerId == request.CustomerId, ct)) throw new OperationalOperationException("Delivery address does not belong to this customer.");
        var lineMap = new Dictionary<Guid, (DistributionDispatchItem Item, CustomerOrderItem OrderItem, CustomerOrder Order, decimal Remaining)>();
        foreach (var line in request.Items)
        {
            var item = await Db.DistributionDispatchItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == line.DispatchItemId && x.DistributionDispatchId == dispatch.Id, ct)
                ?? throw new OperationalOperationException("A delivery line does not belong to this dispatch.");
            var orderItem = await Db.CustomerOrderItems.SingleAsync(x => x.TenantId == tenant && x.Id == item.CustomerOrderItemId, ct);
            var order = await Db.CustomerOrders.SingleAsync(x => x.TenantId == tenant && x.Id == orderItem.CustomerOrderId, ct);
            if (order.CustomerId != request.CustomerId || order.DeliveryAddressId != request.AddressId) throw new OperationalOperationException("Confirm one customer and delivery address per confirmation.");
            var prior = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id)
                .Join(Db.DeliveryConfirmations, x => new { Id = x.DeliveryConfirmationId, x.TenantId }, h => new { Id = h.Id, h.TenantId }, (x, h) => x).ToListAsync(ct);
            var remaining = item.QuantityLitres - prior.Sum(x => x.DeliveredQuantityLitres + x.ReturnedQuantityLitres);
            if (line.DeliveredQuantityLitres + line.ReturnedQuantityLitres > remaining) throw new OperationalOperationException("Delivered plus refused/returned quantity exceeds the remaining dispatched quantity.");
            if (line.DeliveredQuantityLitres + line.ReturnedQuantityLitres == 0) throw new OperationalOperationException("Enter a delivered or returned quantity for each listed dispatch line.");
            lineMap.Add(line.DispatchItemId, (item, orderItem, order, remaining));
        }
        if (request.Status == DeliveryStatus.Failed && request.Items.Any(x => x.DeliveredQuantityLitres > 0)) throw new OperationalOperationException("Failed delivery cannot include delivered litres.");
        if (request.Status == DeliveryStatus.Delivered && request.Items.Any(x => x.ReturnedQuantityLitres > 0
                || x.DeliveredQuantityLitres != lineMap[x.DispatchItemId].Remaining))
            throw new OperationalOperationException("Delivered status requires every listed dispatch line to be fully delivered with no returned quantity.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var row = new DeliveryConfirmation { TenantId = tenant, DistributionDispatchId = dispatch.Id, CustomerId = request.CustomerId,
            AddressId = request.AddressId, Status = request.Status, ConfirmedAtUtc = request.ConfirmedAtUtc == default ? DateTimeOffset.UtcNow : request.ConfirmedAtUtc.ToUniversalTime(),
            ConfirmedBy = actor, IdempotencyKey = request.IdempotencyKey, ReceiverName = CleanOptional(request.ReceiverName), ReceiverPhone = CleanOptional(request.ReceiverPhone),
            FailureReason = request.FailureReason, Reason = CleanOptional(request.Reason), Latitude = request.Latitude, Longitude = request.Longitude,
            GpsAccuracyMeters = request.GpsAccuracyMeters, GpsCapturedAtUtc = request.GpsCapturedAtUtc?.ToUniversalTime() };
        Db.DeliveryConfirmations.Add(row);
        foreach (var line in request.Items)
        {
            var entry = lineMap[line.DispatchItemId];
            var confirmationLine = new DeliveryConfirmationItem { TenantId = tenant, DeliveryConfirmationId = row.Id,
                DispatchItemId = line.DispatchItemId, DeliveredQuantityLitres = line.DeliveredQuantityLitres,
                ReturnedQuantityLitres = line.ReturnedQuantityLitres, Reason = CleanOptional(line.Reason) ?? CleanOptional(request.Reason) };
            Db.DeliveryConfirmationItems.Add(confirmationLine);
            if (line.DeliveredQuantityLitres > 0)
                Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionDelivery,
                    LocationType = MilkStockLocationType.InTransit, CentreId = dispatch.CentreId, BatchId = entry.Item.BatchId,
                    QuantityOutLitres = line.DeliveredQuantityLitres, SourceType = nameof(DeliveryConfirmation), SourceReferenceId = row.Id,
                    SourceLineId = confirmationLine.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = dispatch.DispatchNumber });
            entry.OrderItem.DeliveredQuantityLitres += line.DeliveredQuantityLitres;
        }
        var dispatchItems = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.DistributionDispatchId == dispatch.Id).ToListAsync(ct);
        var allConfirmed = true; var anyDelivered = false;
        foreach (var item in dispatchItems)
        {
            var confirmedLines = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id).ToListAsync(ct);
            var accounted = confirmedLines.Sum(x => x.DeliveredQuantityLitres + x.ReturnedQuantityLitres);
            if (accounted < item.QuantityLitres) allConfirmed = false;
            if (confirmedLines.Any(x => x.DeliveredQuantityLitres > 0)) anyDelivered = true;
        }
        dispatch.Status = allConfirmed ? (anyDelivered ? DistributionDispatchStatus.Delivered : DistributionDispatchStatus.Failed)
            : (anyDelivered ? DistributionDispatchStatus.PartiallyDelivered : DistributionDispatchStatus.InTransit);
        Db.DeliveryStatusHistories.Add(new DeliveryStatusHistory { TenantId = tenant, DistributionDispatchId = dispatch.Id,
            Status = request.Status, ActorId = actor, Reason = request.Reason });
        AddAudit(tenant, nameof(DeliveryConfirmation), row.Id, "DeliveryConfirmed", actor,
            $"dispatch={dispatch.DispatchNumber}; status={row.Status}; delivered={request.Items.Sum(x => x.DeliveredQuantityLitres):0.000}; returned={request.Items.Sum(x => x.ReturnedQuantityLitres):0.000}; gps={(row.Latitude.HasValue ? "captured" : "not provided") }.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Dispatch changed during delivery confirmation. Reload and retry.", isConflict: true); }
        return row;
    }

    public async Task<MilkReturn> ReceiveReturnAsync(ReturnRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageReturns, ct);
        if (request.IdempotencyKey == Guid.Empty || request.Items is null || request.Items.Count == 0 || request.Items.Any(x => x.QuantityLitres <= 0)
            || request.Items.Select(x => x.DispatchItemId).Distinct().Count() != request.Items.Count) throw new OperationalOperationException("Return needs unique dispatch lines with positive quantities and an idempotency key.");
        var replay = await Db.MilkReturns.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct); if (replay is not null) return replay;
        var dispatch = await Db.DistributionDispatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DispatchId, ct) ?? throw new OperationalOperationException("Dispatch not found.");
        await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct); await EnsureCentreScopeAsync(dispatch.CentreId, ct);
        var confirmation = await Db.DeliveryConfirmations.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DeliveryConfirmationId && x.DistributionDispatchId == dispatch.Id, ct)
            ?? throw new OperationalOperationException("Delivery confirmation does not belong to this dispatch.");
        var tank = await Db.MilkStorageTanks.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.QuarantineTankId && x.IsActive && x.IsQuarantineOnly, ct)
            ?? throw new OperationalOperationException("Select an active tank explicitly designated for quarantine.");
        if (tank.ChillingCentreId != dispatch.CentreId || tank.IsUnderMaintenance) throw new OperationalOperationException("Quarantine tank must be active, out of maintenance and in the dispatch centre.");
        if (request.TemperatureCelsius is < -100 or > 100) throw new OperationalOperationException("Return temperature is outside the supported measurement range.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var row = new MilkReturn { TenantId = tenant, ReturnNumber = $"RET-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            DistributionDispatchId = dispatch.Id, DeliveryConfirmationId = confirmation.Id, QuarantineTankId = tank.Id,
            Reason = Normalize(request.Reason, 500, "Return reason"), TemperatureCelsius = request.TemperatureCelsius,
            ReceivedAtUtc = DateTimeOffset.UtcNow, ReceivedBy = actor, IdempotencyKey = request.IdempotencyKey };
        Db.MilkReturns.Add(row);
        var tankBalance = await TankBalanceAsync(tenant, tank.Id, ct);
        foreach (var line in request.Items)
        {
            var confirmationLine = await Db.DeliveryConfirmationItems.SingleOrDefaultAsync(x => x.TenantId == tenant
                && x.DeliveryConfirmationId == confirmation.Id && x.DispatchItemId == line.DispatchItemId, ct)
                ?? throw new OperationalOperationException("Return line was not marked as returned by the delivery confirmation.");
            var prior = await Db.MilkReturnItems.Where(x => x.TenantId == tenant && x.DispatchItemId == line.DispatchItemId)
                .Join(Db.MilkReturns, x => new { Id = x.MilkReturnId, x.TenantId }, h => new { Id = h.Id, h.TenantId }, (x, h) => new { Item = x, h.DeliveryConfirmationId }).ToListAsync(ct);
            var alreadyReceived = prior.Where(x => x.DeliveryConfirmationId == confirmation.Id).Sum(x => x.Item.QuantityLitres);
            var confirmedReturned = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DeliveryConfirmationId == confirmation.Id && x.DispatchItemId == line.DispatchItemId)
                .SumAsync(x => (decimal?)x.ReturnedQuantityLitres, ct) ?? 0m;
            if (alreadyReceived + line.QuantityLitres > confirmedReturned) throw new OperationalOperationException("Physically received return cannot exceed the quantity recorded as returned at delivery.");
            var dispatchItem = await Db.DistributionDispatchItems.SingleAsync(x => x.TenantId == tenant && x.Id == line.DispatchItemId, ct);
            var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == dispatchItem.BatchId, ct);
            if (tank.CompatibilityPolicy == MilkTankCompatibilityPolicy.CowOnly && (batch.IsMixed || batch.MilkType != MilkType.Cow)
                || tank.CompatibilityPolicy == MilkTankCompatibilityPolicy.BuffaloOnly && (batch.IsMixed || batch.MilkType != MilkType.Buffalo)
                || batch.IsMixed && tank.CompatibilityPolicy != MilkTankCompatibilityPolicy.MixedAllowed) throw new OperationalOperationException("Quarantine tank is not compatible with the returned milk.");
            var inTransit = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.InTransit
                && x.SourceType == nameof(DistributionDispatch) && x.SourceReferenceId == dispatch.Id && x.BatchId == batch.Id)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            if (line.QuantityLitres > inTransit) throw new OperationalOperationException("Return quantity exceeds remaining milk in transit.", isConflict: true);
            var returnItem = new MilkReturnItem { TenantId = tenant, MilkReturnId = row.Id, DispatchItemId = line.DispatchItemId, BatchId = batch.Id, QuantityLitres = line.QuantityLitres };
            Db.MilkReturnItems.Add(returnItem);
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionReturnTransitOut,
                LocationType = MilkStockLocationType.InTransit, CentreId = dispatch.CentreId, BatchId = batch.Id, QuantityOutLitres = line.QuantityLitres,
                SourceType = nameof(MilkReturn), SourceReferenceId = row.Id, SourceLineId = returnItem.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = row.ReturnNumber });
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionReturnQuarantineIn,
                LocationType = MilkStockLocationType.Tank, CentreId = dispatch.CentreId, TankId = tank.Id, BatchId = batch.Id, IsQuarantined = true,
                QuantityInLitres = line.QuantityLitres, SourceType = nameof(MilkReturn), SourceReferenceId = row.Id, SourceLineId = returnItem.Id,
                IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = row.ReturnNumber });
        }
        if (tankBalance.Usable + tankBalance.Quarantined + request.Items.Sum(x => x.QuantityLitres) > tank.CapacityLitres) throw new OperationalOperationException("Quarantine tank capacity would be exceeded.");
        tank.StockRevision++; AddAudit(tenant, nameof(MilkReturn), row.Id, "MilkReturnQuarantined", actor, $"{request.Items.Sum(x => x.QuantityLitres):0.000} L; reason={row.Reason}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Quarantine stock changed during return receipt. Reload and retry.", isConflict: true); }
        return row;
    }

    public async Task<ReturnQualityInspection> RecordReturnInspectionAsync(ReturnInspectionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageReturns, ct);
        if (!TenantContext.IsOwner && !await Permissions.HasAsync(TenantMilkCollectionPermission.QualityDecide, ct)) throw new UnauthorizedAccessException("Quality.Decide permission is required for return milk quality review.");
        var item = await Db.MilkReturnItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.ReturnItemId, ct) ?? throw new OperationalOperationException("Return item not found.");
        var ret = await Db.MilkReturns.SingleAsync(x => x.TenantId == tenant && x.Id == item.MilkReturnId, ct);
        var dispatchItem = await Db.DistributionDispatchItems.SingleAsync(x => x.TenantId == tenant && x.Id == item.DispatchItemId, ct);
        var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == item.BatchId, ct);
        var testedDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, await GetZoneAsync(tenant, ct)).DateTime);
        var standard = request.QualityStandardId.HasValue
            ? await Db.MilkQualityStandards.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.QualityStandardId && x.MilkType == batch.MilkType && x.Status == MilkQualityStandardStatus.Approved && x.EffectiveFrom <= testedDate && (!x.EffectiveTo.HasValue || x.EffectiveTo > testedDate), ct)
            : null;
        if (standard is null && request.QualityStandardId.HasValue) throw new OperationalOperationException("Selected quality standard is not approved, current, or compatible with the returned milk.");
        var assays = request.Assays ?? [];
        if (assays.Select(x => x.TestType).Distinct().Count() != assays.Count || assays.Any(x => !Enum.IsDefined(x.TestType) || !Enum.IsDefined(x.Result))) throw new OperationalOperationException("Return quality assay types must be valid and unique.");
        var test = new RecordMilkQualityTestRequest(Guid.NewGuid(), request.FatPercentage, request.SNFPercentage, request.TemperatureCelsius,
            request.Density, request.DensityUnit, request.Acidity, request.AcidityUnit, request.AcidityMethod,
            assays.Any(x => x.Result == MilkAdulterationResult.Positive) ? MilkAdulterationResult.Positive : assays.Count > 0 && assays.All(x => x.Result == MilkAdulterationResult.Negative) ? MilkAdulterationResult.Negative : MilkAdulterationResult.NotTested,
            null, Normalize(request.TestMethod, 100, "Test method"), null, DateTimeOffset.UtcNow, CleanOptional(request.Notes));
        var assessment = MilkQualityService.Assess(test, standard);
        var requiredAssays = new[] { MilkAdulterationTestType.AddedWater, MilkAdulterationTestType.Starch,
            MilkAdulterationTestType.Detergent, MilkAdulterationTestType.Neutralizers, MilkAdulterationTestType.Urea };
        var completeNegativePanel = requiredAssays.All(type => assays.Any(x => x.TestType == type && x.Result == MilkAdulterationResult.Negative));
        var status = assessment == MilkQualityAssessmentStatus.OutsideStandard || assays.Any(x => x.Result == MilkAdulterationResult.Positive)
            ? ReturnQualityStatus.Rejected
            : assessment == MilkQualityAssessmentStatus.WithinStandard && completeNegativePanel
                ? ReturnQualityStatus.Accepted : ReturnQualityStatus.Inconclusive;
        var inspection = new ReturnQualityInspection { TenantId = tenant, MilkReturnItemId = item.Id,
            MilkQualityStandardId = standard?.Id, Status = status, AssessmentStatus = assessment,
            FatPercentage = request.FatPercentage, SNFPercentage = request.SNFPercentage, TemperatureCelsius = request.TemperatureCelsius,
            Density = request.Density, DensityUnit = CleanOptional(request.DensityUnit), Acidity = request.Acidity,
            AcidityUnit = CleanOptional(request.AcidityUnit), AcidityMethod = CleanOptional(request.AcidityMethod),
            TestMethod = test.TestMethod, Notes = CleanOptional(request.Notes), TestedAtUtc = DateTimeOffset.UtcNow, TestedBy = actor,
            DecidedBy = actor, DecidedAtUtc = DateTimeOffset.UtcNow };
        Db.ReturnQualityInspections.Add(inspection);
        foreach (var assay in assays) Db.ReturnQualityInspectionAssays.Add(new ReturnQualityInspectionAssay { TenantId = tenant,
            ReturnQualityInspectionId = inspection.Id, TestType = assay.TestType, Result = assay.Result, Method = CleanOptional(assay.Method), TestedAtUtc = DateTimeOffset.UtcNow, TestedBy = actor });
        item.QualityStatus = status; ret.Status = status == ReturnQualityStatus.Rejected ? MilkReturnStatus.Rejected : MilkReturnStatus.DispositionPending;
        AddAudit(tenant, nameof(ReturnQualityInspection), inspection.Id, "ReturnQualityReviewed", actor, $"return={ret.ReturnNumber}; status={status}; assessment={assessment}; standard={standard?.Id}.");
        await Db.SaveChangesAsync(ct); return inspection;
    }

    public async Task ApproveReturnDispositionAsync(Guid returnItemId, ReturnDispositionRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageReturns, ct);
        if (!Enum.IsDefined(request.Disposition)) throw new OperationalOperationException("Choose a supported return disposition.");
        var item = await Db.MilkReturnItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == returnItemId, ct) ?? throw new OperationalOperationException("Return item not found.");
        if (item.QualityStatus != ReturnQualityStatus.Accepted) throw new OperationalOperationException("Return quality must be accepted before disposition approval.");
        if (item.ApprovedDisposition.HasValue) throw new OperationalOperationException("This return item already has a final disposition.", isConflict: true);
        var ret = await Db.MilkReturns.SingleAsync(x => x.TenantId == tenant && x.Id == item.MilkReturnId, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var quarantine = await Db.MilkStorageTanks.SingleAsync(x => x.TenantId == tenant && x.Id == ret.QuarantineTankId, ct);
        var reason = Normalize(request.Reason, 500, "Disposition reason");
        if (request.Disposition == ReturnDisposition.Disposal) throw new OperationalOperationException("Use the separate approved wastage workflow to dispose returned milk.");
        var pendingWastage = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.MilkReturnItemId == item.Id
            && x.Status == DistributionWastageStatus.PendingApproval).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        if (pendingWastage > 0) throw new OperationalOperationException("Resolve pending wastage requests before approving the remaining return disposition.");
        var releaseQuantity = item.QuantityLitres - item.ReleasedQuantityLitres - item.WastedQuantityLitres;
        if (releaseQuantity <= 0) throw new OperationalOperationException("No unreconciled returned milk remains for disposition.");
        if (request.Disposition == ReturnDisposition.Saleable)
        {
            var target = await Db.MilkStorageTanks.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DestinationTankId && x.IsActive && !x.IsQuarantineOnly, ct)
                ?? throw new OperationalOperationException("Select an active non-quarantine tank for approved stock release.");
            if (target.IsUnderMaintenance || target.ChillingCentreId != quarantine.ChillingCentreId) throw new OperationalOperationException("Release tank must be available at the quarantine centre.");
            var balance = await TankBalanceAsync(tenant, target.Id, ct); if (balance.Usable + balance.Quarantined + releaseQuantity > target.CapacityLitres) throw new OperationalOperationException("Release tank capacity would be exceeded.");
            var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == item.BatchId, ct);
            if ((target.CompatibilityPolicy == MilkTankCompatibilityPolicy.CowOnly && (batch.IsMixed || batch.MilkType != MilkType.Cow))
                || (target.CompatibilityPolicy == MilkTankCompatibilityPolicy.BuffaloOnly && (batch.IsMixed || batch.MilkType != MilkType.Buffalo))
                || (batch.IsMixed && target.CompatibilityPolicy != MilkTankCompatibilityPolicy.MixedAllowed)) throw new OperationalOperationException("Approved stock release tank is incompatible with the returned batch.");
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionReleaseQuarantineOut,
                LocationType = MilkStockLocationType.Tank, CentreId = quarantine.ChillingCentreId, TankId = quarantine.Id, BatchId = item.BatchId,
                IsQuarantined = true, QuantityOutLitres = releaseQuantity, SourceType = nameof(MilkReturnItem), SourceReferenceId = item.Id,
                SourceLineId = item.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = ret.ReturnNumber });
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionReleaseTankIn,
                LocationType = MilkStockLocationType.Tank, CentreId = target.ChillingCentreId, TankId = target.Id, BatchId = item.BatchId,
                IsQuarantined = false, QuantityInLitres = releaseQuantity, SourceType = nameof(MilkReturnItem), SourceReferenceId = item.Id,
                SourceLineId = item.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = ret.ReturnNumber });
            target.StockRevision++;
        }
        else
        {
            if (request.DestinationTankId != Guid.Empty) throw new OperationalOperationException("Internal-use disposition does not accept a saleable destination tank.");
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionReleaseQuarantineOut,
                LocationType = MilkStockLocationType.Tank, CentreId = quarantine.ChillingCentreId, TankId = quarantine.Id, BatchId = item.BatchId,
                IsQuarantined = true, QuantityOutLitres = releaseQuantity, SourceType = nameof(MilkReturnItem), SourceReferenceId = item.Id,
                SourceLineId = item.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = $"Internal use: {reason}" });
        }
        var priorInspections = await Db.ReturnQualityInspections.Where(x => x.TenantId == tenant && x.MilkReturnItemId == item.Id && x.Status == ReturnQualityStatus.Accepted).ToListAsync(ct);
        if (priorInspections.Count == 0) throw new OperationalOperationException("A passing return quality recheck is required before release.");
        item.ApprovedDisposition = request.Disposition; item.DispositionReason = reason; item.DispositionApprovedBy = actor; item.DispositionApprovedAtUtc = DateTimeOffset.UtcNow;
        item.ReleasedQuantityLitres += releaseQuantity;
        var returnItems = await Db.MilkReturnItems.Where(x => x.TenantId == tenant && x.MilkReturnId == ret.Id).ToListAsync(ct);
        if (returnItems.All(x => x.ApprovedDisposition.HasValue || x.WastedQuantityLitres >= x.QuantityLitres)) ret.Status = request.Disposition == ReturnDisposition.Saleable ? MilkReturnStatus.Released : MilkReturnStatus.Released;
        AddAudit(tenant, nameof(MilkReturnItem), item.Id, "ReturnDispositionApproved", actor, $"{request.Disposition}; {reason}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Quarantine stock changed during disposition. Reload and retry.", isConflict: true); }
        await UpdateReconciliationAsync(tenant, ret.DistributionDispatchId, ct);
    }

    public async Task<DistributionWastage> RequestWastageAsync(WastageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageReturns, ct);
        if (request.IdempotencyKey == Guid.Empty || request.QuantityLitres <= 0 || request.ReturnItemId.HasValue == request.DispatchItemId.HasValue)
            throw new OperationalOperationException("Distribution wastage must identify exactly one return item or in-transit dispatch item and a positive quantity.");
        var replay = await Db.DistributionWastages.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct); if (replay is not null) return replay;
        Guid batchId; Guid tankId;
        if (request.ReturnItemId.HasValue)
        {
            var item = await Db.MilkReturnItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.ReturnItemId.Value, ct)
                ?? throw new OperationalOperationException("Return item not found.");
            var ret = await Db.MilkReturns.SingleAsync(x => x.TenantId == tenant && x.Id == item.MilkReturnId, ct);
            var alreadyRequested = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.MilkReturnItemId == item.Id && x.Status != DistributionWastageStatus.Rejected)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (alreadyRequested + item.ReleasedQuantityLitres + item.WastedQuantityLitres + request.QuantityLitres > item.QuantityLitres)
                throw new OperationalOperationException("Wastage request exceeds remaining quarantined return quantity.");
            if (request.BatchId != Guid.Empty && request.BatchId != item.BatchId || request.TankId != Guid.Empty && request.TankId != ret.QuarantineTankId)
                throw new OperationalOperationException("Return wastage batch and tank must match the quarantined return record.");
            batchId = item.BatchId; tankId = ret.QuarantineTankId;
        }
        else
        {
            var dispatchItem = await Db.DistributionDispatchItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DispatchItemId!.Value, ct)
                ?? throw new OperationalOperationException("Dispatch item not found.");
            var dispatch = await Db.DistributionDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == dispatchItem.DistributionDispatchId, ct);
            await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct); await EnsureCentreScopeAsync(dispatch.CentreId, ct);
            if (dispatch.Status is not (DistributionDispatchStatus.InTransit or DistributionDispatchStatus.PartiallyDelivered))
                throw new OperationalOperationException("Transit wastage can only be requested while the dispatch remains in transit.");
            var confirmed = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == dispatchItem.Id)
                .SumAsync(x => (decimal?)(x.DeliveredQuantityLitres + x.ReturnedQuantityLitres), ct) ?? 0m;
            var posted = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.DispatchItemId == dispatchItem.Id && x.Status == DistributionWastageStatus.Posted)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            var pending = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.DispatchItemId == dispatchItem.Id && x.Status == DistributionWastageStatus.PendingApproval)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (confirmed + posted + pending + request.QuantityLitres > dispatchItem.QuantityLitres)
                throw new OperationalOperationException("Transit wastage request exceeds the unconfirmed, unwasted dispatch quantity.");
            if (request.BatchId != Guid.Empty && request.BatchId != dispatchItem.BatchId || request.TankId != Guid.Empty && request.TankId != dispatchItem.TankId)
                throw new OperationalOperationException("Transit wastage batch and source tank must match the dispatch item.");
            batchId = dispatchItem.BatchId; tankId = dispatchItem.TankId;
        }
        var row = new DistributionWastage { TenantId = tenant, WastageNumber = $"WST-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            MilkReturnItemId = request.ReturnItemId, DispatchItemId = request.DispatchItemId, BatchId = batchId, TankId = tankId, QuantityLitres = request.QuantityLitres,
            Reason = Normalize(request.Reason, 500, "Wastage reason"), IdempotencyKey = request.IdempotencyKey, RequestedBy = actor };
        Db.DistributionWastages.Add(row); AddAudit(tenant, nameof(DistributionWastage), row.Id, "WastageRequested", actor, $"{row.QuantityLitres:0.000} L; {row.Reason}."); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DistributionWastage> ReviewWastageAsync(Guid id, bool approve, string reason, string expectedVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionApproveWastage, ct);
        var row = await Db.DistributionWastages.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Wastage request not found.");
        CheckVersion(expectedVersion, row.RowVersion); if (row.Status != DistributionWastageStatus.PendingApproval) throw new OperationalOperationException("Wastage request is already reviewed.");
        if (row.RequestedBy == actor) throw new UnauthorizedAccessException("Wastage requester cannot approve the same wastage.");
        row.ReviewReason = Normalize(reason, 500, "Review reason"); row.ApprovedBy = actor; row.ApprovedAtUtc = DateTimeOffset.UtcNow;
        if (!approve) { row.Status = DistributionWastageStatus.Rejected; AddAudit(tenant, nameof(DistributionWastage), row.Id, "WastageRejected", actor, row.ReviewReason); await Db.SaveChangesAsync(ct); return row; }
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var tank = await Db.MilkStorageTanks.SingleAsync(x => x.TenantId == tenant && x.Id == row.TankId, ct);
        MilkReturn? ret = null;
        if (row.MilkReturnItemId.HasValue)
        {
            var item = await Db.MilkReturnItems.SingleAsync(x => x.TenantId == tenant && x.Id == row.MilkReturnItemId.Value, ct);
            var pendingTotal = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.MilkReturnItemId == item.Id && x.Status == DistributionWastageStatus.PendingApproval)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (item.ReleasedQuantityLitres + item.WastedQuantityLitres + pendingTotal > item.QuantityLitres)
                throw new OperationalOperationException("Concurrent return wastage approvals exceed the return quantity.", isConflict: true);
            var balance = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank && x.TankId == tank.Id && x.BatchId == row.BatchId && x.IsQuarantined)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            if (balance < row.QuantityLitres) throw new OperationalOperationException("Quarantined stock is lower than the wastage request.", isConflict: true);
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionWastage,
                LocationType = MilkStockLocationType.Tank, CentreId = tank.ChillingCentreId, TankId = tank.Id, BatchId = row.BatchId, IsQuarantined = true,
                QuantityOutLitres = row.QuantityLitres, SourceType = nameof(DistributionWastage), SourceReferenceId = row.Id, SourceLineId = row.Id,
                IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = row.Reason });
            item.WastedQuantityLitres += row.QuantityLitres; tank.StockRevision++;
            if (item.ReleasedQuantityLitres + item.WastedQuantityLitres >= item.QuantityLitres) item.ApprovedDisposition ??= ReturnDisposition.Disposal;
            ret = await Db.MilkReturns.SingleAsync(x => x.TenantId == tenant && x.Id == item.MilkReturnId, ct);
            var returnItems = await Db.MilkReturnItems.Where(x => x.TenantId == tenant && x.MilkReturnId == ret.Id).ToListAsync(ct);
            if (returnItems.All(x => x.ReleasedQuantityLitres + x.WastedQuantityLitres >= x.QuantityLitres)) ret.Status = MilkReturnStatus.Wasted;
        }
        else
        {
            var dispatchItem = await Db.DistributionDispatchItems.SingleAsync(x => x.TenantId == tenant && x.Id == row.DispatchItemId, ct);
            var dispatch = await Db.DistributionDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == dispatchItem.DistributionDispatchId, ct);
            await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct); await EnsureCentreScopeAsync(dispatch.CentreId, ct);
            var confirmed = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == dispatchItem.Id)
                .SumAsync(x => (decimal?)(x.DeliveredQuantityLitres + x.ReturnedQuantityLitres), ct) ?? 0m;
            var posted = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.DispatchItemId == dispatchItem.Id && x.Status == DistributionWastageStatus.Posted)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            var pending = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.DispatchItemId == dispatchItem.Id && x.Status == DistributionWastageStatus.PendingApproval)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (confirmed + posted + pending > dispatchItem.QuantityLitres)
                throw new OperationalOperationException("Concurrent transit wastage approvals exceed the remaining in-transit quantity.", isConflict: true);
            var inTransit = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.InTransit
                && x.SourceType == nameof(DistributionDispatch) && x.SourceReferenceId == dispatch.Id && x.BatchId == row.BatchId)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            if (inTransit < row.QuantityLitres) throw new OperationalOperationException("In-transit stock is lower than the wastage request.", isConflict: true);
            Db.MilkStockMovements.Add(new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionWastage,
                LocationType = MilkStockLocationType.InTransit, CentreId = dispatch.CentreId, TankId = tank.Id, BatchId = row.BatchId,
                QuantityOutLitres = row.QuantityLitres, SourceType = nameof(DistributionWastage), SourceReferenceId = row.Id, SourceLineId = row.Id,
                IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = row.Reason });
        }
        row.Status = DistributionWastageStatus.Posted;
        AddAudit(tenant, nameof(DistributionWastage), row.Id, "WastagePosted", actor, $"{row.QuantityLitres:0.000} L; approved by {actor}; {row.ReviewReason}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Distribution stock changed during wastage posting. Reload and retry.", isConflict: true); }
        var dispatchId = ret?.DistributionDispatchId ?? await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.Id == row.DispatchItemId).Select(x => x.DistributionDispatchId).SingleAsync(ct);
        await UpdateReconciliationAsync(tenant, dispatchId, ct); return row;
    }

    private async Task UpdateReconciliationAsync(Guid tenant, Guid dispatchId, CancellationToken ct)
    {
        var dispatch = await Db.DistributionDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == dispatchId, ct);
        var items = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.DistributionDispatchId == dispatchId).ToListAsync(ct);
        foreach (var item in items)
        {
            var delivered = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id).SumAsync(x => (decimal?)x.DeliveredQuantityLitres, ct) ?? 0m;
            var returnedRecorded = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id).SumAsync(x => (decimal?)x.ReturnedQuantityLitres, ct) ?? 0m;
            var returns = await Db.MilkReturnItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id).ToListAsync(ct);
            var returnReceived = returns.Sum(x => x.QuantityLitres); var disposed = returns.Sum(x => x.ReleasedQuantityLitres + x.WastedQuantityLitres);
            if (delivered + returnReceived + (item.QuantityLitres - delivered - returnedRecorded) > item.QuantityLitres || returnReceived > returnedRecorded || disposed > returnReceived)
                throw new OperationalOperationException("Distribution reconciliation totals are inconsistent.", isConflict: true);
        }
        var fullyAccounted = true;
        foreach (var item in items)
        {
            var delivered = await Db.DeliveryConfirmationItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id).SumAsync(x => (decimal?)x.DeliveredQuantityLitres, ct) ?? 0m;
            var returned = await Db.MilkReturnItems.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id).ToListAsync(ct);
            var directWastage = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.DispatchItemId == item.Id
                && x.Status == DistributionWastageStatus.Posted).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (delivered + returned.Sum(x => x.ReleasedQuantityLitres + x.WastedQuantityLitres) + directWastage < item.QuantityLitres) fullyAccounted = false;
        }
        if (fullyAccounted) dispatch.Status = DistributionDispatchStatus.Reconciled;
        await Db.SaveChangesAsync(ct);
    }
}
