using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

internal sealed record OutstandingFarmerInvoice(Guid SaleId, string InvoiceNumber, DateOnly SaleDate, decimal Outstanding);

/// <summary>Shared oldest-invoice-first calculation used by repayment and settlement posting.</summary>
internal static class FarmerCreditAccounting
{
    public static async Task<List<OutstandingFarmerInvoice>> GetOutstandingInvoicesAsync(ApplicationDbContext db, Guid tenantId, Guid farmerId, CancellationToken ct)
    {
        var sales = await db.InventorySales.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && x.Status == InventoryDocumentStatus.Posted)
            .OrderBy(x => x.SaleDate).ThenBy(x => x.InvoiceNumber).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.InvoiceNumber, x.SaleDate }).ToListAsync(ct);
        if (sales.Count == 0) return [];
        var ids = sales.Select(x => x.Id).ToArray();
        var balances = await db.FarmerCreditTransactions.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && x.InvoiceSaleId.HasValue && ids.Contains(x.InvoiceSaleId.Value))
            .GroupBy(x => x.InvoiceSaleId!.Value).Select(g => new { Id = g.Key, Net = g.Sum(x => x.DebitAmount - x.CreditAmount) })
            .ToDictionaryAsync(x => x.Id, x => x.Net, ct);
        return ApplyStoreCredits(sales.Select(x => new OutstandingFarmerInvoice(x.Id, x.InvoiceNumber, x.SaleDate,
            balances.GetValueOrDefault(x.Id))).ToArray());
    }

    public static List<OutstandingFarmerInvoice> ApplyStoreCredits(IEnumerable<OutstandingFarmerInvoice> source)
    {
        var invoices = source.OrderBy(x => x.SaleDate).ThenBy(x => x.InvoiceNumber, StringComparer.Ordinal).ThenBy(x => x.SaleId).ToArray();
        var creditBalance = invoices.Sum(x => Math.Max(0m, -x.Outstanding));
        var result = new List<OutstandingFarmerInvoice>();
        foreach (var invoice in invoices)
        {
            var balance = Math.Max(0m, invoice.Outstanding);
            var applied = Math.Min(balance, creditBalance); balance -= applied; creditBalance -= applied;
            if (balance > 0) result.Add(invoice with { Outstanding = balance });
        }
        return result;
    }

    public static IReadOnlyList<FarmerCreditRecoveryPreview> Allocate(IEnumerable<OutstandingFarmerInvoice> invoices, decimal capacity)
    {
        var remaining = decimal.Round(Math.Max(0m, capacity), 2, MidpointRounding.AwayFromZero);
        var rows = new List<FarmerCreditRecoveryPreview>();
        foreach (var invoice in invoices)
        {
            if (remaining <= 0) break;
            var amount = decimal.Round(Math.Min(remaining, invoice.Outstanding), 2, MidpointRounding.AwayFromZero);
            if (amount <= 0) continue;
            rows.Add(new(invoice.SaleId, invoice.InvoiceNumber, invoice.SaleDate, invoice.Outstanding, amount, invoice.Outstanding - amount));
            remaining -= amount;
        }
        return rows;
    }
}

public sealed class FarmerCreditRecoveryService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions)
    : TenantOperationsServiceBase(db, tenantContext), IFarmerCreditRecoveryService
{
    public async Task<IReadOnlyList<FarmerCreditRecoveryPreview>> PreviewSettlementAsync(Guid farmerId, decimal availablePayable, CancellationToken ct)
    {
        var tenant = await RequireLedgerAccessAsync(ct);
        if (availablePayable <= 0) return [];
        var invoices = await FarmerCreditAccounting.GetOutstandingInvoicesAsync(Db, tenant, farmerId, ct);
        return FarmerCreditAccounting.Allocate(invoices, availablePayable);
    }

    public async Task<decimal> GetSettlementRecoveryAmountAsync(Guid settlementId, CancellationToken ct)
    {
        var tenant = await RequireLedgerAccessAsync(ct);
        return await Db.FarmerCreditRecoveries.AsNoTracking().Where(x => x.TenantId == tenant && x.FarmerSettlementId == settlementId
            && x.Type == FarmerCreditTransactionType.SettlementRecovery).Select(x => (decimal?)x.Amount).SingleOrDefaultAsync(ct) ?? 0m;
    }

    public async Task<IReadOnlyList<FarmerCreditRecoveryPreview>> PostSettlementRecoveryAsync(Guid settlementId, Guid farmerId,
        DateOnly date, decimal availablePayable, string actorId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var existing = await Db.FarmerCreditRecoveries.Include(x => x.Allocations)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.FarmerSettlementId == settlementId && x.Type == FarmerCreditTransactionType.SettlementRecovery, ct);
        if (existing is not null) return await GetAllocationDetailsAsync(existing.Id, ct);
        var preview = await PreviewSettlementAsync(farmerId, availablePayable, ct);
        if (preview.Count == 0) return [];
        var recovery = new FarmerCreditRecovery { TenantId = tenant, FarmerId = farmerId, FarmerSettlementId = settlementId,
            Amount = preview.Sum(x => x.ProposedAmount), Type = FarmerCreditTransactionType.SettlementRecovery,
            IdempotencyKey = Guid.NewGuid(), RecoveryDate = date, CreatedBy = actorId };
        foreach (var item in preview)
        {
            var transaction = new FarmerCreditTransaction { TenantId = tenant, FarmerId = farmerId, InvoiceSaleId = item.InvoiceSaleId,
                Type = FarmerCreditTransactionType.SettlementRecovery, CreditAmount = item.ProposedAmount, SourceId = settlementId,
                IdempotencyKey = Guid.NewGuid(), TransactionDate = date, CreatedBy = actorId };
            recovery.Allocations.Add(new FarmerCreditRecoveryAllocation { TenantId = tenant, InvoiceSaleId = item.InvoiceSaleId,
                Amount = item.ProposedAmount, FarmerCreditTransactionId = transaction.Id });
            Db.FarmerCreditTransactions.Add(transaction);
        }
        Db.FarmerCreditRecoveries.Add(recovery);
        AddAudit(tenant, "FarmerCreditRecovery", recovery.Id, "SettlementRecoveryPosted", actorId,
            $"Settlement {settlementId}; farmer {farmerId}; {recovery.Amount:0.00} INR; oldest unpaid invoice first.");
        return preview;
    }

    public async Task ReverseSettlementRecoveryAsync(Guid settlementId, string actorId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var original = await Db.FarmerCreditRecoveries.Include(x => x.Allocations)
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.FarmerSettlementId == settlementId && x.Type == FarmerCreditTransactionType.SettlementRecovery, ct);
        if (original is null) return;
        if (await Db.FarmerCreditRecoveries.AnyAsync(x => x.TenantId == tenant && x.ReversalOfRecoveryId == original.Id, ct)) return;
        var reversal = new FarmerCreditRecovery { TenantId = tenant, FarmerId = original.FarmerId, FarmerSettlementId = settlementId,
            Amount = original.Amount, Type = FarmerCreditTransactionType.Reversal, IdempotencyKey = Guid.NewGuid(),
            RecoveryDate = DateOnly.FromDateTime(DateTime.UtcNow), ReversalOfRecoveryId = original.Id, CreatedBy = actorId };
        foreach (var allocation in original.Allocations)
        {
            var debit = new FarmerCreditTransaction { TenantId = tenant, FarmerId = original.FarmerId, InvoiceSaleId = allocation.InvoiceSaleId,
                Type = FarmerCreditTransactionType.Reversal, DebitAmount = allocation.Amount, SourceId = reversal.Id,
                IdempotencyKey = Guid.NewGuid(), TransactionDate = reversal.RecoveryDate, CreatedBy = actorId,
                ReversalReason = $"Reversal of settlement credit recovery {settlementId}" };
            reversal.Allocations.Add(new FarmerCreditRecoveryAllocation { TenantId = tenant, InvoiceSaleId = allocation.InvoiceSaleId,
                Amount = allocation.Amount, FarmerCreditTransactionId = debit.Id });
            Db.FarmerCreditTransactions.Add(debit);
        }
        Db.FarmerCreditRecoveries.Add(reversal);
        AddAudit(tenant, "FarmerCreditRecovery", reversal.Id, "SettlementRecoveryReversed", actorId,
            $"Settlement {settlementId}; {original.Amount:0.00} INR restored to invoice balances.");
    }

    private async Task<IReadOnlyList<FarmerCreditRecoveryPreview>> GetAllocationDetailsAsync(Guid recoveryId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var rows = await (from allocation in Db.FarmerCreditRecoveryAllocations.AsNoTracking()
            join sale in Db.InventorySales.AsNoTracking() on new { allocation.InvoiceSaleId, allocation.TenantId } equals new { InvoiceSaleId = sale.Id, sale.TenantId }
            where allocation.TenantId == tenant && allocation.RecoveryId == recoveryId
            orderby sale.SaleDate, sale.InvoiceNumber
            select new FarmerCreditRecoveryPreview(sale.Id, sale.InvoiceNumber, sale.SaleDate, allocation.Amount, allocation.Amount, 0m)).ToListAsync(ct);
        return rows;
    }

    private async Task<Guid> RequireLedgerAccessAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.ViewFarmerLedger, ct))
            throw new UnauthorizedAccessException("Owner access or View farmer ledger permission is required to recover farmer credit.");
        return tenant;
    }
}

public sealed class SettlementDeductionCoordinator(IFarmerAdvanceRecoveryService advances,
    IFarmerCreditRecoveryService farmerCredit) : ISettlementDeductionCoordinator
{
    public async Task<SettlementDeductionPreview> PreviewAsync(Guid farmerId, DateOnly cycleStart, decimal grossPayable, CancellationToken ct)
    {
        var gross = Math.Max(0m, decimal.Round(grossPayable, 2, MidpointRounding.AwayFromZero));
        var advanceRows = await advances.PreviewSettlementAsync(farmerId, cycleStart, gross, ct);
        var advanceTotal = advanceRows.Sum(x => x.ProposedAmount);
        var creditRows = await farmerCredit.PreviewSettlementAsync(farmerId, Math.Max(0m, gross - advanceTotal), ct);
        var creditTotal = creditRows.Sum(x => x.ProposedAmount);
        var fingerprint = Fingerprint(advanceRows, creditRows);
        return new(advanceRows, creditRows, advanceTotal, creditTotal, Math.Max(0m, gross - advanceTotal - creditTotal), fingerprint);
    }

    public async Task<SettlementDeductionPreview> PostAsync(Guid settlementId, Guid farmerId, DateOnly cycleStart,
        decimal grossPayable, string actorId, CancellationToken ct)
    {
        var preview = await PreviewAsync(farmerId, cycleStart, grossPayable, ct);
        var advanceRows = await advances.PostSettlementRecoveriesAsync(settlementId, farmerId, cycleStart, grossPayable, actorId, ct);
        var advanceTotal = advanceRows.Sum(x => x.Amount);
        var creditRows = await farmerCredit.PostSettlementRecoveryAsync(settlementId, farmerId, cycleStart,
            Math.Max(0m, grossPayable - advanceTotal), actorId, ct);
        var creditTotal = creditRows.Sum(x => x.ProposedAmount);
        return new(preview.Advances, preview.FarmerCredit, advanceTotal, creditTotal,
            Math.Max(0m, grossPayable - advanceTotal - creditTotal), preview.Fingerprint);
    }

    public Task ReverseCreditRecoveryAsync(Guid settlementId, string actorId, CancellationToken ct) =>
        farmerCredit.ReverseSettlementRecoveryAsync(settlementId, actorId, ct);

    private static string Fingerprint(IReadOnlyList<FarmerAdvanceRecoveryPreview> advances,
        IReadOnlyList<FarmerCreditRecoveryPreview> credits)
    {
        var lines = advances.OrderBy(x => x.FarmerAdvanceId).Select(x => $"A:{x.FarmerAdvanceId:N}:{x.OutstandingBefore.ToString("0.00", CultureInfo.InvariantCulture)}:{x.CycleLimit.ToString("0.00", CultureInfo.InvariantCulture)}:{x.ProposedAmount.ToString("0.00", CultureInfo.InvariantCulture)}")
            .Concat(credits.OrderBy(x => x.InvoiceSaleId).Select(x => $"C:{x.InvoiceSaleId:N}:{x.OutstandingBefore.ToString("0.00", CultureInfo.InvariantCulture)}:{x.ProposedAmount.ToString("0.00", CultureInfo.InvariantCulture)}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))));
    }
}
