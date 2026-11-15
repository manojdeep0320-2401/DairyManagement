using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ExpenseManagementService
{
    public async Task<ExpenseBudgetDetails?> GetBudgetAsync(int year, int month, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        ValidatePeriod(year, month);
        var budget = await Db.ExpenseBudgets.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Year == year && x.Month == month, ct);
        return budget is null ? null : await BudgetDetailsAsync(tenant, budget, ct);
    }

    public async Task<ExpenseBudgetDetails> CreateOrReviseBudgetAsync(UpdateExpenseBudgetRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesManageBudget, ct); var actor = RequireUserId();
        ValidatePeriod(request.Year, request.Month); var reason = CleanRequired(request.Reason, "Budget revision reason", 500, 3);
        if (request.Lines is null || request.Lines.Count == 0) throw new OperationalOperationException("Add at least one budget line.");
        foreach (var line in request.Lines) ValidateMoney(line.BudgetAmount, "Budget amount", true);
        if (request.Lines.GroupBy(x => (x.CategoryId, x.CentreId)).Any(g => g.Count() > 1)) throw new OperationalOperationException("Budget category/centre lines must be unique.");
        var categories = request.Lines.Select(x => x.CategoryId).Distinct().ToArray();
        var centres = request.Lines.Where(x => x.CentreId.HasValue).Select(x => x.CentreId!.Value).Distinct().ToArray();
        if (TenantContext.IsManager && !TenantContext.IsOwner && request.Lines.Any(x => !x.CentreId.HasValue))
            throw new UnauthorizedAccessException("Managers can manage budgets only for assigned centres; dairy-wide budget lines require the Owner.");
        if (await Db.ExpenseCategories.CountAsync(x => x.TenantId == tenant && categories.Contains(x.Id) && x.IsActive, ct) != categories.Length)
            throw new OperationalOperationException("All budget categories must be active categories from this dairy.");
        if (centres.Length > 0 && await Db.ChillingCentres.CountAsync(x => x.TenantId == tenant && centres.Contains(x.Id), ct) != centres.Length)
            throw new OperationalOperationException("All budget centres must belong to this dairy.");
        foreach (var centre in centres) await EnsureExpenseCentreAccessAsync(tenant, centre, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var budget = await Db.ExpenseBudgets.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Year == request.Year && x.Month == request.Month, ct);
        if (budget is null)
        {
            if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion)) throw new OperationalOperationException("Budget was removed or changed. Refresh and try again.");
            budget = new ExpenseBudget { TenantId = tenant, Year = request.Year, Month = request.Month, CreatedBy = actor };
            Touch(budget); Db.ExpenseBudgets.Add(budget); await Db.SaveChangesAsync(ct);
        }
        else
        {
            CheckVersion(budget.RowVersion, request.ExpectedRowVersion);
            var oldLines = await Db.ExpenseBudgetLines.AsNoTracking().Where(x => x.TenantId == tenant && x.BudgetId == budget.Id)
                .OrderBy(x => x.CategoryId).ThenBy(x => x.CentreId).Select(x => new { x.CategoryId, x.CentreId, x.BudgetAmount }).ToListAsync(ct);
            var snapshot = JsonSerializer.Serialize(new { budget.RevisionNumber, budget.Status, budget.ApprovedBy, Lines = oldLines });
            if (budget.Status == ExpenseBudgetStatus.Approved || budget.RevisionNumber > 1)
                Db.ExpenseBudgetRevisions.Add(new ExpenseBudgetRevision { TenantId = tenant, BudgetId = budget.Id,
                    RevisionNumber = budget.RevisionNumber, SnapshotJson = snapshot, Reason = reason, ChangedBy = actor });
            budget.RevisionNumber++; budget.Status = ExpenseBudgetStatus.Draft; budget.ApprovedBy = null; budget.ApprovedAtUtc = null; Touch(budget);
            var remove = await Db.ExpenseBudgetLines.Where(x => x.TenantId == tenant && x.BudgetId == budget.Id).ToListAsync(ct); Db.ExpenseBudgetLines.RemoveRange(remove);
        }
        foreach (var line in request.Lines) Db.ExpenseBudgetLines.Add(new ExpenseBudgetLine
        { TenantId = tenant, BudgetId = budget.Id, CategoryId = line.CategoryId, CentreId = line.CentreId, BudgetAmount = line.BudgetAmount });
        AddAudit(tenant, "ExpenseBudget", budget.Id, "DraftRevisionCreated", actor, $"period={request.Year}-{request.Month:D2}; revision={budget.RevisionNumber}; reason={reason}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await BudgetDetailsAsync(tenant, budget, ct);
    }

    public async Task<ExpenseBudgetDetails> ApproveBudgetAsync(Guid id, string reason, string expectedRowVersion, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesManageBudget, ct); var actor = RequireUserId();
        reason = CleanRequired(reason, "Budget approval reason", 500, 3);
        var budget = await Db.ExpenseBudgets.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Budget not found.");
        CheckVersion(budget.RowVersion, expectedRowVersion);
        if (budget.Status != ExpenseBudgetStatus.Draft) throw new OperationalOperationException("Only a draft budget can be approved.");
        if (TenantContext.IsManager && !TenantContext.IsOwner)
        {
            var allowed = await AssignedManagerCentresAsync(tenant, ct);
            var containsUnassigned = await Db.ExpenseBudgetLines.AnyAsync(x => x.TenantId == tenant && x.BudgetId == budget.Id
                && (!x.CentreId.HasValue || !allowed.Contains(x.CentreId.Value)), ct);
            if (containsUnassigned) throw new UnauthorizedAccessException("This budget contains dairy-wide or unassigned centre lines; only the Owner can approve it.");
        }
        var lines = await Db.ExpenseBudgetLines.AsNoTracking().Where(x => x.TenantId == tenant && x.BudgetId == budget.Id)
            .OrderBy(x => x.CategoryId).ThenBy(x => x.CentreId).Select(x => new { x.CategoryId, x.CentreId, x.BudgetAmount }).ToListAsync(ct);
        budget.Status = ExpenseBudgetStatus.Approved; budget.ApprovedBy = actor; budget.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(budget);
        AddAudit(tenant, "ExpenseBudget", budget.Id, "Approved", actor, reason); await Db.SaveChangesAsync(ct);
        return await BudgetDetailsAsync(tenant, budget, ct);
    }

    private async Task<ExpenseBudgetDetails> BudgetDetailsAsync(Guid tenant, ExpenseBudget budget, CancellationToken ct)
    {
        var lines = await Db.ExpenseBudgetLines.AsNoTracking().Where(x => x.TenantId == tenant && x.BudgetId == budget.Id).OrderBy(x => x.CategoryId).ThenBy(x => x.CentreId).ToListAsync(ct);
        if (TenantContext.IsManager && !TenantContext.IsOwner)
        {
            var assigned = await AssignedManagerCentresAsync(tenant, ct);
            lines = lines.Where(x => x.CentreId.HasValue && assigned.Contains(x.CentreId.Value)).ToList();
        }
        var categories = await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant && lines.Select(l => l.CategoryId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var centreIds = lines.Where(l => l.CentreId.HasValue).Select(l => l.CentreId!.Value).Distinct().ToArray();
        var centres = centreIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.ChillingCentres.AsNoTracking()
            .Where(x => x.TenantId == tenant && centreIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.CentreCode, ct);
        var first = new DateOnly(budget.Year, budget.Month, 1); var last = first.AddMonths(1).AddDays(-1);
        var actuals = await GetPeriodAllocationTotalsAsync(tenant, first, last, ct);
        var result = new List<ExpenseBudgetLineDetails>();
        foreach (var line in lines)
        {
            var approved = actuals.Where(x => x.CategoryId == line.CategoryId && (!line.CentreId.HasValue || x.CentreId == line.CentreId) && x.Status == DairyExpenseStatus.Approved).Sum(x => x.Amount);
            var pending = actuals.Where(x => x.CategoryId == line.CategoryId && (!line.CentreId.HasValue || x.CentreId == line.CentreId) && x.Status == DairyExpenseStatus.PendingApproval).Sum(x => x.Amount);
            result.Add(new(line.Id, line.CategoryId, categories.GetValueOrDefault(line.CategoryId) ?? "", line.CentreId,
                line.CentreId.HasValue ? centres.GetValueOrDefault(line.CentreId.Value) : null, line.BudgetAmount, approved, pending,
                line.BudgetAmount - approved - pending, approved - line.BudgetAmount));
        }
        return new(budget.Id, budget.Year, budget.Month, budget.Status, budget.RevisionNumber, Version(budget.RowVersion), result);
    }

    private sealed record PeriodAllocation(Guid ExpenseId, Guid CategoryId, Guid? CentreId, DairyExpenseStatus Status, decimal Amount);
    private async Task<List<PeriodAllocation>> GetPeriodAllocationTotalsAsync(Guid tenant, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var expenses = await Db.DairyExpenses.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseDate >= from && x.ExpenseDate <= to
            && (x.Status == DairyExpenseStatus.Approved || x.Status == DairyExpenseStatus.PendingApproval)).ToListAsync(ct);
        if (expenses.Count == 0) return [];
        var ids = expenses.Select(x => x.Id).ToArray();
        var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, ids, ct);
        var allocations = await Db.ExpenseAllocations.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.ExpenseId)).ToListAsync(ct);
        var byExpense = allocations.GroupBy(x => x.ExpenseId).ToDictionary(g => g.Key, g => g.ToList());
        var result = new List<PeriodAllocation>();
        foreach (var expense in expenses)
        {
            var rows = byExpense.GetValueOrDefault(expense.Id) ?? [];
            if (rows.Count == 0) continue;
            var amount = expense.TotalAmount + (expense.Status == DairyExpenseStatus.Approved ? adjustments.GetValueOrDefault(expense.Id) : 0m);
            var denominator = rows.Sum(x => x.AllocatedAmount);
            foreach (var allocation in rows)
                result.Add(new(expense.Id, expense.CategoryId, allocation.CentreId, expense.Status,
                    denominator == 0m ? 0m : decimal.Round(amount * allocation.AllocatedAmount / denominator, 2, MidpointRounding.AwayFromZero)));
            // Keep cent rounding deterministic: place any residual on the last allocation.
            var group = result.Where(x => x.ExpenseId == expense.Id).ToList();
            var residual = amount - group.Sum(x => x.Amount);
            if (residual != 0m && group.Count > 0)
            {
                var lastIndex = result.FindLastIndex(x => x.ExpenseId == expense.Id); result[lastIndex] = result[lastIndex] with { Amount = result[lastIndex].Amount + residual };
            }
        }
        return result;
    }

    private async Task<bool> IsExpenseOverBudgetAsync(Guid tenant, DairyExpense expense, CancellationToken ct)
        => await IsAmountOverBudgetAsync(tenant, expense, 0m, ct);

    private async Task<bool> IsAmountOverBudgetAsync(Guid tenant, DairyExpense expense, decimal extra, CancellationToken ct)
    {
        var budget = await Db.ExpenseBudgets.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Year == expense.ExpenseDate.Year && x.Month == expense.ExpenseDate.Month && x.Status == ExpenseBudgetStatus.Approved, ct);
        if (budget is null) return false;
        var lines = await Db.ExpenseBudgetLines.AsNoTracking().Where(x => x.TenantId == tenant && x.BudgetId == budget.Id && x.CategoryId == expense.CategoryId).ToListAsync(ct);
        var assignedCentres = await AssignedManagerCentresAsync(tenant, ct);
        if (TenantContext.IsManager && !TenantContext.IsOwner)
            lines = lines.Where(x => x.CentreId.HasValue && assignedCentres.Contains(x.CentreId.Value)).ToList();
        if (lines.Count == 0) return false;
        var allocations = await Db.ExpenseAllocations.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == expense.Id).ToListAsync(ct);
        if (allocations.Count == 0) return false;
        var totals = await GetPeriodAllocationTotalsAsync(tenant, new DateOnly(budget.Year, budget.Month, 1), new DateOnly(budget.Year, budget.Month, 1).AddMonths(1).AddDays(-1), ct);
        foreach (var allocation in allocations)
        {
            // A centre-specific line takes precedence; otherwise use the category-wide line.
            var line = allocation.CentreId.HasValue ? lines.FirstOrDefault(x => x.CentreId == allocation.CentreId) : null;
            if (!TenantContext.IsManager || TenantContext.IsOwner) line ??= lines.FirstOrDefault(x => x.CentreId == null);
            if (line is null) continue;
            var priorActual = totals.Where(x => x.CategoryId == expense.CategoryId && (!line.CentreId.HasValue || x.CentreId == line.CentreId) && x.Status == DairyExpenseStatus.Approved && x.ExpenseId != expense.Id).Sum(x => x.Amount);
            var priorPending = totals.Where(x => x.CategoryId == expense.CategoryId && (!line.CentreId.HasValue || x.CentreId == line.CentreId) && x.Status == DairyExpenseStatus.PendingApproval && x.ExpenseId != expense.Id).Sum(x => x.Amount);
            var sameBudgetLineAllocations = allocations.Where(x => !line.CentreId.HasValue || x.CentreId == line.CentreId).ToArray();
            if (sameBudgetLineAllocations.Length == 0) continue;
            var allocatedForLine = sameBudgetLineAllocations.Sum(x => x.AllocatedAmount);
            var ratio = expense.TotalAmount == 0 ? 0 : allocatedForLine / expense.TotalAmount;
            var proposed = allocatedForLine + decimal.Round(extra * ratio, 2, MidpointRounding.AwayFromZero);
            if (priorActual + priorPending + proposed > line.BudgetAmount) return true;
        }
        return false;
    }

    private async Task<string?> GetExpenseBudgetSnapshotAsync(Guid tenant, DairyExpense expense, CancellationToken ct)
    {
        var budget = await Db.ExpenseBudgets.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Year == expense.ExpenseDate.Year && x.Month == expense.ExpenseDate.Month && x.Status == ExpenseBudgetStatus.Approved, ct);
        if (budget is null) return null;
        var lines = await Db.ExpenseBudgetLines.AsNoTracking().Where(x => x.TenantId == tenant && x.BudgetId == budget.Id && x.CategoryId == expense.CategoryId).ToListAsync(ct);
        if (TenantContext.IsManager && !TenantContext.IsOwner)
        {
            var assigned = await AssignedManagerCentresAsync(tenant, ct);
            lines = lines.Where(x => x.CentreId.HasValue && assigned.Contains(x.CentreId.Value)).ToList();
        }
        var allocations = await Db.ExpenseAllocations.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == expense.Id).ToListAsync(ct);
        return JsonSerializer.Serialize(new { budget.Id, budget.RevisionNumber, budget.Year, budget.Month,
            Lines = allocations.Select(a => new { a.CentreId, Amount = a.AllocatedAmount,
                Budget = lines.FirstOrDefault(l => l.CentreId == a.CentreId)?.BudgetAmount ?? lines.FirstOrDefault(l => l.CentreId == null)?.BudgetAmount }) });
    }

    private async Task<HashSet<Guid>> GetOverBudgetExpenseIdsAsync(Guid tenant, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var query = await ScopeExpensesToManagerCentresAsync(tenant, Db.DairyExpenses.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.ExpenseDate >= from && x.ExpenseDate <= to && x.Status == DairyExpenseStatus.PendingApproval), ct);
        var expenses = await query.ToListAsync(ct);
        var ids = new HashSet<Guid>();
        foreach (var expense in expenses) if (await IsExpenseOverBudgetAsync(tenant, expense, ct)) ids.Add(expense.Id);
        return ids;
    }

    public async Task<ExpenseReportSummary> GetSummaryReportAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct); ValidateDateRange(from, to);
        if (TenantContext.IsManager && !TenantContext.IsOwner && !centreId.HasValue)
            throw new UnauthorizedAccessException("Managers must choose an assigned centre for expense and cost-per-litre reporting.");
        if (centreId.HasValue && !await Db.ChillingCentres.AnyAsync(x => x.TenantId == tenant && x.Id == centreId, ct)) throw new OperationalOperationException("Centre not found.");
        await EnsureExpenseCentreAccessAsync(tenant, centreId, ct);
        var finalizedSnapshot = await Db.ExpenseReportFinalizations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.FromDate == from && x.ToDate == to && x.CentreId == centreId, ct);
        if (finalizedSnapshot is not null)
            return new(from, to, finalizedSnapshot.ApprovedExpenseAmount, finalizedSnapshot.PaidAmount,
                Math.Max(0m, finalizedSnapshot.ApprovedExpenseAmount - finalizedSnapshot.PaidAmount), finalizedSnapshot.PendingApprovalAmount,
                finalizedSnapshot.EligibleMilkLitres, finalizedSnapshot.ExpensePerLitre, true, finalizedSnapshot.FinalizedAtUtc);
        var expenseQuery = await ScopeExpensesToManagerCentresAsync(tenant,
            Db.DairyExpenses.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseDate >= from && x.ExpenseDate <= to), ct);
        var expenses = await expenseQuery.ToListAsync(ct);
        var expenseIds = expenses.Select(x => x.Id).ToArray(); var payments = await GetNetPaymentsByExpenseAsync(tenant, expenseIds, ct);
        var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, expenseIds, ct);
        var allocations = await Db.ExpenseAllocations.AsNoTracking().Where(x => x.TenantId == tenant && expenseIds.Contains(x.ExpenseId)).ToListAsync(ct);
        decimal AmountFor(DairyExpense e)
        {
            var amount = e.Status == DairyExpenseStatus.Approved ? Math.Max(0m, e.TotalAmount + adjustments.GetValueOrDefault(e.Id)) : e.TotalAmount;
            if (!centreId.HasValue) return amount;
            var own = allocations.Where(a => a.ExpenseId == e.Id).ToList(); var total = own.Sum(a => a.AllocatedAmount);
            return total == 0 ? 0m : decimal.Round(amount * own.Where(a => a.CentreId == centreId).Sum(a => a.AllocatedAmount) / total, 2, MidpointRounding.AwayFromZero);
        }
        var approved = expenses.Where(x => x.Status == DairyExpenseStatus.Approved).Sum(AmountFor);
        var pending = expenses.Where(x => x.Status == DairyExpenseStatus.PendingApproval).Sum(AmountFor);
        var paid = expenses.Where(x => x.Status == DairyExpenseStatus.Approved).Sum(x => centreId.HasValue
            ? (allocations.Where(a => a.ExpenseId == x.Id).Sum(a => a.AllocatedAmount) == 0 ? 0m
                : payments.GetValueOrDefault(x.Id) * allocations.Where(a => a.ExpenseId == x.Id && a.CentreId == centreId).Sum(a => a.AllocatedAmount) / allocations.Where(a => a.ExpenseId == x.Id).Sum(a => a.AllocatedAmount))
            : payments.GetValueOrDefault(x.Id));
        var litres = await EligibleMilkLitresAsync(tenant, from, to, centreId, ct);
        var finalized = await Db.ExpenseReportFinalizations.AsNoTracking().AnyAsync(x => x.TenantId == tenant && x.FromDate == from && x.ToDate == to && x.CentreId == centreId, ct);
        return new(from, to, approved, paid, Math.Max(0m, approved - paid), pending, litres,
            litres > 0 ? decimal.Round(approved / litres, 4, MidpointRounding.AwayFromZero) : null, finalized, DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<ExpenseCategoryReportRow>> GetCategoryReportAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct); ValidateDateRange(from, to);
        var finalizedSnapshot = TenantContext.IsOwner ? await Db.ExpenseReportFinalizations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant
            && x.FromDate == from && x.ToDate == to && x.CentreId == null, ct) : null;
        if (finalizedSnapshot is not null)
        {
            var saved = JsonSerializer.Deserialize<List<ExpenseCategoryReportRow>>(finalizedSnapshot.ReportSnapshotJson);
            if (saved is not null) return saved;
        }
        var categoryQuery = await ScopeExpensesToManagerCentresAsync(tenant, Db.DairyExpenses.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.ExpenseDate >= from && x.ExpenseDate <= to), ct);
        var expenses = await categoryQuery.ToListAsync(ct);
        var ids = expenses.Select(x => x.Id).ToArray(); var paid = await GetNetPaymentsByExpenseAsync(tenant, ids, ct); var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, ids, ct);
        var cats = await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var periodStart = new DateOnly(from.Year, from.Month, 1); var periodEnd = new DateOnly(to.Year, to.Month, 1);
        var budgets = await Db.ExpenseBudgets.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == ExpenseBudgetStatus.Approved
            && (x.Year > periodStart.Year || x.Year == periodStart.Year && x.Month >= periodStart.Month)
            && (x.Year < periodEnd.Year || x.Year == periodEnd.Year && x.Month <= periodEnd.Month)).Select(x => x.Id).ToArrayAsync(ct);
        var assignedCentres = await AssignedManagerCentresAsync(tenant, ct);
        var budgetQuery = Db.ExpenseBudgetLines.AsNoTracking().Where(x => x.TenantId == tenant && budgets.Contains(x.BudgetId));
        if (TenantContext.IsManager && !TenantContext.IsOwner)
            budgetQuery = budgetQuery.Where(x => x.CentreId.HasValue && assignedCentres.Contains(x.CentreId.Value));
        var budgetByCategory = budgets.Length == 0 ? new Dictionary<Guid, decimal>() : await budgetQuery.GroupBy(x => x.CategoryId)
            .Select(g => new { CategoryId = g.Key, Amount = g.Sum(x => x.BudgetAmount) }).ToDictionaryAsync(x => x.CategoryId, x => x.Amount, ct);
        var rows = new List<ExpenseCategoryReportRow>();
        foreach (var g in expenses.GroupBy(x => x.CategoryId))
        {
            var approved = g.Where(x => x.Status == DairyExpenseStatus.Approved).Sum(x => Math.Max(0m, x.TotalAmount + adjustments.GetValueOrDefault(x.Id)));
            var pending = g.Where(x => x.Status == DairyExpenseStatus.PendingApproval).Sum(x => x.TotalAmount);
            var payment = g.Where(x => x.Status == DairyExpenseStatus.Approved).Sum(x => paid.GetValueOrDefault(x.Id));
            var budget = budgetByCategory.GetValueOrDefault(g.Key);
            rows.Add(new(g.Key, cats.GetValueOrDefault(g.Key) ?? "", approved, payment, Math.Max(0m, approved - payment), budget, approved + pending - budget));
        }
        return rows.OrderBy(x => x.Category).ToArray();
    }

    public async Task<byte[]> ExportExpensesCsvAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesExport, ct); ValidateDateRange(from, to);
        var exportQuery = await ScopeExpensesToManagerCentresAsync(tenant,
            Db.DairyExpenses.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseDate >= from && x.ExpenseDate <= to), ct);
        var rows = await exportQuery
            .OrderBy(x => x.ExpenseDate).ThenBy(x => x.ExpenseNumber).ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray(); var paid = await GetNetPaymentsByExpenseAsync(tenant, ids, ct);
        var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, ids, ct);
        var categories = await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant && rows.Select(e => e.CategoryId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var vendors = await Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant && rows.Where(e => e.VendorId.HasValue).Select(e => e.VendorId!.Value).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var csv = new StringBuilder("Expense number,Date,Category,Vendor,Description,Status,Amount before tax,Tax,Gross approved payable,Paid,Outstanding,Currency\r\n");
        foreach (var row in rows)
        {
            var payable = row.Status == DairyExpenseStatus.Approved ? Math.Max(0m, row.TotalAmount + adjustments.GetValueOrDefault(row.Id)) : row.TotalAmount;
            var netPaid = row.Status == DairyExpenseStatus.Approved ? paid.GetValueOrDefault(row.Id) : 0m;
            csv.Append(CsvCell(row.ExpenseNumber)).Append(',').Append(row.ExpenseDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(CsvCell(categories.GetValueOrDefault(row.CategoryId))).Append(',').Append(CsvCell(row.VendorId.HasValue ? vendors.GetValueOrDefault(row.VendorId.Value) : null)).Append(',')
                .Append(CsvCell(row.Description)).Append(',').Append(row.Status).Append(',').Append(row.AmountBeforeTax.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(row.TaxAmount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(payable.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(netPaid.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(Math.Max(0m, payable - netPaid).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(",INR\r\n");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static string CsvCell(string? value)
    {
        var text = value ?? "";
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    public async Task<ExpensePeriodFinalizationDetails> FinalizeReportAsync(FinalizeExpenseReportRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesExport, ct); ValidateDateRange(request.FromDate, request.ToDate);
        if (request.CentreId.HasValue && !await Db.ChillingCentres.AnyAsync(x => x.TenantId == tenant && x.Id == request.CentreId, ct)) throw new OperationalOperationException("Centre not found.");
        if (TenantContext.IsManager && !TenantContext.IsOwner && !request.CentreId.HasValue)
            throw new UnauthorizedAccessException("Managers can finalize reports only for an assigned centre.");
        await EnsureExpenseCentreAccessAsync(tenant, request.CentreId, ct);
        var existing = await Db.ExpenseReportFinalizations.SingleOrDefaultAsync(x => x.TenantId == tenant && x.FromDate == request.FromDate && x.ToDate == request.ToDate && x.CentreId == request.CentreId, ct);
        if (existing is not null) return MapFinalization(existing);
        var summary = await GetSummaryReportAsync(request.FromDate, request.ToDate, request.CentreId, ct);
        var source = await Db.DairyExpenses.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseDate >= request.FromDate && x.ExpenseDate <= request.ToDate)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.Status, x.TotalAmount, x.RowVersion }).ToListAsync(ct);
        var categoryRows = await GetCategoryReportAsync(request.FromDate, request.ToDate, ct);
        var reportSnapshotJson = JsonSerializer.Serialize(categoryRows);
        var content = JsonSerializer.Serialize(new { source, summary.ApprovedExpenses, summary.PaidAmount, summary.PendingApprovalAmount, summary.EligibleMilkLitres, reportSnapshotJson });
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        var row = new ExpenseReportFinalization { TenantId = tenant, FromDate = request.FromDate, ToDate = request.ToDate, CentreId = request.CentreId,
            ApprovedExpenseAmount = summary.ApprovedExpenses, PaidAmount = summary.PaidAmount, PendingApprovalAmount = summary.PendingApprovalAmount,
            EligibleMilkLitres = summary.EligibleMilkLitres, ExpensePerLitre = summary.ExpensePerLitre, ReportSnapshotJson = reportSnapshotJson,
            SourceHash = hash, FinalizedBy = RequireUserId() };
        Db.ExpenseReportFinalizations.Add(row); AddAudit(tenant, "ExpenseReport", row.Id, "Finalized", row.FinalizedBy, $"{request.FromDate}..{request.ToDate}; sha256={hash}.");
        try { await Db.SaveChangesAsync(ct); } catch (DbUpdateException) { Db.Entry(row).State = EntityState.Detached; existing = await Db.ExpenseReportFinalizations.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.FromDate == request.FromDate && x.ToDate == request.ToDate && x.CentreId == request.CentreId, ct); return MapFinalization(existing); }
        return MapFinalization(row);
    }

    private async Task<decimal> EligibleMilkLitresAsync(Guid tenant, DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct)
    {
        var latest = Db.MilkQualityDecisions.AsNoTracking().Where(d => d.TenantId == tenant && d.AcceptedQuantityLitres > 0
            && !Db.MilkQualityDecisions.Any(later => later.TenantId == tenant && later.MilkCollectionId == d.MilkCollectionId && later.SequenceNumber > d.SequenceNumber));
        if (!centreId.HasValue)
            return await (from decision in latest join collection in Db.MilkCollections.AsNoTracking() on new { decision.TenantId, decision.MilkCollectionId } equals new { collection.TenantId, MilkCollectionId = collection.Id }
                          where collection.CollectionDate >= @from && collection.CollectionDate <= to select decision.AcceptedQuantityLitres).SumAsync(ct);
        var collectionIds = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant && x.QualityDecisionId.HasValue
                && Db.MilkReceipts.Any(r => r.TenantId == tenant && r.Id == x.ReceiptId && r.CentreId == centreId)
                && latest.Any(d => d.TenantId == tenant && d.Id == x.QualityDecisionId.Value))
            .Select(x => new { DecisionId = x.QualityDecisionId!.Value, x.MilkCollectionId, x.AcceptedQuantityLitres }).ToListAsync(ct);
        // A collection can be split over receipt lines; quality decisions are immutable and each line is counted once per centre.
        var decisionsById = await latest.Where(d => collectionIds.Select(x => x.DecisionId).Contains(d.Id)).ToDictionaryAsync(x => x.Id, ct);
        return collectionIds.GroupBy(x => x.DecisionId).Sum(g => Math.Min(decisionsById[g.Key].AcceptedQuantityLitres, g.Sum(x => x.AcceptedQuantityLitres)));
    }

    private static ExpensePeriodFinalizationDetails MapFinalization(ExpenseReportFinalization row) => new(row.Id, row.FromDate, row.ToDate,
        row.CentreId, row.ApprovedExpenseAmount, row.PaidAmount, row.PendingApprovalAmount, row.EligibleMilkLitres, row.ExpensePerLitre,
        row.SourceHash, row.FinalizedBy, row.FinalizedAtUtc);
    private static void ValidateDateRange(DateOnly from, DateOnly to) { if (to < from) throw new OperationalOperationException("End date must be on or after start date."); }
    private static void ValidatePeriod(int year, int month) { if (year is < 2000 or > 2200 || month is < 1 or > 12) throw new OperationalOperationException("Choose a valid budget year and month."); }
}
