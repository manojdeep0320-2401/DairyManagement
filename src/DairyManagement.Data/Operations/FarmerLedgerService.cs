using System.Data;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class FarmerLedgerService(ApplicationDbContext db, ITenantContext tenantContext)
    : TenantOperationsServiceBase(db, tenantContext), IFarmerLedgerService
{
    public async Task<FarmerLedgerPage?> GetLedgerAsync(Guid farmerId, DateOnly? from, DateOnly? to,
        FarmerLedgerEntryType? entryType, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new OperationalOperationException("Start date must be on or before end date.");
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var farmer = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == farmerId)
            .Select(x => new { x.Id, x.FarmerCode, x.FullName }).SingleOrDefaultAsync(cancellationToken);
        if (farmer is null) return null;

        var allEntries = Db.FarmerLedgerEntries.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.FarmerId == farmerId);
        var creditTotal = await allEntries.SumAsync(x => x.CreditAmount, cancellationToken);
        var debitTotal = await allEntries.SumAsync(x => x.DebitAmount, cancellationToken);
        var hasOpeningBalance = await allEntries.AnyAsync(x => x.EntryType == FarmerLedgerEntryType.OpeningBalance, cancellationToken);
        var currentBalance = creditTotal - debitTotal;

        var filtered = allEntries;
        if (from.HasValue) filtered = filtered.Where(x => x.EntryDate >= from.Value);
        if (to.HasValue) filtered = filtered.Where(x => x.EntryDate <= to.Value);
        if (entryType.HasValue) filtered = filtered.Where(x => x.EntryType == entryType.Value);
        var total = await filtered.CountAsync(cancellationToken);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await filtered.OrderBy(x => x.EntryDate).ThenBy(x => x.PostedAtUtc).ThenBy(x => x.Id)
            .Skip(offset).Take(pageSize).ToListAsync(cancellationToken);

        decimal balanceBeforePage = 0;
        var balanceAfterRows = new Dictionary<Guid, decimal>();
        if (rows.Count > 0)
        {
            var first = rows[0];
            balanceBeforePage = await allEntries.Where(x => x.EntryDate < first.EntryDate
                    || (x.EntryDate == first.EntryDate && x.PostedAtUtc < first.PostedAtUtc)
                    || (x.EntryDate == first.EntryDate && x.PostedAtUtc == first.PostedAtUtc && x.Id.CompareTo(first.Id) < 0))
                .SumAsync(x => x.CreditAmount - x.DebitAmount, cancellationToken);

            var last = rows[^1];
            var betweenRows = await allEntries.Where(x =>
                    (x.EntryDate > first.EntryDate
                        || (x.EntryDate == first.EntryDate && x.PostedAtUtc > first.PostedAtUtc)
                        || (x.EntryDate == first.EntryDate && x.PostedAtUtc == first.PostedAtUtc && x.Id.CompareTo(first.Id) >= 0))
                    && (x.EntryDate < last.EntryDate
                        || (x.EntryDate == last.EntryDate && x.PostedAtUtc < last.PostedAtUtc)
                        || (x.EntryDate == last.EntryDate && x.PostedAtUtc == last.PostedAtUtc && x.Id.CompareTo(last.Id) <= 0)))
                .OrderBy(x => x.EntryDate).ThenBy(x => x.PostedAtUtc).ThenBy(x => x.Id)
                .Select(x => new { x.Id, x.CreditAmount, x.DebitAmount })
                .ToListAsync(cancellationToken);
            var running = balanceBeforePage;
            foreach (var row in betweenRows)
            {
                running += row.CreditAmount - row.DebitAmount;
                balanceAfterRows[row.Id] = running;
            }
        }

        var entries = rows.Select(x => new FarmerLedgerEntryDetails(x.Id, x.EntryDate, x.EntryType, x.SourceType, x.SourceId,
            x.DebitAmount, x.CreditAmount, balanceAfterRows[x.Id], x.Description, x.Reason, x.PostedAtUtc, x.PostedBy)).ToArray();
        var memoQuery = Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId
            && x.FarmerSettlementId.HasValue && (x.Source == FarmerAdvanceRecoverySource.SettlementDeduction
                || x.Source == FarmerAdvanceRecoverySource.Reversal));
        if (from.HasValue) memoQuery = memoQuery.Where(x => x.RecoveryDate >= from.Value);
        if (to.HasValue) memoQuery = memoQuery.Where(x => x.RecoveryDate <= to.Value);
        var memos = await memoQuery.OrderBy(x => x.RecoveryDate).ThenBy(x => x.PostedAtUtc).ThenBy(x => x.Id)
            .Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        var recoveryMemos = memos.Select(x => new FarmerAdvanceRecoveryDetails(x.Id, x.FarmerAdvanceId,
            x.FarmerSettlementId, x.RecoveryDate, x.Amount, x.Source, x.SourceReferenceId,
            x.ReversalOfRecoveryId, x.PaymentMethod, x.TransactionReference, x.Remarks, x.PostedAtUtc, x.CreatedBy)).ToArray();
        return new FarmerLedgerPage(farmer.Id, farmer.FarmerCode, farmer.FullName, currentBalance,
            balanceBeforePage, hasOpeningBalance, entries, page, pageSize, total, recoveryMemos);
    }

    public async Task<FarmerLedgerBalance?> GetBalanceAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        var farmerExists = await Db.Farmers.AnyAsync(x => x.TenantId == tenantId && x.Id == farmerId, cancellationToken);
        if (!farmerExists) return null;
        var entries = Db.FarmerLedgerEntries.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId);
        var creditTotal = await entries.SumAsync(x => x.CreditAmount, cancellationToken);
        var debitTotal = await entries.SumAsync(x => x.DebitAmount, cancellationToken);
        var hasOpeningBalance = await entries.AnyAsync(x => x.EntryType == FarmerLedgerEntryType.OpeningBalance, cancellationToken);
        return new FarmerLedgerBalance(farmerId, creditTotal - debitTotal, hasOpeningBalance, DateTimeOffset.UtcNow);
    }

    public async Task<FarmerLedgerTenantBalanceSummary> GetTenantBalanceSummaryAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireLedgerViewAsync(cancellationToken);
        var balances = Db.FarmerLedgerEntries.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .GroupBy(x => x.FarmerId)
            .Select(group => group.Sum(x => x.CreditAmount - x.DebitAmount));
        var totals = await balances.GroupBy(_ => 1)
            .Select(group => new
            {
                LedgerBalance = group.Sum(balance => balance),
                PayableToFarmers = group.Sum(balance => balance > 0 ? balance : 0m),
                FarmersWithPayableBalance = group.Count(balance => balance > 0)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return new FarmerLedgerTenantBalanceSummary(totals?.LedgerBalance ?? 0m,
            totals?.PayableToFarmers ?? 0m, totals?.FarmersWithPayableBalance ?? 0, DateTimeOffset.UtcNow);
    }

    public async Task<FarmerLedgerEntryDetails> SetOpeningBalanceAsync(Guid farmerId,
        SetFarmerOpeningBalanceRequest request, CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner)
            throw new UnauthorizedAccessException("Only the dairy Owner can enter go-live opening balances.");
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (request.SignedAmount != decimal.Round(request.SignedAmount, 2, MidpointRounding.AwayFromZero))
            throw new OperationalOperationException("Opening balance must have no more than two decimal places.");
        if (request.EffectiveDate == DateOnly.MinValue)
            throw new OperationalOperationException("Choose a valid effective date for the opening balance.");
        var reason = CleanOptional(request.Reason);
        if (reason is null || reason.Length < 5)
            throw new OperationalOperationException("Enter a reason of at least five characters for this verified opening balance.");
        if (!await Db.Farmers.AnyAsync(x => x.TenantId == tenantId && x.Id == farmerId, cancellationToken))
            throw new OperationalOperationException("Choose a farmer from this dairy.");
        if (await Db.FarmerLedgerEntries.AnyAsync(x => x.TenantId == tenantId && x.FarmerId == farmerId
                && x.EntryType == FarmerLedgerEntryType.OpeningBalance, cancellationToken))
            throw new OperationalOperationException("A go-live opening balance has already been recorded for this farmer.");

        var amount = Math.Abs(request.SignedAmount);
        var entry = new FarmerLedgerEntry
        {
            TenantId = tenantId,
            FarmerId = farmerId,
            EntryDate = request.EffectiveDate,
            EntryType = FarmerLedgerEntryType.OpeningBalance,
            SourceType = FarmerLedgerSourceType.OpeningBalance,
            CreditAmount = request.SignedAmount > 0 ? amount : 0,
            DebitAmount = request.SignedAmount < 0 ? amount : 0,
            Description = "Verified go-live opening balance",
            Reason = reason,
            PostedAtUtc = DateTimeOffset.UtcNow,
            PostedBy = actor
        };
        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            Db.FarmerLedgerEntries.Add(entry);
            AddAudit(tenantId, "FarmerLedgerEntry", entry.Id, "OpeningBalancePosted", actor,
                $"Farmer {farmerId}; signed amount {request.SignedAmount:0.00}; effective {request.EffectiveDate:yyyy-MM-dd}; {reason}");
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            Db.Entry(entry).State = EntityState.Detached;
            foreach (var audit in Db.ChangeTracker.Entries<OperationalAuditLog>()
                         .Where(x => x.Entity.EntityType == "FarmerLedgerEntry" && x.Entity.EntityId == entry.Id).ToArray())
                audit.State = EntityState.Detached;
            var exists = await Db.FarmerLedgerEntries.AsNoTracking().AnyAsync(x => x.TenantId == tenantId
                && x.FarmerId == farmerId && x.EntryType == FarmerLedgerEntryType.OpeningBalance, cancellationToken);
            if (exists) throw new OperationalOperationException("A go-live opening balance has already been recorded for this farmer.");
            throw;
        }
        return ToDetails(entry, entry.CreditAmount - entry.DebitAmount);
    }

    private async Task<Guid> RequireLedgerViewAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and Managers can view farmer ledgers.");
        var userId = RequireUserId();
        var granted = await Db.TenantUserPermissionGrants.AsNoTracking().AnyAsync(x => x.TenantId == tenantId
            && x.UserId == userId && x.Permission == TenantMilkCollectionPermission.ViewFarmerLedger
            && x.RevokedAtUtc == null, cancellationToken);
        if (!granted) throw new UnauthorizedAccessException("The Owner must grant you the View Farmer Ledger permission.");
        return tenantId;
    }

    private static FarmerLedgerEntryDetails ToDetails(FarmerLedgerEntry entry, decimal balanceAfter) =>
        new(entry.Id, entry.EntryDate, entry.EntryType, entry.SourceType, entry.SourceId,
            entry.DebitAmount, entry.CreditAmount, balanceAfter, entry.Description, entry.Reason,
            entry.PostedAtUtc, entry.PostedBy);
}
