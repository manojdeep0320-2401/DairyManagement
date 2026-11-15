using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class DistributionService
{
    public async Task<IReadOnlyList<DistributionStockAvailability>> GetAvailabilityAsync(Guid centreId, Guid? tankId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct); await EnsureCentreScopeAsync(centreId, ct);
        var movements = Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank
            && x.CentreId == centreId && !x.IsQuarantined && (tankId == null || x.TankId == tankId));
        var totals = await movements.GroupBy(x => new { x.TankId, x.BatchId }).Select(g => new
        { g.Key.TankId, g.Key.BatchId, Quantity = g.Sum(x => x.QuantityInLitres - x.QuantityOutLitres) }).Where(x => x.Quantity > 0).ToListAsync(ct);
        var batchIds = totals.Select(x => x.BatchId).Distinct().ToArray();
        var withdrawalHeldBatchIds = await (from source in Db.MilkBatchSources.AsNoTracking()
            join link in Db.MilkWithdrawalBatchLinks.AsNoTracking() on new { source.TenantId, CollectionId = source.MilkCollectionId }
                equals new { link.TenantId, CollectionId = (Guid?)link.MilkCollectionId }
            join restriction in Db.MilkWithdrawalRestrictions.AsNoTracking() on new { link.TenantId, link.RestrictionId }
                equals new { restriction.TenantId, RestrictionId = restriction.Id }
            where source.TenantId == tenant && batchIds.Contains(source.BatchId)
                && restriction.Status != MilkWithdrawalStatus.Cleared
            select source.BatchId).Distinct().ToArrayAsync(ct);
        var batches = await Db.MilkBatches.AsNoTracking().Where(x => x.TenantId == tenant && batchIds.Contains(x.Id)
            && !withdrawalHeldBatchIds.Contains(x.Id)
            && (x.QualityStatus == MilkBatchQualityStatus.Accepted || x.QualityStatus == MilkBatchQualityStatus.UntestedAccepted))
            .ToDictionaryAsync(x => x.Id, ct);
        var tankIds = totals.Where(x => x.TankId.HasValue).Select(x => x.TankId!.Value).Distinct().ToArray();
        var reservations = await Db.DistributionStockReservations.AsNoTracking().Where(x => x.TenantId == tenant
            && tankIds.Contains(x.TankId) && x.Status == StockReservationStatus.Active && x.ExpiresAtUtc > DateTimeOffset.UtcNow)
            .GroupBy(x => new { x.TankId, x.BatchId }).Select(g => new { g.Key.TankId, g.Key.BatchId, Quantity = g.Sum(x => x.QuantityLitres) })
            .ToDictionaryAsync(x => (x.TankId, x.BatchId), x => x.Quantity, ct);
        var result = new List<DistributionStockAvailability>();
        foreach (var row in totals.Where(x => x.TankId.HasValue && batches.ContainsKey(x.BatchId)))
        {
            var tank = row.TankId!.Value; var batch = batches[row.BatchId];
            var reserved = reservations.GetValueOrDefault((tank, batch.Id));
            result.Add(new(centreId, tank, batch.Id, batch.MilkType, batch.IsMixed, row.Quantity, reserved,
                Math.Max(0m, row.Quantity - reserved), batch.QualityStatus));
        }
        return result.OrderBy(x => x.TankId).ThenBy(x => x.BatchId).ToArray();
    }

    public async Task<DistributionDispatchSummary> CreateDispatchAsync(DistributionDispatchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        if (request.IdempotencyKey == Guid.Empty || request.Items is null || request.Items.Count == 0) throw new OperationalOperationException("Add dispatch lines and an idempotency key.");
        var old = await Db.DistributionDispatches.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (old is not null) return await DispatchSummaryAsync(old, ct);
        await EnsureCentreScopeAsync(request.CentreId, ct); await EnsureRouteScopeAsync(request.RouteId, request.DispatchDate, ct);
        if (request.Items.Select(x => x.OrderItemId).Distinct().Count() != request.Items.Count || request.Items.Any(x => x.QuantityLitres <= 0))
            throw new OperationalOperationException("Each order item can appear once in a dispatch and its quantity must be positive.");
        if (request.RouteAssignmentId is null) throw new OperationalOperationException("Assign an active driver and vehicle to the route before dispatch planning.");
        var assignment = await Db.DeliveryRouteAssignments.SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.Id == request.RouteAssignmentId && x.DeliveryRouteId == request.RouteId && x.BusinessDate == request.DispatchDate && x.IsActive, ct);
        if (assignment is null) throw new OperationalOperationException("The route has no active driver/vehicle assignment for this date.");
        var profile = await Db.DistributionVehicleProfiles.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == assignment.VehicleProfileId && x.IsAvailable, ct)
            ?? throw new OperationalOperationException("Assigned vehicle is unavailable.");
        var route = await Db.DeliveryRoutes.SingleAsync(x => x.TenantId == tenant && x.Id == request.RouteId, ct);
        if (route.CentreId.HasValue && route.CentreId != request.CentreId) throw new OperationalOperationException("The route is assigned to a different centre.");
        var items = new List<(DistributionDispatchLineRequest Request, CustomerOrderItem OrderItem, CustomerOrder Order, MilkProduct Product, MilkBatch Batch, MilkStorageTank Tank)>();
        foreach (var line in request.Items)
        {
            var orderItem = await Db.CustomerOrderItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == line.OrderItemId, ct)
                ?? throw new OperationalOperationException("An order line was not found in this dairy.");
            var order = await Db.CustomerOrders.SingleAsync(x => x.TenantId == tenant && x.Id == orderItem.CustomerOrderId, ct);
            if (order.Status is not (CustomerOrderStatus.Confirmed or CustomerOrderStatus.Allocated or CustomerOrderStatus.PartiallyDispatched)
                || order.DeliveryDate != request.DispatchDate || order.ShiftType != request.ShiftType)
                throw new OperationalOperationException("Dispatch lines must belong to confirmed orders with the same delivery date and shift.");
            if (!await Db.DeliveryRouteStops.AnyAsync(x => x.TenantId == tenant && x.DeliveryRouteId == request.RouteId && x.CustomerId == order.CustomerId && x.AddressId == order.DeliveryAddressId && x.IsActive, ct))
                throw new OperationalOperationException("A customer order is not assigned to a stop on this delivery route.");
            var remaining = orderItem.OrderedQuantityLitres - orderItem.DispatchedQuantityLitres;
            if (line.QuantityLitres > remaining) throw new OperationalOperationException("Dispatch quantity exceeds the remaining confirmed order quantity.");
            var product = await Db.MilkProducts.SingleAsync(x => x.TenantId == tenant && x.Id == orderItem.ProductId && x.IsActive, ct);
            var tank = await Db.MilkStorageTanks.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == line.TankId && x.IsActive && x.ChillingCentreId == request.CentreId, ct)
                ?? throw new OperationalOperationException("The selected active tank is not in the dispatch centre.");
            if (tank.IsUnderMaintenance || tank.IsQuarantineOnly) throw new OperationalOperationException("Dispatch cannot use a tank under maintenance or reserved for quarantine.");
            var batch = await Db.MilkBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == line.BatchId && x.CentreId == request.CentreId, ct)
                ?? throw new OperationalOperationException("The selected batch is not in this centre.");
            if (batch.QualityStatus is not (MilkBatchQualityStatus.Accepted or MilkBatchQualityStatus.UntestedAccepted)) throw new OperationalOperationException("Only eligible accepted stock can be dispatched.");
            var hasActiveWithdrawalHold = await (from source in Db.MilkBatchSources
                join link in Db.MilkWithdrawalBatchLinks on new { source.TenantId, CollectionId = source.MilkCollectionId }
                    equals new { link.TenantId, CollectionId = (Guid?)link.MilkCollectionId }
                join restriction in Db.MilkWithdrawalRestrictions on new { link.TenantId, link.RestrictionId }
                    equals new { restriction.TenantId, RestrictionId = restriction.Id }
                where source.TenantId == tenant && source.BatchId == batch.Id
                    && restriction.Status != MilkWithdrawalStatus.Cleared
                select source.Id).AnyAsync(ct);
            if (hasActiveWithdrawalHold) throw new OperationalOperationException("A batch with an active animal milk withdrawal hold cannot be dispatched.");
            if (!await Db.MilkStockMovements.AnyAsync(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank && x.TankId == tank.Id && x.BatchId == batch.Id && !x.IsQuarantined && x.QuantityInLitres > 0, ct))
                throw new OperationalOperationException("The selected batch has no usable stock in this tank.");
            if (product.RequiresMixedBatch != batch.IsMixed || (!product.RequiresMixedBatch && product.MilkType.HasValue && product.MilkType != batch.MilkType))
                throw new OperationalOperationException("Product milk type or mixing policy does not match the selected stock batch.");
            if ((batch.MilkType == MilkType.Cow && !profile.SupportsCowMilk) || (batch.MilkType == MilkType.Buffalo && !profile.SupportsBuffaloMilk)
                || (batch.IsMixed && !profile.SupportsMixedMilk)) throw new OperationalOperationException("The assigned vehicle does not support this milk type.");
            if ((tank.CompatibilityPolicy == MilkTankCompatibilityPolicy.CowOnly && (batch.IsMixed || batch.MilkType != MilkType.Cow))
                || (tank.CompatibilityPolicy == MilkTankCompatibilityPolicy.BuffaloOnly && (batch.IsMixed || batch.MilkType != MilkType.Buffalo))
                || (batch.IsMixed && tank.CompatibilityPolicy != MilkTankCompatibilityPolicy.MixedAllowed))
                throw new OperationalOperationException("Tank compatibility does not allow the selected batch.");
            items.Add((line, orderItem, order, product, batch, tank));
        }
        if (items.Sum(x => x.Request.QuantityLitres) > profile.CapacityLitres) throw new OperationalOperationException("Dispatch quantity exceeds assigned vehicle capacity.");
        var row = new DistributionDispatch { TenantId = tenant, DispatchNumber = Normalize(request.DispatchNumber, 40, "Dispatch number").ToUpperInvariant(),
            CentreId = request.CentreId, DeliveryRouteId = request.RouteId, RouteAssignmentId = assignment.Id, DispatchDate = request.DispatchDate,
            ShiftType = request.ShiftType, IdempotencyKey = request.IdempotencyKey, CreatedBy = actor };
        if (await Db.DistributionDispatches.AnyAsync(x => x.TenantId == tenant && x.DispatchNumber == row.DispatchNumber, ct)) throw new OperationalOperationException("Dispatch number already exists.", isConflict: true);
        Db.DistributionDispatches.Add(row);
        foreach (var x in items) Db.DistributionDispatchItems.Add(new DistributionDispatchItem { TenantId = tenant, DistributionDispatchId = row.Id,
            CustomerOrderItemId = x.OrderItem.Id, ProductId = x.Product.Id, TankId = x.Tank.Id, BatchId = x.Batch.Id, QuantityLitres = x.Request.QuantityLitres });
        Db.DeliveryStatusHistories.Add(new DeliveryStatusHistory { TenantId = tenant, DistributionDispatchId = row.Id, Status = DeliveryStatus.Pending, ActorId = actor, Reason = "Dispatch draft created." });
        AddAudit(tenant, nameof(DistributionDispatch), row.Id, "DistributionDispatchDraftCreated", actor, row.DispatchNumber); await Db.SaveChangesAsync(ct); return await DispatchSummaryAsync(row, ct);
    }

    public async Task<DistributionDispatchSummary> SubmitDispatchAsync(Guid id, string expectedVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var dispatch = await Db.DistributionDispatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Dispatch not found.");
        CheckVersion(expectedVersion, dispatch.RowVersion); if (dispatch.Status != DistributionDispatchStatus.Draft) throw new OperationalOperationException("Only a draft dispatch can be submitted.", isConflict: true);
        await EnsureCentreScopeAsync(dispatch.CentreId, ct); await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct);
        var settings = await Db.TenantDistributionSettings.SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        var expiryHours = settings?.ReservationExpiryHours ?? 24; var expires = DateTimeOffset.UtcNow.AddHours(expiryHours);
        var items = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.DistributionDispatchId == id).ToListAsync(ct);
        foreach (var group in items.GroupBy(x => new { x.TankId, x.BatchId }))
        {
            var tank = await Db.MilkStorageTanks.SingleAsync(x => x.TenantId == tenant && x.Id == group.Key.TankId, ct);
            if (tank.IsUnderMaintenance || tank.IsQuarantineOnly) throw new OperationalOperationException("Tank became unavailable before reservation.");
            var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == group.Key.BatchId, ct);
            if (batch.QualityStatus is not (MilkBatchQualityStatus.Accepted or MilkBatchQualityStatus.UntestedAccepted)) throw new OperationalOperationException("Held or rejected milk cannot be reserved for dispatch.");
            var physical = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank && x.TankId == tank.Id && x.BatchId == batch.Id && !x.IsQuarantined)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            var reserved = await Db.DistributionStockReservations.Where(x => x.TenantId == tenant && x.TankId == tank.Id && x.BatchId == batch.Id
                && x.Status == StockReservationStatus.Active && x.ExpiresAtUtc > DateTimeOffset.UtcNow).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            var requested = group.Sum(x => x.QuantityLitres);
            if (physical - reserved < requested) throw new OperationalOperationException($"Only {Math.Max(0m, physical - reserved):0.000} L is available after active reservations.", isConflict: true);
            foreach (var line in group) Db.DistributionStockReservations.Add(new DistributionStockReservation { TenantId = tenant,
                DistributionDispatchId = dispatch.Id, DispatchItemId = line.Id, TankId = tank.Id, BatchId = batch.Id, QuantityLitres = line.QuantityLitres,
                ExpiresAtUtc = expires, CreatedBy = actor });
            tank.StockRevision++;
        }
        dispatch.Status = DistributionDispatchStatus.PendingApproval; dispatch.SubmittedBy = actor; dispatch.SubmittedAtUtc = DateTimeOffset.UtcNow;
        Db.DeliveryStatusHistories.Add(new DeliveryStatusHistory { TenantId = tenant, DistributionDispatchId = dispatch.Id, Status = DeliveryStatus.Pending, ActorId = actor, Reason = "Stock reserved; approval requested." });
        AddAudit(tenant, nameof(DistributionDispatch), dispatch.Id, "DispatchSubmitted", actor, $"Reservations expire {expires:O}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Tank stock changed during reservation. Reload availability and retry.", isConflict: true); }
        return await DispatchSummaryAsync(dispatch, ct);
    }

    public async Task<DistributionDispatchSummary> ApproveDispatchAsync(Guid id, string expectedVersion, string reason, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionApproveDispatch, ct);
        var dispatch = await Db.DistributionDispatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Dispatch not found.");
        CheckVersion(expectedVersion, dispatch.RowVersion); if (dispatch.Status != DistributionDispatchStatus.PendingApproval) throw new OperationalOperationException("Dispatch is not waiting for approval.");
        if (dispatch.CreatedBy == actor || dispatch.SubmittedBy == actor) throw new UnauthorizedAccessException("The dispatch maker cannot approve the same dispatch.");
        var reservations = await Db.DistributionStockReservations.Where(x => x.TenantId == tenant && x.DistributionDispatchId == id && x.Status == StockReservationStatus.Active).ToListAsync(ct);
        if (reservations.Count == 0 || reservations.Any(x => x.ExpiresAtUtc <= DateTimeOffset.UtcNow)) throw new OperationalOperationException("Stock reservations are missing or expired. Resubmit the dispatch.", isConflict: true);
        dispatch.Status = DistributionDispatchStatus.Approved; dispatch.ApprovedBy = actor; dispatch.ApprovedAtUtc = DateTimeOffset.UtcNow; dispatch.ApprovalReason = Normalize(reason, 500, "Approval reason");
        AddAudit(tenant, nameof(DistributionDispatch), dispatch.Id, "DispatchApproved", actor, dispatch.ApprovalReason); await Db.SaveChangesAsync(ct); return await DispatchSummaryAsync(dispatch, ct);
    }

    public async Task<DistributionDispatchSummary> PostDispatchAsync(Guid id, string expectedVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var dispatch = await Db.DistributionDispatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Dispatch not found.");
        if (dispatch.Status is DistributionDispatchStatus.Posted or DistributionDispatchStatus.InTransit or DistributionDispatchStatus.PartiallyDelivered or DistributionDispatchStatus.Delivered or DistributionDispatchStatus.Reconciled)
            return await DispatchSummaryAsync(dispatch, ct);
        CheckVersion(expectedVersion, dispatch.RowVersion); if (dispatch.Status != DistributionDispatchStatus.Approved) throw new OperationalOperationException("Only an approved dispatch can be posted.");
        var lines = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.DistributionDispatchId == id).ToListAsync(ct);
        var reservations = await Db.DistributionStockReservations.Where(x => x.TenantId == tenant && x.DistributionDispatchId == id && x.Status == StockReservationStatus.Active).ToListAsync(ct);
        if (reservations.Count != lines.Count || reservations.Any(x => x.ExpiresAtUtc <= DateTimeOffset.UtcNow)) throw new OperationalOperationException("Dispatch reservations are missing or expired.", isConflict: true);
        foreach (var item in lines)
        {
            var tank = await Db.MilkStorageTanks.SingleAsync(x => x.TenantId == tenant && x.Id == item.TankId, ct);
            if (tank.IsUnderMaintenance || tank.IsQuarantineOnly) throw new OperationalOperationException("A dispatch tank became unavailable.");
            var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == item.BatchId, ct);
            if (batch.QualityStatus is not (MilkBatchQualityStatus.Accepted or MilkBatchQualityStatus.UntestedAccepted)) throw new OperationalOperationException("Batch quality changed; dispatch is blocked.");
            var physical = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank && x.TankId == tank.Id && x.BatchId == batch.Id && !x.IsQuarantined)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            var otherReservations = await Db.DistributionStockReservations.Where(x => x.TenantId == tenant && x.TankId == tank.Id && x.BatchId == batch.Id
                && x.DistributionDispatchId != dispatch.Id && x.Status == StockReservationStatus.Active && x.ExpiresAtUtc > DateTimeOffset.UtcNow)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            if (physical - otherReservations < item.QuantityLitres) throw new OperationalOperationException("Physical usable milk no longer covers this reservation.", isConflict: true);
            var source = new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionDispatchOut, LocationType = MilkStockLocationType.Tank,
                CentreId = dispatch.CentreId, TankId = tank.Id, BatchId = batch.Id, QuantityOutLitres = item.QuantityLitres, SourceType = nameof(DistributionDispatch),
                SourceReferenceId = dispatch.Id, SourceLineId = item.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = dispatch.DispatchNumber };
            var transit = new MilkStockMovement { TenantId = tenant, MovementType = MilkStockMovementType.DistributionTransitIn, LocationType = MilkStockLocationType.InTransit,
                CentreId = dispatch.CentreId, BatchId = batch.Id, QuantityInLitres = item.QuantityLitres, SourceType = nameof(DistributionDispatch),
                SourceReferenceId = dispatch.Id, SourceLineId = item.Id, IdempotencyKey = Guid.NewGuid(), PostedBy = actor, AuditReference = dispatch.DispatchNumber };
            Db.MilkStockMovements.AddRange(source, transit); tank.StockRevision++;
            var reservation = reservations.Single(x => x.DispatchItemId == item.Id); reservation.Status = StockReservationStatus.Consumed; reservation.ReleasedAtUtc = DateTimeOffset.UtcNow; reservation.ReleasedBy = actor; reservation.ReleaseReason = "Consumed by dispatch posting.";
            var orderItem = await Db.CustomerOrderItems.SingleAsync(x => x.TenantId == tenant && x.Id == item.CustomerOrderItemId, ct);
            orderItem.DispatchedQuantityLitres += item.QuantityLitres;
        }
        var orderIds = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.DistributionDispatchId == id)
            .Join(Db.CustomerOrderItems, di => new { Id = di.CustomerOrderItemId, di.TenantId }, oi => new { Id = oi.Id, oi.TenantId }, (di, oi) => oi.CustomerOrderId).Distinct().ToListAsync(ct);
        foreach (var orderId in orderIds)
        {
            var order = await Db.CustomerOrders.SingleAsync(x => x.TenantId == tenant && x.Id == orderId, ct); var ci = await Db.CustomerOrderItems.Where(x => x.TenantId == tenant && x.CustomerOrderId == orderId).ToListAsync(ct);
            order.Status = ci.All(x => x.DispatchedQuantityLitres >= x.OrderedQuantityLitres) ? CustomerOrderStatus.Dispatched : CustomerOrderStatus.PartiallyDispatched;
            var customer = await CustomerAsync(tenant, order.CustomerId, ct); var (net, committed) = await ExposureComponentsAsync(tenant, customer.Id, ct);
            var creditOverride = await Db.CustomerCreditOverrides.SingleOrDefaultAsync(x => x.TenantId == tenant && x.CustomerOrderId == order.Id, ct);
            if (net + committed > customer.CreditLimit && (creditOverride is null || net + committed > creditOverride.RequestedExposureSnapshot))
                throw new OperationalOperationException("Customer credit exposure now exceeds the limit or the approved override snapshot. Obtain a new authorized override before posting dispatch.");
        }
        dispatch.Status = DistributionDispatchStatus.InTransit; dispatch.PostedBy = actor; dispatch.PostedAtUtc = DateTimeOffset.UtcNow;
        Db.DeliveryStatusHistories.Add(new DeliveryStatusHistory { TenantId = tenant, DistributionDispatchId = dispatch.Id, Status = DeliveryStatus.InTransit, ActorId = actor, Reason = "Stock posted into delivery transit." });
        AddAudit(tenant, nameof(DistributionDispatch), dispatch.Id, "DistributionDispatchPosted", actor, $"{dispatch.DispatchNumber}; {lines.Sum(x => x.QuantityLitres):0.000} L.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Stock changed during posting. Reload and retry.", isConflict: true); }
        return await DispatchSummaryAsync(dispatch, ct);
    }

    private async Task<DistributionDispatchSummary> DispatchSummaryAsync(DistributionDispatch row, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var route = await Db.DeliveryRoutes.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == row.DeliveryRouteId, ct);
        var quantity = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && x.DistributionDispatchId == row.Id).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        string? driverName = null; string? registration = null;
        if (row.RouteAssignmentId.HasValue)
        {
            var assignment = await Db.DeliveryRouteAssignments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == row.RouteAssignmentId, ct);
            if (assignment is not null)
            {
                driverName = await Db.Workers.Where(x => x.TenantId == tenant && x.Id == assignment.DriverWorkerId).Select(x => x.FullName).SingleOrDefaultAsync(ct);
                var vehicleId = await Db.DistributionVehicleProfiles.Where(x => x.TenantId == tenant && x.Id == assignment.VehicleProfileId).Select(x => (Guid?)x.ExpenseVehicleId).SingleOrDefaultAsync(ct);
                if (vehicleId.HasValue) registration = await Db.ExpenseVehicles.Where(x => x.TenantId == tenant && x.Id == vehicleId.Value).Select(x => x.RegistrationNumber).SingleOrDefaultAsync(ct);
            }
        }
        return new(row.Id, row.DispatchNumber, route.RouteName, row.DispatchDate, row.ShiftType, row.Status, quantity, driverName, registration);
    }

    private async Task<(decimal Usable, decimal Quarantined)> TankBalanceAsync(Guid tenant, Guid tankId, CancellationToken ct)
    {
        var rows = await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.LocationType == MilkStockLocationType.Tank && x.TankId == tankId)
            .GroupBy(x => x.IsQuarantined).Select(g => new { g.Key, Qty = g.Sum(x => x.QuantityInLitres - x.QuantityOutLitres) }).ToListAsync(ct);
        return (rows.Where(x => !x.Key).Sum(x => x.Qty), rows.Where(x => x.Key).Sum(x => x.Qty));
    }

    private async Task BumpTankAsync(MilkStorageTank tank, CancellationToken ct)
    {
        tank.StockRevision++;
        await Db.SaveChangesAsync(ct);
    }
}
