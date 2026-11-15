using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ChillingOperationsService
{
    public async Task<MilkBatchMixingDetails> MixBatchesAsync(MixMilkBatchesRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty || request.Inputs is null || request.Inputs.Count < 2)
            throw new OperationalOperationException("Mix at least two batch portions and provide an idempotency key.");
        if (request.Inputs.Any(x => x.QuantityLitres <= 0) || request.Inputs.Select(x => x.BatchId).Distinct().Count() != request.Inputs.Count)
            throw new OperationalOperationException("Each batch must appear once with a positive quantity.");
        await EnsureCentreAccessAsync(tenant, request.CentreId, TenantMilkCollectionPermission.ChillingBatchesMix, ct);
        var prior = await Db.MilkBatchMixingEvents.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null) return await BuildBatchMixingDetailsAsync(prior, ct);

        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var centre = await ActiveCentreAsync(tenant, request.CentreId, ct);
        var tank = await ActiveTankAsync(tenant, request.TankId, ct);
        if (tank.ChillingCentreId != centre.Id || tank.IsUnderMaintenance)
            throw new OperationalOperationException("Select an active tank in the centre that is not under maintenance.");
        var inputs = new List<(MilkBatch Batch, decimal Quantity)>();
        foreach (var input in request.Inputs)
        {
            var batch = await Db.MilkBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == input.BatchId, ct)
                ?? throw new OperationalOperationException("One of the input batches is not available in this dairy.");
            if (batch.QualityStatus is not (MilkBatchQualityStatus.Accepted or MilkBatchQualityStatus.UntestedAccepted))
                throw new OperationalOperationException("Held or rejected batches cannot be mixed into usable stock.");
            var available = await GetBatchBalanceAsync(tenant, tank.Id, batch.Id, false, ct);
            if (input.QuantityLitres > available)
                throw new OperationalOperationException($"Batch {batch.BatchNumber} has only {available:0.000} usable litres in this tank.");
            inputs.Add((batch, input.QuantityLitres));
        }
        if (inputs.Select(x => x.Batch.QualityStatus).Distinct().Count() != 1)
            throw new OperationalOperationException("Do not mix tested-accepted milk with milk accepted under the no-testing policy.");
        var milkKinds = inputs.Select(x => x.Batch.MilkType).Distinct().ToArray();
        var isMixed = milkKinds.Length > 1 || inputs.Any(x => x.Batch.IsMixed);
        if (isMixed && tank.CompatibilityPolicy != MilkTankCompatibilityPolicy.MixedAllowed)
            throw new OperationalOperationException("Cow/buffalo or already-mixed batches require a MixedAllowed tank.");
        var amount = inputs.Sum(x => x.Quantity);
        var output = new MilkBatch
        {
            TenantId = tenant, CentreId = centre.Id, MilkType = milkKinds[0], IsMixed = isMixed,
            QualityStatus = inputs[0].Batch.QualityStatus, OriginalQuantityLitres = amount,
            BatchNumber = CreateBatchNumber(Guid.NewGuid(), 0), CreatedBy = actor
        };
        var mix = new MilkBatchMixingEvent
        {
            TenantId = tenant, CentreId = centre.Id, TankId = tank.Id, OutputBatchId = output.Id,
            EventNumber = $"MIX-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            QuantityLitres = amount, QualityStatus = output.QualityStatus, Reason = RequiredText(request.Reason, 500, "Mixing reason"),
            IdempotencyKey = request.IdempotencyKey, MixedAtUtc = DateTimeOffset.UtcNow, MixedBy = actor
        };
        Db.MilkBatches.Add(output); Db.MilkBatchMixingEvents.Add(mix);
        foreach (var (batch, quantity) in inputs)
        {
            var input = new MilkBatchMixingInput { TenantId = tenant, MixingEventId = mix.Id, BatchId = batch.Id, QuantityLitres = quantity };
            Db.MilkBatchMixingInputs.Add(input);
            Db.MilkBatchSources.Add(new MilkBatchSource
            {
                TenantId = tenant, BatchId = output.Id, SourceType = "BatchMixInput", SourceReferenceId = batch.Id,
                OriginalQuantityLitres = quantity
            });
            AddMovement(tenant, MilkStockMovementType.Adjustment, MilkStockLocationType.Tank, centre.Id, tank.Id,
                null, batch.Id, false, 0, quantity, "BatchMix", mix.Id, input.Id, actor, mix.EventNumber);
        }
        AddMovement(tenant, MilkStockMovementType.Adjustment, MilkStockLocationType.Tank, centre.Id, tank.Id,
            null, output.Id, false, amount, 0, "BatchMix", mix.Id, Guid.NewGuid(), actor, mix.EventNumber);
        BumpTank(tank, actor);
        AddAudit(tenant, "MilkBatchMixingEvent", mix.Id, "MilkBatchesMixed", actor,
            $"{mix.EventNumber}; inputs={inputs.Count}; output={output.BatchNumber}; quantity={amount:0.000} L; mixed={isMixed}; reason={mix.Reason}. Fat/SNF are not averaged.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("Tank stock changed while mixing batches. Refresh and retry.", isConflict: true); }
        return await BuildBatchMixingDetailsAsync(mix, ct);
    }

    private async Task<MilkBatchMixingDetails> BuildBatchMixingDetailsAsync(MilkBatchMixingEvent row, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var output = await Db.MilkBatches.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == row.OutputBatchId, ct);
        var inputs = await Db.MilkBatchMixingInputs.AsNoTracking().Where(x => x.TenantId == tenant && x.MixingEventId == row.Id)
            .Select(x => new MilkBatchMixingInputRequest(x.BatchId, x.QuantityLitres)).ToListAsync(ct);
        return new MilkBatchMixingDetails(row.Id, row.EventNumber, output.Id, output.BatchNumber, row.QuantityLitres,
            output.IsMixed, output.QualityStatus, row.Reason, row.MixedAtUtc, row.MixedBy, inputs);
    }
}
