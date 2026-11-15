using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ChillingOperationsService
{
    public async Task<MilkTransferDetails> RequestTransferAsync(CreateMilkTransferRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.QuantityLitres <= 0)
            throw new OperationalOperationException("A non-empty idempotency key and a positive quantity are required.");
        await EnsureCentreAccessAsync(tenant, request.SourceCentreId, TenantMilkCollectionPermission.ChillingTransferCreate, ct);
        await EnsureCentreAccessAsync(tenant, request.DestinationCentreId, TenantMilkCollectionPermission.ChillingView, ct);
        var source = await ActiveTankAsync(tenant, request.SourceTankId, ct);
        var destination = await ActiveTankAsync(tenant, request.DestinationTankId, ct);
        if (source.ChillingCentreId != request.SourceCentreId || destination.ChillingCentreId != request.DestinationCentreId
            || source.Id == destination.Id) throw new OperationalOperationException("Select different active source and destination tanks in the chosen centres.");
        if (source.IsUnderMaintenance || destination.IsUnderMaintenance) throw new OperationalOperationException("Transfers cannot use tanks under maintenance.");
        var duplicate = await Db.MilkTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (duplicate is not null) return await BuildTransferDetailsAsync(duplicate, ct);
        var transfer = new MilkTransfer
        {
            TenantId = tenant, TransferNumber = $"TR-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..23].ToUpperInvariant(),
            Type = request.SourceCentreId == request.DestinationCentreId ? MilkTransferType.TankToTank : MilkTransferType.CentreToCentre,
            Status = MilkTransferStatus.PendingApproval, SourceCentreId = request.SourceCentreId, SourceTankId = source.Id,
            DestinationCentreId = request.DestinationCentreId, DestinationTankId = destination.Id,
            RequestedQuantityLitres = request.QuantityLitres, RequestedBy = actor, RequestedAtUtc = DateTimeOffset.UtcNow,
            IdempotencyKey = request.IdempotencyKey, Remarks = CleanOptional(request.Remarks)
        };
        Touch(transfer); Db.MilkTransfers.Add(transfer);
        AddAudit(tenant, "MilkTransfer", transfer.Id, "TransferRequested", actor,
            $"{transfer.TransferNumber}; type={transfer.Type}; requested={request.QuantityLitres} L; {source.TankCode} -> {destination.TankCode}.");
        await Db.SaveChangesAsync(ct);
        return await BuildTransferDetailsAsync(transfer, ct);
    }

    public async Task<MilkTransferDetails> ReviewTransferAsync(Guid transferId, ReviewMilkTransferRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var transfer = await Db.MilkTransfers.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == transferId, ct)
            ?? throw new OperationalOperationException("Transfer was not found.");
        await EnsureCentreAccessAsync(tenant, transfer.SourceCentreId, TenantMilkCollectionPermission.ChillingTransferApprove, ct);
        CheckVersion(request.ExpectedRowVersion, transfer.RowVersion);
        if (transfer.Status != MilkTransferStatus.PendingApproval)
            throw new OperationalOperationException("Only a transfer awaiting approval can be reviewed.", isConflict: true);
        if (request.Approve)
        {
            var source = await ActiveTankAsync(tenant, transfer.SourceTankId, ct);
            var destination = await ActiveTankAsync(tenant, transfer.DestinationTankId, ct);
            if (source.IsUnderMaintenance || destination.IsUnderMaintenance)
                throw new OperationalOperationException("A transfer cannot be approved while either tank is under maintenance.");
            transfer.Status = MilkTransferStatus.Approved; transfer.ApprovedBy = actor; transfer.ApprovedAtUtc = DateTimeOffset.UtcNow;
            transfer.ApprovalReason = RequiredText(request.Reason, 500, "Approval reason");
        }
        else
        {
            transfer.Status = MilkTransferStatus.Cancelled; transfer.ApprovedBy = actor; transfer.ApprovedAtUtc = DateTimeOffset.UtcNow;
            transfer.ApprovalReason = RequiredText(request.Reason, 500, "Rejection reason");
        }
        Touch(transfer); AddAudit(tenant, "MilkTransfer", transfer.Id, request.Approve ? "TransferApproved" : "TransferRejected", actor,
            request.Reason.Trim());
        await Db.SaveChangesAsync(ct);
        return await BuildTransferDetailsAsync(transfer, ct);
    }

    public async Task<MilkTransferDetails> DispatchTransferAsync(Guid transferId, string expectedRowVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var existing = await Db.MilkTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == transferId, ct)
            ?? throw new OperationalOperationException("Transfer was not found.");
        await EnsureCentreAccessAsync(tenant, existing.SourceCentreId, TenantMilkCollectionPermission.ChillingTransferDispatch, ct);
        if (existing.Status is MilkTransferStatus.Dispatched or MilkTransferStatus.InTransit or MilkTransferStatus.PartiallyReceived
            or MilkTransferStatus.Received or MilkTransferStatus.DiscrepancyPending) return await BuildTransferDetailsAsync(existing, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var transfer = await Db.MilkTransfers.SingleAsync(x => x.TenantId == tenant && x.Id == transferId, ct);
        CheckVersion(expectedRowVersion, transfer.RowVersion);
        if (transfer.Status != MilkTransferStatus.Approved) throw new OperationalOperationException("Only an approved transfer can be dispatched.");
        var source = await ActiveTankAsync(tenant, transfer.SourceTankId, ct);
        var destination = await ActiveTankAsync(tenant, transfer.DestinationTankId, ct);
        if (source.IsUnderMaintenance || destination.IsUnderMaintenance) throw new OperationalOperationException("A tank under maintenance cannot be used for a transfer.");
        var allocations = await GetAvailableBatchesAsync(tenant, source.Id, transfer.RequestedQuantityLitres, ct);
        var sourceBalance = await GetTankBalanceAsync(tenant, source.Id, ct);
        if (allocations.Sum(x => x.Quantity) < transfer.RequestedQuantityLitres)
            throw new OperationalOperationException("The source tank does not have enough usable milk.");
        foreach (var line in allocations)
        {
            var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == line.BatchId, ct);
            EnsureBatchCompatibility(destination, batch);
            var transferLine = new MilkTransferLine
            {
                TenantId = tenant, TransferId = transfer.Id, BatchId = batch.Id, DispatchedQuantityLitres = line.Quantity,
                ReceivedQuantityLitres = transfer.Type == MilkTransferType.TankToTank ? line.Quantity : 0m
            };
            Db.MilkTransferLines.Add(transferLine);
            var outType = transfer.Type == MilkTransferType.TankToTank ? MilkStockMovementType.InternalTransferOut : MilkStockMovementType.InterCentreDispatch;
            AddMovement(tenant, outType, MilkStockLocationType.Tank, source.ChillingCentreId, source.Id, null, batch.Id,
                false, 0, line.Quantity, "MilkTransfer", transfer.Id, Guid.NewGuid(), actor, transfer.TransferNumber);
            if (transfer.Type == MilkTransferType.TankToTank)
                AddMovement(tenant, MilkStockMovementType.InternalTransferIn, MilkStockLocationType.Tank,
                    destination.ChillingCentreId, destination.Id, null, batch.Id, false, line.Quantity, 0,
                    "MilkTransfer", transfer.Id, Guid.NewGuid(), actor, transfer.TransferNumber);
            else
                AddMovement(tenant, MilkStockMovementType.InterCentreDispatch, MilkStockLocationType.InTransit,
                    source.ChillingCentreId, null, transfer.Id, batch.Id, false, line.Quantity, 0,
                    "MilkTransfer", transfer.Id, Guid.NewGuid(), actor, transfer.TransferNumber);
        }
        var destinationBalance = await GetTankBalanceAsync(tenant, destination.Id, ct);
        if (transfer.Type == MilkTransferType.TankToTank && destinationBalance.Total + transfer.RequestedQuantityLitres > destination.CapacityLitres)
            throw new OperationalOperationException("The destination tank does not have enough free capacity.");
        transfer.DispatchedQuantityLitres = transfer.RequestedQuantityLitres;
        transfer.DispatchedAtUtc = DateTimeOffset.UtcNow; transfer.DispatchedBy = actor;
        if (transfer.Type == MilkTransferType.TankToTank)
        {
            transfer.ReceivedQuantityLitres = transfer.RequestedQuantityLitres;
            transfer.Status = MilkTransferStatus.Received; transfer.ReceivedAtUtc = DateTimeOffset.UtcNow; transfer.ReceivedBy = actor;
            BumpTank(destination, actor);
        }
        else transfer.Status = MilkTransferStatus.InTransit;
        BumpTank(source, actor); Touch(transfer);
        AddAudit(tenant, "MilkTransfer", transfer.Id, "TransferDispatched", actor,
            $"{transfer.TransferNumber}; dispatched {transfer.DispatchedQuantityLitres} L; type={transfer.Type}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Stock changed while dispatching. Refresh balances and retry.", isConflict: true); }
        return await BuildTransferDetailsAsync(transfer, ct);
    }

    public async Task<MilkTransferDetails> ReceiveTransferAsync(Guid transferId, ReceiveMilkTransferRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var transferBefore = await Db.MilkTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == transferId, ct)
            ?? throw new OperationalOperationException("Transfer was not found.");
        if (transferBefore.Type != MilkTransferType.CentreToCentre) throw new OperationalOperationException("Tank-to-tank transfers are received atomically at dispatch.");
        await EnsureCentreAccessAsync(tenant, transferBefore.DestinationCentreId, TenantMilkCollectionPermission.ChillingTransferReceive, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var transfer = await Db.MilkTransfers.SingleAsync(x => x.TenantId == tenant && x.Id == transferId, ct);
        CheckVersion(request.ExpectedRowVersion, transfer.RowVersion);
        if (transfer.Status is not (MilkTransferStatus.InTransit or MilkTransferStatus.PartiallyReceived))
            throw new OperationalOperationException("This transfer is not awaiting a receipt.", isConflict: true);
        var destination = await ActiveTankAsync(tenant, transfer.DestinationTankId, ct);
        if (destination.IsUnderMaintenance) throw new OperationalOperationException("A tank under maintenance cannot receive milk.");
        var inTransit = await GetInTransitBalanceAsync(tenant, transfer.Id, ct);
        if (request.ReceivedQuantityLitres <= 0 || request.ReceivedQuantityLitres > inTransit)
            throw new OperationalOperationException("Received quantity must be positive and cannot exceed the remaining in-transit quantity.");
        var tankBalance = await GetTankBalanceAsync(tenant, destination.Id, ct);
        if (tankBalance.Total + request.ReceivedQuantityLitres > destination.CapacityLitres)
            throw new OperationalOperationException("The destination tank does not have enough free capacity.");
        var lines = await Db.MilkTransferLines.Where(x => x.TenantId == tenant && x.TransferId == transfer.Id)
            .OrderBy(x => x.Id).ToListAsync(ct);
        var remainingToApply = request.ReceivedQuantityLitres;
        foreach (var line in lines)
        {
            var available = line.DispatchedQuantityLitres - line.ReceivedQuantityLitres - line.ReconciledLossQuantityLitres;
            var qty = Math.Min(available, remainingToApply);
            if (qty <= 0) continue;
            var batch = await Db.MilkBatches.SingleAsync(x => x.TenantId == tenant && x.Id == line.BatchId, ct);
            EnsureBatchCompatibility(destination, batch);
            AddMovement(tenant, MilkStockMovementType.InterCentreReceipt, MilkStockLocationType.InTransit,
                transfer.SourceCentreId, null, transfer.Id, batch.Id, false, 0, qty, "TransferReceipt", transfer.Id,
                Guid.NewGuid(), actor, transfer.TransferNumber);
            AddMovement(tenant, MilkStockMovementType.InterCentreReceipt, MilkStockLocationType.Tank,
                transfer.DestinationCentreId, destination.Id, null, batch.Id, false, qty, 0, "TransferReceipt", transfer.Id,
                Guid.NewGuid(), actor, transfer.TransferNumber);
            line.ReceivedQuantityLitres += qty; remainingToApply -= qty;
            if (remainingToApply <= 0) break;
        }
        if (remainingToApply > 0) throw new OperationalOperationException("Transfer batch lines do not reconcile with in-transit ledger balance.", isConflict: true);
        transfer.ReceivedQuantityLitres += request.ReceivedQuantityLitres; transfer.ReceivedAtUtc = DateTimeOffset.UtcNow; transfer.ReceivedBy = actor;
        var remaining = inTransit - request.ReceivedQuantityLitres;
        if (request.IsFinalReceipt && remaining > 0)
        {
            transfer.Status = MilkTransferStatus.DiscrepancyPending; transfer.DiscrepancyQuantityLitres = remaining;
            transfer.DiscrepancyReason = RequiredText(request.DiscrepancyReason, 500, "Transport discrepancy reason");
        }
        else transfer.Status = remaining <= 0 ? MilkTransferStatus.Received : MilkTransferStatus.PartiallyReceived;
        BumpTank(destination, actor); Touch(transfer);
        AddAudit(tenant, "MilkTransfer", transfer.Id, "TransferReceiptRecorded", actor,
            $"{transfer.TransferNumber}; received {request.ReceivedQuantityLitres} L; remaining in transit {remaining} L; final={request.IsFinalReceipt}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Transfer or tank stock changed during receipt. Refresh and retry.", isConflict: true); }
        return await BuildTransferDetailsAsync(transfer, ct);
    }

    public async Task<MilkTransferDetails> ResolveTransferDiscrepancyAsync(Guid transferId,
        ResolveTransferDiscrepancyRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        var before = await Db.MilkTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == transferId, ct)
            ?? throw new OperationalOperationException("Transfer was not found.");
        await EnsureCentreAccessAsync(tenant, before.SourceCentreId, TenantMilkCollectionPermission.ChillingTransferApprove, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var transfer = await Db.MilkTransfers.SingleAsync(x => x.TenantId == tenant && x.Id == transferId, ct);
        CheckVersion(request.ExpectedRowVersion, transfer.RowVersion);
        if (transfer.Status != MilkTransferStatus.DiscrepancyPending)
            throw new OperationalOperationException("This transfer has no pending discrepancy.", isConflict: true);
        if (!request.ApproveShortage)
        {
            transfer.Status = MilkTransferStatus.InTransit; transfer.DiscrepancyQuantityLitres = 0;
            transfer.DiscrepancyReason = "Review rejected: " + RequiredText(request.Reason, 500, "Review reason");
            transfer.DiscrepancyResolvedAtUtc = DateTimeOffset.UtcNow; transfer.DiscrepancyResolvedBy = actor;
            Touch(transfer); AddAudit(tenant, "MilkTransfer", transfer.Id, "TransferDiscrepancyRejected", actor, request.Reason.Trim());
            await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return await BuildTransferDetailsAsync(transfer, ct);
        }
        var lines = await Db.MilkTransferLines.Where(x => x.TenantId == tenant && x.TransferId == transfer.Id).ToListAsync(ct);
        foreach (var line in lines)
        {
            var qty = line.DispatchedQuantityLitres - line.ReceivedQuantityLitres - line.ReconciledLossQuantityLitres;
            if (qty <= 0) continue;
            AddMovement(tenant, MilkStockMovementType.Adjustment, MilkStockLocationType.InTransit, transfer.SourceCentreId,
                null, transfer.Id, line.BatchId, false, 0, qty, "TransferDiscrepancy", transfer.Id, Guid.NewGuid(), actor,
                $"Approved transport shortage: {request.Reason.Trim()}");
            line.ReconciledLossQuantityLitres += qty;
        }
        transfer.Status = MilkTransferStatus.Received; transfer.DiscrepancyResolvedAtUtc = DateTimeOffset.UtcNow;
        transfer.DiscrepancyResolvedBy = actor; transfer.ApprovalReason = RequiredText(request.Reason, 500, "Approval reason");
        Touch(transfer); AddAudit(tenant, "MilkTransfer", transfer.Id, "TransferDiscrepancyApproved", actor,
            $"Shortage {transfer.DiscrepancyQuantityLitres} L approved as operational transport loss. {request.Reason.Trim()}");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return await BuildTransferDetailsAsync(transfer, ct);
    }

    public async Task<IReadOnlyList<MilkTransferDetails>> SearchTransfersAsync(Guid? centreId, MilkTransferStatus? status,
        int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkTransfers.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue)
        {
            await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct);
            query = query.Where(x => x.SourceCentreId == centreId || x.DestinationCentreId == centreId);
        }
        else if (!TenantContext.IsOwner)
        {
            var accessible = AccessibleCentreIds(tenant);
            query = query.Where(x => accessible.Contains(x.SourceCentreId) || accessible.Contains(x.DestinationCentreId));
        }
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var rows = await query.OrderByDescending(x => x.RequestedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<MilkTransferDetails>(rows.Count);
        foreach (var row in rows) result.Add(await BuildTransferDetailsAsync(row, ct));
        return result;
    }

    private async Task<MilkTransferDetails> BuildTransferDetailsAsync(MilkTransfer transfer, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var source = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == transfer.SourceCentreId, ct);
        var destination = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == transfer.DestinationCentreId, ct);
        var sourceTank = await Db.MilkStorageTanks.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == transfer.SourceTankId, ct);
        var destinationTank = await Db.MilkStorageTanks.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == transfer.DestinationTankId, ct);
        var transit = await GetInTransitBalanceAsync(tenant, transfer.Id, ct);
        return new MilkTransferDetails(transfer.Id, transfer.TransferNumber, transfer.Type, transfer.Status,
            source.Id, source.CentreCode, sourceTank.Id, sourceTank.TankCode, destination.Id, destination.CentreCode,
            destinationTank.Id, destinationTank.TankCode, transfer.RequestedQuantityLitres, transfer.DispatchedQuantityLitres,
            transfer.ReceivedQuantityLitres, transit, transfer.DiscrepancyQuantityLitres, transfer.DiscrepancyReason,
            transfer.RequestedBy, transfer.RequestedAtUtc, transfer.ApprovedBy, transfer.ApprovedAtUtc,
            transfer.DispatchedAtUtc, transfer.ReceivedAtUtc, transfer.Remarks, Version(transfer.RowVersion));
    }
}
