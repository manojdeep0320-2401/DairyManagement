using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

/// <summary>Deterministic FIFO allocator. It only creates ledger impact when settlement recovery is posted.</summary>
public sealed class FarmerAdvanceRecoveryService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions)
    : TenantOperationsServiceBase(db, tenantContext), IFarmerAdvanceRecoveryService
{
    public async Task<IReadOnlyList<FarmerAdvanceRecoveryPreview>> PreviewSettlementAsync(Guid farmerId,
        DateOnly cycleStart, decimal availablePayable, CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerPermissionAsync(cancellationToken);
        ValidateCycle(cycleStart);
        if (availablePayable < 0) throw new OperationalOperationException("Settlement recovery capacity cannot be negative.");
        var advanceRows = await Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && (x.Status == FarmerAdvanceStatus.Disbursed || x.Status == FarmerAdvanceStatus.PartiallyDisbursed
                    || x.Status == FarmerAdvanceStatus.PartiallyRecovered))
            .Select(x => new { x.Id, x.AdvanceNumber }).ToListAsync(cancellationToken);
        if (advanceRows.Count == 0 || availablePayable == 0) return [];
        var ids = advanceRows.Select(x => x.Id).ToArray();
        var disbursements = await Db.FarmerAdvanceDisbursements.AsNoTracking().Where(x => x.TenantId == tenantId
                && ids.Contains(x.FarmerAdvanceId))
            .GroupBy(x => x.FarmerAdvanceId)
            .Select(g => new { Id = g.Key, Total = g.Sum(x => x.Amount), Oldest = g.Min(x => x.ConfirmedAtUtc) })
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var recoveries = await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId
                && ids.Contains(x.FarmerAdvanceId))
            .GroupBy(x => x.FarmerAdvanceId)
            .Select(g => new { Id = g.Key, NetRecovered = g.Sum(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -x.Amount : x.Amount) })
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var plans = await Db.FarmerAdvanceRecoveryPlans.AsNoTracking().Where(x => x.TenantId == tenantId
                && ids.Contains(x.FarmerAdvanceId) && x.EffectiveCycleStart <= cycleStart)
            .OrderByDescending(x => x.EffectiveCycleStart).ToListAsync(cancellationToken);
        var planByAdvance = plans.GroupBy(x => x.FarmerAdvanceId).ToDictionary(x => x.Key, x => x.First());
        var advances = advanceRows.Where(x => disbursements.ContainsKey(x.Id) && planByAdvance.ContainsKey(x.Id))
            .Select(x =>
            {
                var disbursed = disbursements[x.Id];
                var recovered = recoveries.TryGetValue(x.Id, out var total) ? total.NetRecovered : 0m;
                return new
                {
                    x.Id, x.AdvanceNumber, Oldest = disbursed.Oldest,
                    Outstanding = Math.Max(0m, disbursed.Total - recovered),
                    CycleLimit = planByAdvance[x.Id].FixedRecoveryAmountPerCycle
                };
            })
            .Where(x => x.Outstanding > 0 && x.CycleLimit > 0)
            .OrderBy(x => x.Oldest).ThenBy(x => x.Id)
            .ToArray();

        var remaining = decimal.Round(availablePayable, 2, MidpointRounding.AwayFromZero);
        var result = new List<FarmerAdvanceRecoveryPreview>();
        foreach (var advance in advances)
        {
            if (remaining <= 0) break;
            var amount = Math.Min(advance.Outstanding, Math.Min(advance.CycleLimit, remaining));
            amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
            if (amount <= 0) continue;
            result.Add(new FarmerAdvanceRecoveryPreview(advance.Id, advance.AdvanceNumber, advance.Oldest,
                advance.Outstanding, advance.CycleLimit, amount, advance.Outstanding - amount));
            remaining -= amount;
        }
        return result;
    }

    public async Task<IReadOnlyList<FarmerAdvanceRecoveryDetails>> PostSettlementRecoveriesAsync(Guid settlementId,
        Guid farmerId, DateOnly cycleStart, decimal availablePayable, string actorId, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var alreadyPosted = await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.FarmerSettlementId == settlementId && x.Source == FarmerAdvanceRecoverySource.SettlementDeduction)
            .OrderBy(x => x.FarmerAdvanceId).ToListAsync(cancellationToken);
        if (alreadyPosted.Count > 0) return alreadyPosted.Select(ToDetails).ToArray();
        var preview = await PreviewSettlementAsync(farmerId, cycleStart, availablePayable, cancellationToken);
        if (preview.Count == 0) return [];
        var now = DateTimeOffset.UtcNow;
        var records = new List<FarmerAdvanceRecovery>(preview.Count);
        foreach (var item in preview)
        {
            var record = new FarmerAdvanceRecovery
            {
                TenantId = tenantId, FarmerId = farmerId, FarmerAdvanceId = item.FarmerAdvanceId,
                FarmerSettlementId = settlementId, RecoveryDate = cycleStart, Amount = item.ProposedAmount,
                Source = FarmerAdvanceRecoverySource.SettlementDeduction, SourceReferenceId = settlementId,
                IdempotencyKey = Guid.NewGuid(), PostedAtUtc = now, CreatedBy = actorId,
                Remarks = $"Fixed-cycle recovery · {item.AdvanceNumber}"
            };
            records.Add(record);
            Db.FarmerAdvanceRecoveries.Add(record);
            AddAudit(tenantId, "FarmerAdvanceRecovery", record.Id, "SettlementRecoveryPosted", actorId,
                $"Settlement {settlementId}; advance {item.AdvanceNumber}; {item.ProposedAmount:0.00} INR; cycle begins {cycleStart:yyyy-MM-dd}.");
            var advance = await Db.FarmerAdvances.SingleAsync(x => x.TenantId == tenantId && x.Id == item.FarmerAdvanceId, cancellationToken);
            advance.Status = item.OutstandingAfter <= 0 ? FarmerAdvanceStatus.Recovered : FarmerAdvanceStatus.PartiallyRecovered;
            if (!Db.Database.IsSqlServer()) advance.RowVersion = System.Security.Cryptography.RandomNumberGenerator.GetBytes(8);
        }
        return records.Select(ToDetails).ToArray();
    }

    public async Task<decimal> GetSettlementRecoveryTotalAsync(Guid settlementId, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        return await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.FarmerSettlementId == settlementId)
            .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -x.Amount : x.Amount, cancellationToken);
    }

    private async Task<Guid> RequireLedgerPermissionAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.ViewFarmerLedger, cancellationToken))
            throw new UnauthorizedAccessException("Owner access or View farmer ledger permission is required to prepare settlements.");
        return tenantId;
    }

    private static void ValidateCycle(DateOnly cycleStart)
    {
        var cycle = FarmerSettlementCycleCalculator.Calculate(cycleStart);
        if (cycle.StartDate != cycleStart) throw new OperationalOperationException("Advance recovery requires a valid 1st, 11th, or 21st cycle start.");
    }

    private static FarmerAdvanceRecoveryDetails ToDetails(FarmerAdvanceRecovery x) => new(x.Id, x.FarmerAdvanceId,
        x.FarmerSettlementId, x.RecoveryDate, x.Amount, x.Source, x.SourceReferenceId, x.ReversalOfRecoveryId,
        x.PaymentMethod, x.TransactionReference, x.Remarks, x.PostedAtUtc, x.CreatedBy);
}
