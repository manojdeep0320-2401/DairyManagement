using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ChillingOperationsService
{
    public async Task<MilkDispatchDetails> CreateDispatchAsync(CreateMilkDispatchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId(); var actor = RequireUserId();
        await EnsureCentreAccessAsync(tenant, request.CentreId, TenantMilkCollectionPermission.ChillingDispatch, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A non-empty idempotency key is required.");
        var duplicate = await Db.MilkDispatches.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (duplicate is not null) return await BuildDispatchDetailsAsync(duplicate, ct);
        var tank = await ActiveTankAsync(tenant, request.TankId, ct);
        if (tank.ChillingCentreId != request.CentreId) throw new OperationalOperationException("Select a tank in the dispatch centre.");
        if (string.IsNullOrWhiteSpace(request.DestinationType)) throw new OperationalOperationException("Destination type is required.");
        var dispatch = new MilkDispatch
        {
            TenantId = tenant, CentreId = request.CentreId, TankId = tank.Id,
            DispatchNumber = $"DSP-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..23].ToUpperInvariant(),
            DestinationType = RequiredText(request.DestinationType, 48, "Destination type"),
            DestinationReference = CleanOptional(request.DestinationReference), VehicleNumber = CleanOptional(request.VehicleNumber),
            DriverName = CleanOptional(request.DriverName), QuantityLitres = request.QuantityLitres, Status = MilkDispatchStatus.Draft,
            CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow, IdempotencyKey = request.IdempotencyKey,
            Remarks = CleanOptional(request.Remarks)
        };
        if (dispatch.QuantityLitres <= 0) throw new OperationalOperationException("Dispatch quantity must be positive.");
        Db.MilkDispatches.Add(dispatch); Touch(dispatch);
        AddAudit(tenant, "MilkDispatch", dispatch.Id, "DispatchDraftCreated", actor, $"{dispatch.DispatchNumber}; {dispatch.QuantityLitres} L to {dispatch.DestinationType}.");
        await Db.SaveChangesAsync(ct);
        return await BuildDispatchDetailsAsync(dispatch, ct);
    }

    public async Task<MilkDispatchDetails> PostDispatchAsync(Guid dispatchId, string expectedRowVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var before = await Db.MilkDispatches.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == dispatchId, ct)
            ?? throw new OperationalOperationException("Dispatch was not found.");
        await EnsureCentreAccessAsync(tenant, before.CentreId, TenantMilkCollectionPermission.ChillingDispatch, ct);
        if (before.Status == MilkDispatchStatus.Posted) return await BuildDispatchDetailsAsync(before, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var dispatch = await Db.MilkDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == dispatchId, ct);
        CheckVersion(expectedRowVersion, dispatch.RowVersion);
        if (dispatch.Status != MilkDispatchStatus.Draft) throw new OperationalOperationException("Only a draft dispatch can be posted.", isConflict: true);
        var tank = await ActiveTankAsync(tenant, dispatch.TankId, ct);
        if (tank.IsUnderMaintenance) throw new OperationalOperationException("A tank under maintenance cannot be dispatched.");
        var allocations = await GetAvailableBatchesAsync(tenant, tank.Id, dispatch.QuantityLitres, ct);
        if (allocations.Sum(x => x.Quantity) < dispatch.QuantityLitres) throw new OperationalOperationException("The tank does not have enough usable milk.");
        foreach (var allocation in allocations)
        {
            var line = new MilkDispatchLine { TenantId = tenant, DispatchId = dispatch.Id, BatchId = allocation.BatchId, QuantityLitres = allocation.Quantity };
            Db.MilkDispatchLines.Add(line);
            AddMovement(tenant, MilkStockMovementType.Dispatch, MilkStockLocationType.Tank, dispatch.CentreId,
                tank.Id, null, allocation.BatchId, false, 0, allocation.Quantity, "MilkDispatch", dispatch.Id,
                line.Id, actor, dispatch.DispatchNumber);
        }
        dispatch.Status = MilkDispatchStatus.Posted; dispatch.DispatchedAtUtc = DateTimeOffset.UtcNow; dispatch.DispatchedBy = actor;
        Touch(dispatch); BumpTank(tank, actor);
        AddAudit(tenant, "MilkDispatch", dispatch.Id, "MilkDispatchPosted", actor,
            $"{dispatch.DispatchNumber}; posted {dispatch.QuantityLitres} L; destination={dispatch.DestinationType}/{dispatch.DestinationReference}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Tank stock changed during dispatch. Refresh and retry.", isConflict: true); }
        return await BuildDispatchDetailsAsync(dispatch, ct);
    }

    public async Task<bool> CancelDispatchAsync(Guid dispatchId, string expectedRowVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var dispatch = await Db.MilkDispatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == dispatchId, ct);
        if (dispatch is null) return false;
        await EnsureCentreAccessAsync(tenant, dispatch.CentreId, TenantMilkCollectionPermission.ChillingDispatch, ct);
        CheckVersion(expectedRowVersion, dispatch.RowVersion);
        if (dispatch.Status == MilkDispatchStatus.Cancelled) return true;
        if (dispatch.Status != MilkDispatchStatus.Draft) throw new OperationalOperationException("A posted dispatch cannot be cancelled; use an approved compensating stock entry.");
        dispatch.Status = MilkDispatchStatus.Cancelled; Touch(dispatch);
        AddAudit(tenant, "MilkDispatch", dispatch.Id, "MilkDispatchCancelled", actor, "Cancelled before stock posting.");
        await Db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<MilkDispatchDetails>> SearchDispatchesAsync(Guid? centreId, DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        ValidateDateRange(from, to); page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkDispatches.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct); query = query.Where(x => x.CentreId == centreId); }
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(x.CentreId));
        var zone = await GetTenantTimeZoneAsync(tenant, ct);
        var start = from.HasValue ? ToUtc(from.Value, zone) : (DateTimeOffset?)null; var end = to.HasValue ? ToUtc(to.Value.AddDays(1), zone) : (DateTimeOffset?)null;
        if (start.HasValue) query = query.Where(x => x.CreatedAtUtc >= start.Value);
        if (end.HasValue) query = query.Where(x => x.CreatedAtUtc < end.Value);
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<MilkDispatchDetails>(rows.Count); foreach (var row in rows) result.Add(await BuildDispatchDetailsAsync(row, ct)); return result;
    }

    public async Task<MilkStockAdjustmentDetails> RequestLossOrAdjustmentAsync(CreateMilkStockAdjustmentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("A non-empty idempotency key is required.");
        if (request.Type is not (MilkStockAdjustmentType.Wastage or MilkStockAdjustmentType.CountReconciliation))
            throw new OperationalOperationException("Choose Wastage or CountReconciliation. Transfer shortages use transfer discrepancy approval.");
        var permission = request.Type == MilkStockAdjustmentType.Wastage
            ? TenantMilkCollectionPermission.ChillingLossRequest : TenantMilkCollectionPermission.ChillingReconcile;
        await EnsureCentreAccessAsync(tenant, request.CentreId, permission, ct);
        if (request.Type == MilkStockAdjustmentType.Wastage && !request.LossType.HasValue)
            throw new OperationalOperationException("Choose a wastage reason category.");
        if (request.Type == MilkStockAdjustmentType.CountReconciliation && !request.CountedQuantityLitres.HasValue)
            throw new OperationalOperationException("Enter the physically counted tank quantity.");
        var duplicate = await Db.MilkStockAdjustments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (duplicate is not null) return await BuildAdjustmentDetailsAsync(duplicate, ct);
        var tank = await ActiveTankAsync(tenant, request.TankId, ct);
        if (tank.ChillingCentreId != request.CentreId) throw new OperationalOperationException("Select a tank in the requested centre.");
        if (tank.IsUnderMaintenance) throw new OperationalOperationException("Stock adjustments are not allowed while the tank is under maintenance.");
        var balance = await GetTankBalanceAsync(tenant, tank.Id, ct);
        var expected = balance.Total;
        var quantity = request.Type == MilkStockAdjustmentType.CountReconciliation
            ? Math.Abs(request.CountedQuantityLitres!.Value - expected) : request.QuantityLitres;
        if (quantity <= 0) throw new OperationalOperationException("Count matches the ledger; no adjustment is needed.");
        if (request.Type == MilkStockAdjustmentType.Wastage && request.QuantityLitres <= 0)
            throw new OperationalOperationException("Wastage quantity must be positive.");
        if (request.BatchId.HasValue && !await Db.MilkBatches.AnyAsync(x => x.TenantId == tenant && x.Id == request.BatchId.Value
            && x.CentreId == request.CentreId && x.MilkType == request.MilkType, ct))
            throw new OperationalOperationException("The selected batch does not match this centre and milk type.");
        if (request.Type == MilkStockAdjustmentType.Wastage && quantity > expected)
            throw new OperationalOperationException("Wastage cannot exceed current tank stock.");
        if (request.Type == MilkStockAdjustmentType.CountReconciliation && request.CountedQuantityLitres > tank.CapacityLitres)
            throw new OperationalOperationException("Counted stock cannot exceed tank capacity.");
        var adjustment = new MilkStockAdjustment
        {
            TenantId = tenant, Type = request.Type, LossType = request.LossType, CentreId = request.CentreId,
            TankId = tank.Id, BatchId = request.BatchId, MilkType = request.MilkType, ExpectedQuantityLitres = expected,
            CountedQuantityLitres = request.CountedQuantityLitres, QuantityLitres = quantity,
            Reason = RequiredText(request.Reason, 500, "Reason"), Status = ApprovalStatus.PendingApproval,
            RequestedBy = actor, RequestedAtUtc = DateTimeOffset.UtcNow, IdempotencyKey = request.IdempotencyKey
        };
        Touch(adjustment); Db.MilkStockAdjustments.Add(adjustment);
        AddAudit(tenant, "MilkStockAdjustment", adjustment.Id, request.Type == MilkStockAdjustmentType.Wastage ? "WastageRequested" : "StockReconciliationRequested",
            actor, $"Tank {tank.TankCode}; before={expected}; counted={request.CountedQuantityLitres}; delta={quantity}; reason={adjustment.Reason}.");
        await Db.SaveChangesAsync(ct); return await BuildAdjustmentDetailsAsync(adjustment, ct);
    }

    public async Task<MilkStockAdjustmentDetails> ReviewLossOrAdjustmentAsync(Guid adjustmentId,
        ReviewMilkStockAdjustmentRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var adjustment = await Db.MilkStockAdjustments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == adjustmentId, ct)
            ?? throw new OperationalOperationException("Stock adjustment was not found.");
        var permission = adjustment.Type == MilkStockAdjustmentType.Wastage
            ? TenantMilkCollectionPermission.ChillingLossApprove : TenantMilkCollectionPermission.ChillingReconcile;
        await EnsureCentreAccessAsync(tenant, adjustment.CentreId, permission, ct);
        CheckVersion(request.ExpectedRowVersion, adjustment.RowVersion);
        if (adjustment.Status != ApprovalStatus.PendingApproval) throw new OperationalOperationException("This stock adjustment has already been reviewed.", isConflict: true);
        if (!request.Approve)
        {
            adjustment.Status = ApprovalStatus.Rejected; adjustment.ApprovedBy = actor; adjustment.ApprovedAtUtc = DateTimeOffset.UtcNow;
            adjustment.ReviewReason = RequiredText(request.Reason, 500, "Review reason"); Touch(adjustment);
            AddAudit(tenant, "MilkStockAdjustment", adjustment.Id, "StockAdjustmentRejected", actor, adjustment.ReviewReason);
            await Db.SaveChangesAsync(ct); return await BuildAdjustmentDetailsAsync(adjustment, ct);
        }
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var tank = await ActiveTankAsync(tenant, adjustment.TankId!.Value, ct);
        if (tank.IsUnderMaintenance) throw new OperationalOperationException("A tank under maintenance cannot be adjusted.");
        var current = await GetTankBalanceAsync(tenant, tank.Id, ct);
        if (current.Total != adjustment.ExpectedQuantityLitres)
            throw new OperationalOperationException("Tank stock changed after the count/request. Reconcile again against the current ledger.", isConflict: true);
        if (adjustment.Type == MilkStockAdjustmentType.Wastage || adjustment.CountedQuantityLitres < adjustment.ExpectedQuantityLitres)
        {
            var qty = adjustment.Type == MilkStockAdjustmentType.Wastage ? adjustment.QuantityLitres : adjustment.ExpectedQuantityLitres - adjustment.CountedQuantityLitres!.Value;
            var allocations = await GetAvailableBatchBalancesAsync(tenant, tank.Id, qty, adjustment.BatchId, includeQuarantine: true, ct);
            if (allocations.Sum(x => x.Quantity) < qty) throw new OperationalOperationException("There is not enough stock to approve this loss.");
            foreach (var allocation in allocations)
                AddMovement(tenant, adjustment.Type == MilkStockAdjustmentType.Wastage ? MilkStockMovementType.Wastage : MilkStockMovementType.Adjustment,
                    MilkStockLocationType.Tank, adjustment.CentreId, tank.Id, null, allocation.BatchId, allocation.IsQuarantined,
                    0, allocation.Quantity, "MilkStockAdjustment", adjustment.Id, Guid.NewGuid(), actor, adjustment.Reason);
        }
        else
        {
            var qty = adjustment.CountedQuantityLitres!.Value - adjustment.ExpectedQuantityLitres;
            if (current.Total + qty > tank.CapacityLitres) throw new OperationalOperationException("This adjustment would exceed tank capacity.");
            var batch = new MilkBatch
            {
                TenantId = tenant, CentreId = adjustment.CentreId, MilkType = adjustment.MilkType,
                QualityStatus = MilkBatchQualityStatus.Accepted, OriginalQuantityLitres = qty,
                BatchNumber = CreateBatchNumber(adjustment.Id, 0), CreatedBy = actor
            };
            Db.MilkBatches.Add(batch);
            Db.MilkBatchSources.Add(new MilkBatchSource
            {
                TenantId = tenant, BatchId = batch.Id, SourceType = "StockAdjustment", SourceReferenceId = adjustment.Id,
                OriginalQuantityLitres = qty
            });
            AddMovement(tenant, MilkStockMovementType.Adjustment, MilkStockLocationType.Tank, adjustment.CentreId, tank.Id,
                null, batch.Id, false, qty, 0, "MilkStockAdjustment", adjustment.Id, Guid.NewGuid(), actor, adjustment.Reason);
        }
        adjustment.Status = ApprovalStatus.Approved; adjustment.ApprovedBy = actor; adjustment.ApprovedAtUtc = DateTimeOffset.UtcNow;
        adjustment.ReviewReason = RequiredText(request.Reason, 500, "Approval reason"); Touch(adjustment); BumpTank(tank, actor);
        var after = await GetTankBalanceAsync(tenant, tank.Id, ct);
        AddAudit(tenant, "MilkStockAdjustment", adjustment.Id,
            adjustment.Type == MilkStockAdjustmentType.Wastage ? "WastageApprovedAndPosted" : "StockAdjustmentApprovedAndPosted",
            actor, $"before={current.Total}; after={after.Total}; reason={request.Reason.Trim()}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Stock changed during approval. Reconcile again.", isConflict: true); }
        return await BuildAdjustmentDetailsAsync(adjustment, ct);
    }

    public async Task<IReadOnlyList<MilkStockAdjustmentDetails>> SearchAdjustmentsAsync(Guid? centreId, ApprovalStatus? status,
        int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkStockAdjustments.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct); query = query.Where(x => x.CentreId == centreId); }
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(x.CentreId));
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var rows = await query.OrderByDescending(x => x.RequestedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<MilkStockAdjustmentDetails>(rows.Count); foreach (var row in rows) result.Add(await BuildAdjustmentDetailsAsync(row, ct)); return result;
    }

    public async Task<TankMaintenanceDetails> StartMaintenanceAsync(Guid tankId, StartTankMaintenanceRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var tank = await TankWithPermissionAsync(tenant, tankId, TenantMilkCollectionPermission.ChillingMaintenanceManage, ct);
        if (tank.IsUnderMaintenance) throw new OperationalOperationException("This tank is already under maintenance.");
        var balance = await GetTankBalanceAsync(tenant, tank.Id, ct);
        if (balance.Total != 0) throw new OperationalOperationException("Empty the tank before starting cleaning or maintenance.");
        var started = request.StartedAtUtc == default ? DateTimeOffset.UtcNow : request.StartedAtUtc.ToUniversalTime();
        if (started > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Maintenance start cannot be in the future.");
        var record = new TankMaintenanceRecord
        {
            TenantId = tenant, TankId = tank.Id, Status = TankMaintenanceStatus.InProgress,
            RequiredReason = RequiredText(request.Reason, 500, "Maintenance reason"), StartedAtUtc = started,
            StartedBy = actor, NextScheduledCleaningDate = request.NextScheduledCleaningDate
        };
        Touch(record); Db.TankMaintenanceRecords.Add(record);
        Db.TankCleaningRecords.Add(new TankCleaningRecord
        {
            TenantId = tenant, TankId = tank.Id, MaintenanceRecordId = record.Id, CleaningType = request.CleaningType,
            StartedAtUtc = started, OperatorUserId = actor, Remarks = CleanOptional(request.Remarks),
            NextScheduledCleaningDate = request.NextScheduledCleaningDate
        });
        tank.IsUnderMaintenance = true; BumpTank(tank, actor);
        AddAudit(tenant, "TankMaintenanceRecord", record.Id, "TankMaintenanceStarted", actor,
            $"Tank={tank.TankCode}; type={request.CleaningType}; reason={record.RequiredReason}.");
        await Db.SaveChangesAsync(ct); return await BuildMaintenanceDetailsAsync(record, request.CleaningType, request.Remarks, ct);
    }

    public async Task<TankMaintenanceDetails> CompleteMaintenanceAsync(Guid maintenanceId, CompleteTankMaintenanceRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var record = await Db.TankMaintenanceRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == maintenanceId, ct)
            ?? throw new OperationalOperationException("Maintenance record was not found.");
        await EnsureCentreAccessForTankAsync(tenant, record.TankId, TenantMilkCollectionPermission.ChillingMaintenanceManage, ct);
        CheckVersion(request.ExpectedRowVersion, record.RowVersion);
        if (record.Status != TankMaintenanceStatus.InProgress) throw new OperationalOperationException("Only active maintenance can be completed.", isConflict: true);
        var ended = request.EndedAtUtc.ToUniversalTime();
        if (ended < record.StartedAtUtc || ended > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Completion must be after maintenance start and cannot be in the future.");
        var tank = await Db.MilkStorageTanks.SingleAsync(x => x.TenantId == tenant && x.Id == record.TankId, ct);
        var cleaning = await Db.TankCleaningRecords.SingleOrDefaultAsync(x => x.TenantId == tenant && x.MaintenanceRecordId == record.Id, ct);
        record.Status = TankMaintenanceStatus.Completed; record.CompletedAtUtc = ended; record.CompletedBy = actor;
        record.NextScheduledCleaningDate = request.NextScheduledCleaningDate; Touch(record);
        if (cleaning is not null) { cleaning.EndedAtUtc = ended; cleaning.NextScheduledCleaningDate = request.NextScheduledCleaningDate; cleaning.Remarks = CleanOptional(request.Remarks) ?? cleaning.Remarks; }
        tank.IsUnderMaintenance = false; BumpTank(tank, actor);
        AddAudit(tenant, "TankMaintenanceRecord", record.Id, "TankMaintenanceCompleted", actor,
            $"Tank={tank.TankCode}; completed={ended:O}; next={request.NextScheduledCleaningDate}.");
        await Db.SaveChangesAsync(ct); return await BuildMaintenanceDetailsAsync(record, cleaning?.CleaningType ?? TankCleaningType.Other, cleaning?.Remarks, ct);
    }

    public async Task<TankMaintenanceDetails> ReopenMaintenanceAsync(Guid maintenanceId, ReopenTankMaintenanceRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var previous = await Db.TankMaintenanceRecords.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == maintenanceId, ct)
            ?? throw new OperationalOperationException("Maintenance record was not found.");
        await EnsureCentreAccessForTankAsync(tenant, previous.TankId, TenantMilkCollectionPermission.ChillingMaintenanceManage, ct);
        if (previous.Status != TankMaintenanceStatus.Completed) throw new OperationalOperationException("Only completed maintenance can be reopened.");
        var tank = await Db.MilkStorageTanks.SingleAsync(x => x.TenantId == tenant && x.Id == previous.TankId, ct);
        if (tank.IsUnderMaintenance) throw new OperationalOperationException("This tank already has an open maintenance lock.", isConflict: true);
        var balance = await GetTankBalanceAsync(tenant, tank.Id, ct);
        if (balance.Total != 0) throw new OperationalOperationException("A completed tank can be reopened for maintenance only when it is empty.");
        var started = request.StartedAtUtc == default ? DateTimeOffset.UtcNow : request.StartedAtUtc.ToUniversalTime();
        if (started > DateTimeOffset.UtcNow.AddMinutes(5)) throw new OperationalOperationException("Maintenance start cannot be in the future.");
        var reopened = new TankMaintenanceRecord
        {
            TenantId = tenant, TankId = tank.Id, Status = TankMaintenanceStatus.Reopened,
            RequiredReason = RequiredText(request.Reason, 500, "Reopening reason"), StartedAtUtc = started,
            StartedBy = actor, NextScheduledCleaningDate = request.NextScheduledCleaningDate
        };
        Touch(reopened); Db.TankMaintenanceRecords.Add(reopened);
        Db.TankCleaningRecords.Add(new TankCleaningRecord
        {
            TenantId = tenant, TankId = tank.Id, MaintenanceRecordId = reopened.Id, CleaningType = request.CleaningType,
            StartedAtUtc = started, OperatorUserId = actor, Remarks = CleanOptional(request.Remarks),
            NextScheduledCleaningDate = request.NextScheduledCleaningDate
        });
        tank.IsUnderMaintenance = true; BumpTank(tank, actor);
        AddAudit(tenant, "TankMaintenanceRecord", reopened.Id, "TankMaintenanceReopened", actor,
            $"Reopened after maintenance record {previous.Id}; reason={reopened.RequiredReason}.");
        await Db.SaveChangesAsync(ct);
        return await BuildMaintenanceDetailsAsync(reopened, request.CleaningType, request.Remarks, ct);
    }

    public async Task<IReadOnlyList<TankMaintenanceDetails>> SearchMaintenanceAsync(Guid? centreId, bool? openOnly,
        int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.TankMaintenanceRecords.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct); query = query.Where(x => Db.MilkStorageTanks.Any(t => t.TenantId == tenant && t.Id == x.TankId && t.ChillingCentreId == centreId)); }
        else if (!TenantContext.IsOwner) query = query.Where(x => AccessibleCentreIds(tenant).Contains(Db.MilkStorageTanks.Where(t => t.TenantId == tenant && t.Id == x.TankId).Select(t => t.ChillingCentreId).FirstOrDefault()));
        if (openOnly.HasValue) query = query.Where(x => (x.Status == TankMaintenanceStatus.InProgress || x.Status == TankMaintenanceStatus.Reopened) == openOnly.Value);
        var rows = await query.OrderByDescending(x => x.StartedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<TankMaintenanceDetails>(rows.Count);
        foreach (var row in rows)
        {
            var cleaning = await Db.TankCleaningRecords.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.MaintenanceRecordId == row.Id, ct);
            result.Add(await BuildMaintenanceDetailsAsync(row, cleaning?.CleaningType ?? TankCleaningType.Other, cleaning?.Remarks, ct));
        }
        return result;
    }
}
