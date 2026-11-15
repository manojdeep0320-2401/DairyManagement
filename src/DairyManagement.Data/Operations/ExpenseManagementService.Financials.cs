using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ExpenseManagementService
{
    public async Task<ExpensePaymentDetails> RecordPaymentAsync(Guid expenseId, RecordExpensePaymentRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesRecordPayment, ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("An idempotency key is required.");
        ValidateMoney(request.Amount, "Payment amount");
        if (!Enum.IsDefined(request.Method)) throw new OperationalOperationException("Choose a supported payment method.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var previous = await Db.ExpensePayments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (previous is not null)
        {
            if (previous.ExpenseId != expenseId) throw new OperationalOperationException("This payment idempotency key was already used for another expense.");
            await tx.CommitAsync(ct); return await PaymentDetailsAsync(tenant, previous, ct);
        }
        var expense = await LockExpenseAsync(tenant, expenseId, ct);
        await EnsureExpenseAccessAsync(tenant, expense.Id, ct);
        if (expense.Status != DairyExpenseStatus.Approved) throw new OperationalOperationException("Payments can only be recorded against an approved expense.");
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        var reference = CleanOptional(request.PaymentReference);
        if (settings.RequirePaymentReference && string.IsNullOrWhiteSpace(reference)) throw new OperationalOperationException("A payment reference is required by tenant settings.");
        var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, [expense.Id], ct);
        var payable = Math.Max(0m, expense.TotalAmount + adjustments.GetValueOrDefault(expense.Id));
        var netPaid = await NetPaymentsAsync(tenant, expense.Id, ct);
        if (request.Amount > payable - netPaid) throw new OperationalOperationException($"Payment exceeds the outstanding amount of {payable - netPaid:0.00}.");
        var payment = new ExpensePayment { TenantId = tenant, ExpenseId = expenseId, IdempotencyKey = request.IdempotencyKey,
            PaymentDate = request.PaymentDate, Amount = request.Amount, Method = request.Method,
            PaymentReference = reference, RecordedBy = actor };
        Touch(payment); Db.ExpensePayments.Add(payment); AddAudit(tenant, "ExpensePayment", payment.Id, "Recorded", actor,
            $"expense={expense.ExpenseNumber}; amount={payment.Amount}; method={payment.Method}; date={payment.PaymentDate}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await PaymentDetailsAsync(tenant, payment, ct);
    }

    public async Task<ExpensePaymentDetails> ReversePaymentAsync(Guid paymentId, ReverseExpensePaymentRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesReverse, ct); var actor = RequireUserId();
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("An idempotency key is required.");
        ValidateMoney(request.Amount, "Reversal amount"); var reason = CleanRequired(request.Reason, "Reversal reason", 500, 3);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var prior = await Db.ExpensePaymentReversals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (prior.PaymentId != paymentId) throw new OperationalOperationException("This reversal idempotency key was already used for another payment.");
            var samePayment = await Db.ExpensePayments.SingleAsync(x => x.TenantId == tenant && x.Id == paymentId, ct);
            await tx.CommitAsync(ct); return await PaymentDetailsAsync(tenant, samePayment, ct);
        }
        var payment = await Db.ExpensePayments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == paymentId, ct)
            ?? throw new OperationalOperationException("Payment not found.");
        var paymentExpense = await LockExpenseAsync(tenant, payment.ExpenseId, ct);
        await EnsureExpenseAccessAsync(tenant, paymentExpense.Id, ct);
        var reversed = await Db.ExpensePaymentReversals.Where(x => x.TenantId == tenant && x.PaymentId == payment.Id).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (request.Amount > payment.Amount - reversed) throw new OperationalOperationException($"Reversal exceeds the remaining reversible payment amount of {payment.Amount - reversed:0.00}.");
        var reversal = new ExpensePaymentReversal { TenantId = tenant, PaymentId = payment.Id, IdempotencyKey = request.IdempotencyKey,
            Amount = request.Amount, Reason = reason, ReversedBy = actor };
        Db.ExpensePaymentReversals.Add(reversal);
        AddAudit(tenant, "ExpensePayment", payment.Id, "PartiallyReversed", actor, $"amount={request.Amount}; reason={reason}.");
        await RecordSecuritySignalAsync("Payment.Reversed", tenant, actor, SecuritySeverity.High, actor, ct);
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await PaymentDetailsAsync(tenant, payment, ct);
    }

    public async Task<ExpenseAdjustmentDetails> CreateAdjustmentAsync(Guid expenseId, CreateExpenseAdjustmentRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesEditDraft, ct); var actor = RequireUserId();
        ValidateMoney(request.Amount, "Adjustment amount"); var reason = CleanRequired(request.Reason, "Adjustment reason", 500, 3);
        if (!Enum.IsDefined(request.Kind)) throw new OperationalOperationException("Choose a valid correction type.");
        var expense = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == expenseId, ct)
            ?? throw new OperationalOperationException("Expense not found.");
        await EnsureExpenseAccessAsync(tenant, expense.Id, ct);
        if (expense.Status != DairyExpenseStatus.Approved) throw new OperationalOperationException("Only approved expenses can be corrected with an adjustment.");
        var row = new ExpenseAdjustment { TenantId = tenant, ExpenseId = expense.Id, Kind = request.Kind, Amount = request.Amount,
            Reason = reason, RequestedBy = actor };
        Touch(row); Db.ExpenseAdjustments.Add(row); AddAudit(tenant, "ExpenseAdjustment", row.Id, "Requested", actor,
            $"expense={expense.ExpenseNumber}; kind={row.Kind}; amount={row.Amount}; reason={reason}.");
        await Db.SaveChangesAsync(ct); return MapAdjustment(row);
    }

    public async Task<ExpenseAdjustmentDetails> ReviewAdjustmentAsync(Guid id, ReviewExpenseAdjustmentRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesApprove, ct); var actor = RequireUserId();
        var reason = CleanRequired(request.Reason, "Review reason", 500, 3);
        var adjustment = await Db.ExpenseAdjustments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Expense adjustment not found.");
        CheckVersion(adjustment.RowVersion, request.ExpectedRowVersion);
        if (adjustment.Status != ExpenseAdjustmentStatus.PendingApproval) throw new OperationalOperationException("This adjustment has already been reviewed.");
        var expense = await LockExpenseAsync(tenant, adjustment.ExpenseId, ct);
        await EnsureExpenseAccessAsync(tenant, expense.Id, ct);
        if (expense.Status != DairyExpenseStatus.Approved) throw new OperationalOperationException("The expense is no longer approved.");
        if (request.Approve && adjustment.RequestedBy == actor && !(await GetOrCreateSettingsAsync(tenant, ct)).AllowSelfApproval)
            throw new UnauthorizedAccessException("Tenant policy does not allow users to approve their own adjustments.");
        if (request.Approve)
        {
            var totals = await GetApprovedAdjustmentTotalsAsync(tenant, [expense.Id], ct);
            var delta = adjustment.Kind == ExpenseAdjustmentKind.Increase ? adjustment.Amount : -adjustment.Amount;
            var resulting = expense.TotalAmount + totals.GetValueOrDefault(expense.Id) + delta;
            if (resulting < await NetPaymentsAsync(tenant, expense.Id, ct)) throw new OperationalOperationException("The adjusted payable amount cannot be less than net payments already posted.");
            if (adjustment.Kind == ExpenseAdjustmentKind.Increase && await IsAmountOverBudgetAsync(tenant, expense, adjustment.Amount, ct)
                && !TenantContext.IsOwner && !await _permissions.HasAsync(TenantMilkCollectionPermission.ExpensesApproveOverBudget, ct))
                throw new UnauthorizedAccessException("This adjustment would exceed the budget; Expenses.ApproveOverBudget is required.");
        }
        adjustment.Status = request.Approve ? ExpenseAdjustmentStatus.Approved : ExpenseAdjustmentStatus.Rejected;
        adjustment.ReviewedBy = actor; adjustment.ReviewedAtUtc = DateTimeOffset.UtcNow; adjustment.ReviewReason = reason; Touch(adjustment);
        AddAudit(tenant, "ExpenseAdjustment", adjustment.Id, request.Approve ? "Approved" : "Rejected", actor, reason);
        await Db.SaveChangesAsync(ct); return MapAdjustment(adjustment);
    }

    private async Task<DairyExpense> LockExpenseAsync(Guid tenant, Guid expenseId, CancellationToken ct)
    {
        DairyExpense? expense;
        if (Db.Database.IsSqlServer())
            expense = await Db.DairyExpenses.FromSqlInterpolated($"SELECT * FROM [DairyExpenses] WITH (UPDLOCK, HOLDLOCK) WHERE [TenantId] = {tenant} AND [Id] = {expenseId}").SingleOrDefaultAsync(ct);
        else expense = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == expenseId, ct);
        return expense ?? throw new OperationalOperationException("Expense not found.");
    }

    private async Task<decimal> NetPaymentsAsync(Guid tenant, Guid expenseId, CancellationToken ct)
    {
        var payments = await Db.ExpensePayments.Where(x => x.TenantId == tenant && x.ExpenseId == expenseId).Select(x => new { x.Id, x.Amount }).ToListAsync(ct);
        if (payments.Count == 0) return 0m;
        var ids = payments.Select(x => x.Id).ToArray();
        var reversed = await Db.ExpensePaymentReversals.Where(x => x.TenantId == tenant && ids.Contains(x.PaymentId))
            .GroupBy(x => x.PaymentId).Select(g => new { Id = g.Key, Amount = g.Sum(v => v.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        return payments.Sum(x => x.Amount - reversed.GetValueOrDefault(x.Id));
    }

    private async Task<ExpensePaymentDetails> PaymentDetailsAsync(Guid tenant, ExpensePayment payment, CancellationToken ct)
    {
        var reversed = await Db.ExpensePaymentReversals.Where(x => x.TenantId == tenant && x.PaymentId == payment.Id).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        return new(payment.Id, payment.ExpenseId, payment.PaymentDate, payment.Amount, payment.Method, payment.PaymentReference,
            reversed, payment.RecordedBy, payment.CreatedAtUtc);
    }

    private static ExpenseAdjustmentDetails MapAdjustment(ExpenseAdjustment row) => new(row.Id, row.ExpenseId, row.Kind,
        row.Amount, row.Reason, row.Status, row.RequestedBy, row.RequestedAtUtc, row.ReviewedBy, row.ReviewedAtUtc, Version(row.RowVersion));
}
