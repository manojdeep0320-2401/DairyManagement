using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class ExpenseManagementFeatureTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task Expense_approval_partial_payments_and_reversal_preserve_separate_history()
    {
        await using var fixture = await IdentityFixture.CreateAsync(); fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture); var category = (await service.GetCategoriesAsync(Ct)).First();
        var request = new CreateDairyExpenseRequest(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), category.Id, null,
            "Fuel for route collection", 100m, 10m, [new(null, null, null, 110m)]);
        var draft = await service.CreateExpenseAsync(request, Ct);
        var retry = await service.CreateExpenseAsync(request, Ct);
        Assert.Equal(draft.Id, retry.Id);
        Assert.Equal(DairyExpenseStatus.Draft, draft.Status);
        Assert.Equal(110m, draft.TotalAmount);

        var pending = await service.SubmitExpenseAsync(draft.Id, new(draft.RowVersion!), Ct);
        Assert.Equal(DairyExpenseStatus.PendingApproval, pending.Status);
        var secondOwner = await fixture.CreateUserAsync("second-owner@example.test", DairyManagement.Core.Security.DairyRoles.Owner, fixture.Tenant.Id);
        fixture.TenantContext.UserId = secondOwner.Id;
        var approved = await service.ApproveExpenseAsync(draft.Id, new("Reviewed invoice", pending.RowVersion!), Ct);
        Assert.Equal(DairyExpenseStatus.Approved, approved.Status);

        var first = await service.RecordPaymentAsync(draft.Id, new(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), 30m,
            ExpensePaymentMethod.Upi, "UPI-001"), Ct);
        Assert.Equal(30m, first.Amount);
        await service.RecordPaymentAsync(draft.Id, new(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), 80m,
            ExpensePaymentMethod.BankTransfer, "BANK-001"), Ct);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordPaymentAsync(draft.Id,
            new(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), 0.01m, ExpensePaymentMethod.Cash, null), Ct));

        var reversed = await service.ReversePaymentAsync(first.Id, new(Guid.NewGuid(), 10m, "Duplicate bank credit correction"), Ct);
        Assert.Equal(10m, reversed.ReversedAmount);
        var final = await service.GetExpenseAsync(draft.Id, Ct);
        Assert.NotNull(final);
        Assert.Equal(100m, final!.PaidAmount);
        Assert.Equal(10m, final.OutstandingAmount);
        Assert.Equal(2, final.Payments.Count);
        Assert.Equal(2, final.ApprovalHistory.Count);
    }

    [Fact]
    public async Task Approved_budget_warning_is_rechecked_when_expense_is_approved()
    {
        await using var fixture = await IdentityFixture.CreateAsync(); fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture); var category = (await service.GetCategoriesAsync(Ct)).First();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var budget = await service.CreateOrReviseBudgetAsync(new(today.Year, today.Month,
            [new ExpenseBudgetLineRequest(category.Id, null, 50m)], "Initial monthly limit"), Ct);
        budget = await service.ApproveBudgetAsync(budget.Id, "Approved monthly operations budget", budget.RowVersion, Ct);
        var row = await service.CreateExpenseAsync(new(Guid.NewGuid(), today, category.Id, null, "Unexpected repair", 100m, 0m,
            [new(null, null, null, 100m)]), Ct);
        var pending = await service.SubmitExpenseAsync(row.Id, new(row.RowVersion!), Ct);
        var otherOwner = await fixture.CreateUserAsync("reviewer@example.test", DairyManagement.Core.Security.DairyRoles.Owner, fixture.Tenant.Id);
        fixture.TenantContext.UserId = otherOwner.Id;
        var approved = await service.ApproveExpenseAsync(row.Id, new("Owner approved emergency overage", pending.RowVersion!), Ct);
        Assert.Equal(DairyExpenseStatus.Approved, approved.Status);
        Assert.Contains(approved.ApprovalHistory, x => x.ToStatus == DairyExpenseStatus.Approved && x.WasOverBudget);
    }

    [Fact]
    public async Task Recurring_schedule_generates_one_draft_per_due_occurrence_and_retry_is_idempotent()
    {
        await using var fixture = await IdentityFixture.CreateAsync(); fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture); var category = (await service.GetCategoriesAsync(Ct)).First();
        var today = DateOnly.FromDateTime(DateTime.Today);
        await service.CreateRecurringScheduleAsync(new("Internet", ExpenseScheduleFrequency.Monthly, 1, today.Day, today, null,
            category.Id, null, 100m, 18m, "Monthly internet", null, null, null), Ct);
        var count = await service.GenerateDueRecurringDraftsAsync(Ct);
        var retry = await service.GenerateDueRecurringDraftsAsync(Ct);
        Assert.Equal(1, count);
        Assert.Equal(0, retry);
        var generated = await fixture.Db.DairyExpenses.Where(x => x.SourceType == "Recurring").ToListAsync(Ct);
        var expense = Assert.Single(generated);
        Assert.Equal(DairyExpenseStatus.Draft, expense.Status);
        Assert.Equal(today, expense.RecurringOccurrenceDate);
        Assert.Equal(1, await fixture.Db.RecurringExpenseOccurrences.CountAsync(Ct));
    }

    [Fact]
    public async Task Manager_expense_access_is_limited_to_assigned_centres()
    {
        await using var fixture = await IdentityFixture.CreateAsync(); fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture); var category = (await service.GetCategoriesAsync(Ct)).First();
        var first = new ChillingCentre { TenantId = fixture.Tenant.Id, CentreCode = "CENTRE-A", CentreName = "Assigned Centre", CreatedBy = fixture.TenantContext.UserId! };
        var second = new ChillingCentre { TenantId = fixture.Tenant.Id, CentreCode = "CENTRE-B", CentreName = "Other Centre", CreatedBy = fixture.TenantContext.UserId! };
        fixture.Db.ChillingCentres.AddRange(first, second); await fixture.Db.SaveChangesAsync(Ct);
        var manager = await fixture.CreateUserAsync("expenses-manager@example.test", DairyManagement.Core.Security.DairyRoles.Manager, fixture.Tenant.Id);
        fixture.Db.ChillingCentreUserAssignments.Add(new ChillingCentreUserAssignment { TenantId = fixture.Tenant.Id, ChillingCentreId = first.Id,
            UserId = manager.Id, AssignmentType = ChillingCentreAssignmentType.Manager, AssignedBy = fixture.TenantContext.UserId! });
        foreach (var permission in new[] { TenantMilkCollectionPermission.ExpensesCreate, TenantMilkCollectionPermission.ExpensesView })
            fixture.Db.TenantUserPermissionGrants.Add(new TenantUserPermissionGrant { TenantId = fixture.Tenant.Id, UserId = manager.Id,
                Permission = permission, GrantedAtUtc = DateTimeOffset.UtcNow, GrantedBy = fixture.TenantContext.UserId! });
        await fixture.Db.SaveChangesAsync(Ct);
        fixture.TenantContext.IsOwner = false; fixture.TenantContext.IsManager = true; fixture.TenantContext.UserId = manager.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateExpenseAsync(new(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today),
            category.Id, null, "Out of scope", 20m, 0m, [new(second.Id, null, null, 20m)]), Ct));
        var allowed = await service.CreateExpenseAsync(new(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today),
            category.Id, null, "Assigned centre expense", 20m, 0m, [new(first.Id, null, null, 20m)]), Ct);
        var page = await service.SearchExpensesAsync(null, null, null, null, null, null, null, null, 1, 25, Ct);
        Assert.Contains(page.Items, x => x.Id == allowed.Id);
        Assert.DoesNotContain(page.Items, x => x.CentreId == second.Id);
    }

    private static ExpenseManagementService NewService(IdentityFixture fixture)
        => new(fixture.Db, fixture.TenantContext, new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext),
            new MemoryDocumentStorage(), new CleanScanner());

    private sealed class MemoryDocumentStorage : IExpenseDocumentStorage
    {
        public Task<string> StoreAsync(Guid tenantId, Guid expenseId, Guid attachmentId, Stream content, CancellationToken ct)
            => Task.FromResult($"{tenantId:N}/{expenseId:N}/{attachmentId:N}");
        public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct) => Task.FromResult<Stream?>(null);
    }

    private sealed class CleanScanner : IExpenseMalwareScanner
    {
        public Task<ExpenseDocumentScanStatus> ScanAsync(Stream content, CancellationToken ct) => Task.FromResult(ExpenseDocumentScanStatus.Clean);
    }
}
