using System.Data;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ExpenseManagementService
{
    public async Task<DairyExpenseDetails> CreateExpenseAsync(CreateDairyExpenseRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct);
        var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("An idempotency key is required.");
        ValidateMoney(request.AmountBeforeTax, "Expense amount"); ValidateMoney(request.TaxAmount, "Tax amount", true);
        var total = request.AmountBeforeTax + request.TaxAmount; ValidateMoney(total, "Gross amount");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) { await tx.CommitAsync(ct); return await GetDetailsAsync(tenant, existing, ct); }
        await ValidateExpenseReferencesAsync(tenant, request.CategoryId, request.VendorId, request.Allocations, total, ct);
        var codes = new TenantCodeGenerator(Db);
        var row = new DairyExpense
        {
            TenantId = tenant, ExpenseNumber = await codes.NextAsync(tenant, "DairyExpense", "EXP-", ct), ExpenseDate = request.ExpenseDate,
            CategoryId = request.CategoryId, VendorId = request.VendorId, Description = CleanOptional(request.Description),
            AmountBeforeTax = request.AmountBeforeTax, TaxAmount = request.TaxAmount, TotalAmount = total,
            Status = DairyExpenseStatus.Draft, IdempotencyKey = request.IdempotencyKey, SourceType = "Manual", CreatedBy = actor
        };
        Touch(row); Db.DairyExpenses.Add(row);
        AddAllocations(tenant, row.Id, request.Allocations);
        AddAudit(tenant, "DairyExpense", row.Id, "Created", actor, $"{row.ExpenseNumber}; gross={total}; date={row.ExpenseDate}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return await GetDetailsAsync(tenant, row, ct);
    }

    public async Task<DairyExpenseDetails> UpdateDraftExpenseAsync(Guid id, UpdateDairyExpenseRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesEditDraft, ct); var actor = RequireUserId();
        ValidateMoney(request.AmountBeforeTax, "Expense amount"); ValidateMoney(request.TaxAmount, "Tax amount", true);
        var total = request.AmountBeforeTax + request.TaxAmount; ValidateMoney(total, "Gross amount");
        var row = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Expense not found.");
        await EnsureExpenseAccessAsync(tenant, row.Id, ct);
        CheckVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != DairyExpenseStatus.Draft) throw new OperationalOperationException("Only a draft expense can be edited. Use a correction request after approval.");
        await ValidateExpenseReferencesAsync(tenant, request.CategoryId, request.VendorId, request.Allocations, total, ct);
        row.ExpenseDate = request.ExpenseDate; row.CategoryId = request.CategoryId; row.VendorId = request.VendorId;
        row.Description = CleanOptional(request.Description); row.AmountBeforeTax = request.AmountBeforeTax; row.TaxAmount = request.TaxAmount;
        row.TotalAmount = total; row.UpdatedBy = actor; row.UpdatedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        var old = await Db.ExpenseAllocations.Where(x => x.TenantId == tenant && x.ExpenseId == row.Id).ToListAsync(ct);
        Db.ExpenseAllocations.RemoveRange(old); AddAllocations(tenant, row.Id, request.Allocations);
        AddAudit(tenant, "DairyExpense", row.Id, "DraftUpdated", actor, $"gross={total}; date={row.ExpenseDate}.");
        await Db.SaveChangesAsync(ct); return await GetDetailsAsync(tenant, row, ct);
    }

    public async Task<DairyExpenseDetails> SubmitExpenseAsync(Guid id, SubmitExpenseRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesSubmit, ct); var actor = RequireUserId();
        var row = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Expense not found.");
        await EnsureExpenseAccessAsync(tenant, row.Id, ct);
        CheckVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != DairyExpenseStatus.Draft) throw new OperationalOperationException("Only a draft expense can be submitted.");
        await EnsureReceiptRequirementAsync(tenant, row, ct);
        var wasOverBudget = await IsExpenseOverBudgetAsync(tenant, row, ct);
        var snapshot = await GetExpenseBudgetSnapshotAsync(tenant, row, ct);
        row.Status = DairyExpenseStatus.PendingApproval; row.UpdatedBy = actor; row.UpdatedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        Db.ExpenseApprovalHistories.Add(new ExpenseApprovalHistory
        {
            TenantId = tenant, ExpenseId = row.Id, FromStatus = DairyExpenseStatus.Draft, ToStatus = DairyExpenseStatus.PendingApproval,
            WasOverBudget = wasOverBudget, BudgetSnapshotJson = snapshot, PerformedBy = actor
        });
        AddAudit(tenant, "DairyExpense", row.Id, "Submitted", actor, $"overBudgetWarning={wasOverBudget}.");
        await Db.SaveChangesAsync(ct); return await GetDetailsAsync(tenant, row, ct);
    }

    public async Task<DairyExpenseDetails> ApproveExpenseAsync(Guid id, ApproveExpenseRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesApprove, ct);
        if (TenantContext.IsManager && !TenantContext.IsOwner && !await _permissions.HasAsync(TenantMilkCollectionPermission.ExpensesApprove, ct))
            throw new UnauthorizedAccessException("Managers require Expenses.Approve permission.");
        var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var row = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Expense not found.");
        await EnsureExpenseAccessAsync(tenant, row.Id, ct);
        CheckVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != DairyExpenseStatus.PendingApproval) throw new OperationalOperationException("Only a pending expense can be approved.");
        if (Db.Database.IsSqlServer())
        {
            // Serialize approvals for the period so concurrent approvals cannot both consume the same budget balance.
            _ = await Db.ExpenseBudgets.FromSqlInterpolated($"SELECT * FROM [ExpenseBudgets] WITH (UPDLOCK, HOLDLOCK) WHERE [TenantId] = {tenant} AND [Year] = {row.ExpenseDate.Year} AND [Month] = {row.ExpenseDate.Month}").AsNoTracking().FirstOrDefaultAsync(ct);
        }
        if (row.CreatedBy == actor && !(await GetOrCreateSettingsAsync(tenant, ct)).AllowSelfApproval)
            throw new UnauthorizedAccessException("Tenant policy does not allow users to approve their own expenses.");
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        if (TenantContext.IsManager && !TenantContext.IsOwner
            && (!settings.ManagerApprovalLimit.HasValue || row.TotalAmount > settings.ManagerApprovalLimit.Value))
            throw new UnauthorizedAccessException("This expense is above the manager approval limit. Ask the dairy Owner to approve it.");
        await EnsureReceiptRequirementAsync(tenant, row, ct);
        var overBudget = await IsExpenseOverBudgetAsync(tenant, row, ct);
        if (overBudget && !TenantContext.IsOwner && !await _permissions.HasAsync(TenantMilkCollectionPermission.ExpensesApproveOverBudget, ct))
            throw new UnauthorizedAccessException("This expense is over budget. Owner approval or Expenses.ApproveOverBudget permission is required.");
        var reason = CleanOptional(request.Reason);
        if (overBudget && string.IsNullOrWhiteSpace(reason)) throw new OperationalOperationException("An over-budget approval reason is required.");
        var snapshot = await GetExpenseBudgetSnapshotAsync(tenant, row, ct);
        row.Status = DairyExpenseStatus.Approved; row.ApprovedBudgetSnapshotJson = snapshot; row.UpdatedBy = actor; row.UpdatedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        Db.ExpenseApprovalHistories.Add(new ExpenseApprovalHistory
        {
            TenantId = tenant, ExpenseId = row.Id, FromStatus = DairyExpenseStatus.PendingApproval, ToStatus = DairyExpenseStatus.Approved,
            Reason = reason, WasOverBudget = overBudget, BudgetSnapshotJson = snapshot, PerformedBy = actor
        });
        AddAudit(tenant, "DairyExpense", row.Id, "Approved", actor, $"overBudget={overBudget}; reason={reason}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await GetDetailsAsync(tenant, row, ct);
    }

    public async Task<DairyExpenseDetails> RejectExpenseAsync(Guid id, RejectExpenseRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesApprove, ct); var actor = RequireUserId();
        var reason = CleanRequired(request.Reason, "Rejection reason", 500, 3);
        var row = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Expense not found.");
        await EnsureExpenseAccessAsync(tenant, row.Id, ct);
        CheckVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != DairyExpenseStatus.PendingApproval) throw new OperationalOperationException("Only a pending expense can be rejected.");
        row.Status = DairyExpenseStatus.Rejected; row.UpdatedBy = actor; row.UpdatedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        Db.ExpenseApprovalHistories.Add(new ExpenseApprovalHistory
        {
            TenantId = tenant, ExpenseId = row.Id, FromStatus = DairyExpenseStatus.PendingApproval, ToStatus = DairyExpenseStatus.Rejected,
            Reason = reason, PerformedBy = actor
        });
        AddAudit(tenant, "DairyExpense", row.Id, "Rejected", actor, reason); await Db.SaveChangesAsync(ct);
        return await GetDetailsAsync(tenant, row, ct);
    }

    private async Task ValidateExpenseReferencesAsync(Guid tenant, Guid categoryId, Guid? vendorId,
        IReadOnlyList<ExpenseAllocationRequest> allocations, decimal gross, CancellationToken ct)
    {
        if (!await Db.ExpenseCategories.AnyAsync(x => x.TenantId == tenant && x.Id == categoryId && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active expense category from this dairy.");
        if (vendorId.HasValue && !await Db.InventorySuppliers.AnyAsync(x => x.TenantId == tenant && x.Id == vendorId && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active vendor from this dairy.");
        if (allocations is null || allocations.Count == 0) throw new OperationalOperationException("Add at least one expense allocation.");
        if (allocations.Any(x => x.CentreId == Guid.Empty || x.RouteId == Guid.Empty || x.VehicleId == Guid.Empty))
            throw new OperationalOperationException("Allocation IDs cannot be empty GUIDs.");
        foreach (var a in allocations) ValidateMoney(a.AllocatedAmount, "Allocation amount");
        if (allocations.Sum(x => x.AllocatedAmount) != gross) throw new OperationalOperationException("Allocation amounts must add up exactly to the gross expense amount, including tax.");
        if (allocations.GroupBy(x => (x.CentreId, x.RouteId, x.VehicleId)).Any(g => g.Count() > 1)) throw new OperationalOperationException("Duplicate allocation rows are not allowed.");
        if (allocations.Count > 1 && allocations.Any(x => !x.CentreId.HasValue && !x.RouteId.HasValue && !x.VehicleId.HasValue))
            throw new OperationalOperationException("A shared overhead allocation cannot be combined with other allocation rows.");
        var centres = allocations.Where(x => x.CentreId.HasValue).Select(x => x.CentreId!.Value).Distinct().ToArray();
        var routes = allocations.Where(x => x.RouteId.HasValue).Select(x => x.RouteId!.Value).Distinct().ToArray();
        var vehicles = allocations.Where(x => x.VehicleId.HasValue).Select(x => x.VehicleId!.Value).Distinct().ToArray();
        if (centres.Length > 0 && await Db.ChillingCentres.CountAsync(x => x.TenantId == tenant && centres.Contains(x.Id), ct) != centres.Length) throw new OperationalOperationException("One or more centres do not belong to this dairy.");
        if (routes.Length > 0 && await Db.CollectionRoutes.CountAsync(x => x.TenantId == tenant && routes.Contains(x.Id), ct) != routes.Length) throw new OperationalOperationException("One or more routes do not belong to this dairy.");
        if (vehicles.Length > 0 && await Db.ExpenseVehicles.CountAsync(x => x.TenantId == tenant && vehicles.Contains(x.Id), ct) != vehicles.Length) throw new OperationalOperationException("One or more vehicles do not belong to this dairy.");
        foreach (var centre in centres) await EnsureExpenseCentreAccessAsync(tenant, centre, ct);
    }

    private void AddAllocations(Guid tenant, Guid expenseId, IReadOnlyList<ExpenseAllocationRequest> allocations)
    {
        foreach (var allocation in allocations) Db.ExpenseAllocations.Add(new ExpenseAllocation
        {
            TenantId = tenant, ExpenseId = expenseId, CentreId = allocation.CentreId, RouteId = allocation.RouteId,
            VehicleId = allocation.VehicleId, AllocatedAmount = allocation.AllocatedAmount
        });
    }

    private async Task EnsureReceiptRequirementAsync(Guid tenant, DairyExpense expense, CancellationToken ct)
    {
        var policy = await Db.ExpenseReceiptPolicies.AsNoTracking().Where(x => x.TenantId == tenant
                && x.EffectiveFrom <= expense.ExpenseDate && (x.EffectiveTo == null || x.EffectiveTo >= expense.ExpenseDate)
                && (x.CategoryId == expense.CategoryId || x.CategoryId == null))
            .OrderByDescending(x => x.CategoryId.HasValue).ThenByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct);
        if (policy is null || (!policy.AlwaysRequireReceipt && (!policy.ReceiptRequiredAtOrAboveAmount.HasValue || expense.TotalAmount < policy.ReceiptRequiredAtOrAboveAmount.Value))) return;
        var hasClean = await Db.ExpenseAttachments.AnyAsync(x => x.TenantId == tenant && x.ExpenseId == expense.Id && x.ScanStatus == ExpenseDocumentScanStatus.Clean, ct);
        if (!hasClean) throw new OperationalOperationException("A clean scanned receipt/invoice is required by the current receipt policy before submission or approval.");
    }
}
