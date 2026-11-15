using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class FarmerAdvanceService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions, ISecurityComplianceService? securityCompliance = null)
    : TenantOperationsServiceBase(db, tenantContext, securityCompliance), IFarmerAdvanceService
{
    public async Task<FarmerAdvancePage> SearchAsync(string? search, FarmerAdvanceStatus? status, Guid? farmerId,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        if (search?.Length > 100) throw new OperationalOperationException("Search text must be 100 characters or fewer.");
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from advance in Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId)
                    join farmer in Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on advance.FarmerId equals farmer.Id
                    select new
                    {
                        Advance = advance, farmer.FarmerCode, FarmerName = farmer.FullName,
                        Disbursed = Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                            .Sum(x => (decimal?)x.Amount) ?? 0m,
                        Recovered = Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id
                                && x.Source != FarmerAdvanceRecoverySource.Reversal)
                            .Sum(x => (decimal?)x.Amount) ?? 0m,
                        Reversed = Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id
                                && x.Source == FarmerAdvanceRecoverySource.Reversal)
                            .Sum(x => (decimal?)x.Amount) ?? 0m
                    };
        if (farmerId.HasValue) query = query.Where(x => x.Advance.FarmerId == farmerId.Value);
        if (status.HasValue) query = query.Where(x => x.Advance.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(x => x.Advance.AdvanceNumber.Contains(text)
                || x.FarmerCode.Contains(text) || x.FarmerName.Contains(text));
        }
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.Advance.RequestDate).ThenBy(x => x.Advance.AdvanceNumber)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new FarmerAdvancePage(rows.Select(x => ToListItem(x.Advance, x.FarmerCode, x.FarmerName,
            x.Disbursed, x.Recovered - x.Reversed)).ToArray(), page, pageSize, total);
    }

    public async Task<FarmerAdvanceDetails?> GetAsync(Guid advanceId, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        var advance = await Db.FarmerAdvances.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken);
        return advance is null ? null : await MakeDetailsAsync(advance, cancellationToken);
    }

    public async Task<FarmerAdvanceDetails> CreateAsync(Guid farmerId, CreateFarmerAdvanceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesCreate, cancellationToken);
        var actor = RequireUserId();
        ValidateMoney(request.RequestedAmount, "Requested");
        var typeCode = NormalizeTypeCode(request.AdvanceTypeCode);
        var typeName = CleanOptional(request.AdvanceTypeName);
        var purpose = RequiredText(request.Purpose, 5, 500, "Purpose");
        if (request.RequestDate == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid request date.");
        if (!await Db.Farmers.AnyAsync(x => x.TenantId == tenantId && x.Id == farmerId && x.IsActive, cancellationToken))
            throw new OperationalOperationException("Choose an active farmer from this dairy.");
        var now = DateTimeOffset.UtcNow;
        var advance = new FarmerAdvance
        {
            TenantId = tenantId, FarmerId = farmerId,
            AdvanceNumber = $"ADV-{now:yyMMdd}-{Guid.NewGuid():N}"[..19].ToUpperInvariant(),
            AdvanceTypeCode = typeCode, AdvanceTypeName = typeName, RequestedAmount = request.RequestedAmount,
            Purpose = purpose, RequestDate = request.RequestDate, Remarks = CleanOptional(request.Remarks),
            Status = FarmerAdvanceStatus.Draft, CreatedAtUtc = now, CreatedBy = actor
        };
        SetVersionIfNeeded(advance);
        Db.FarmerAdvances.Add(advance);
        AddAudit(tenantId, "FarmerAdvance", advance.Id, "Created", actor,
            $"Farmer {farmerId}; {advance.AdvanceNumber}; requested {advance.RequestedAmount:0.00} INR; type {typeCode}.");
        await Db.SaveChangesAsync(cancellationToken);
        return await MakeDetailsAsync(advance, cancellationToken);
    }

    public async Task<FarmerAdvanceDetails> UpdateAsync(Guid advanceId, UpdateFarmerAdvanceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesCreate, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance request not found in this dairy.");
        if (advance.Status != FarmerAdvanceStatus.Draft) throw new OperationalOperationException("Only a draft advance request can be edited.");
        CheckRowVersion(request.ExpectedRowVersion, advance.RowVersion);
        ValidateMoney(request.RequestedAmount, "Requested");
        advance.AdvanceTypeCode = NormalizeTypeCode(request.AdvanceTypeCode);
        advance.AdvanceTypeName = CleanOptional(request.AdvanceTypeName);
        advance.RequestedAmount = request.RequestedAmount;
        advance.Purpose = RequiredText(request.Purpose, 5, 500, "Purpose");
        advance.RequestDate = request.RequestDate;
        advance.Remarks = CleanOptional(request.Remarks);
        TouchVersion(advance);
        advance.Status = FarmerAdvanceStatus.Draft;
        AddAudit(tenantId, "FarmerAdvance", advance.Id, "DraftUpdated", RequireUserId(), "Draft request details updated.");
        await Db.SaveChangesAsync(cancellationToken);
        return await MakeDetailsAsync(advance, cancellationToken);
    }

    public async Task<FarmerAdvanceDetails> SubmitAsync(Guid advanceId, string expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesCreate, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance request not found in this dairy.");
        if (advance.Status != FarmerAdvanceStatus.Draft) throw new OperationalOperationException("Only a draft request can be submitted.");
        CheckRowVersion(expectedRowVersion, advance.RowVersion);
        advance.Status = FarmerAdvanceStatus.Submitted;
        advance.SubmittedAtUtc = DateTimeOffset.UtcNow;
        TouchVersion(advance);
        AddAudit(tenantId, "FarmerAdvance", advance.Id, "Submitted", RequireUserId(), "Advance request submitted for approval.");
        await Db.SaveChangesAsync(cancellationToken);
        return await MakeDetailsAsync(advance, cancellationToken);
    }

    public async Task<FarmerAdvanceDetails> ReviewAsync(Guid advanceId, ReviewFarmerAdvanceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesApprove, cancellationToken);
        var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance request not found in this dairy.");
        if (advance.Status != FarmerAdvanceStatus.Submitted) throw new OperationalOperationException("This request is no longer awaiting a decision.");
        if (advance.CreatedBy == actor) throw new UnauthorizedAccessException("The request creator cannot approve or reject their own advance request.");
        CheckRowVersion(request.ExpectedRowVersion, advance.RowVersion);
        var reason = CleanOptional(request.Reason);
        if (request.Approve)
        {
            var approved = request.ApprovedAmount ?? 0m;
            ValidateMoney(approved, "Approved");
            if (approved > advance.RequestedAmount) throw new OperationalOperationException("Approved amount cannot exceed the requested amount.");
            if (approved < advance.RequestedAmount && string.IsNullOrWhiteSpace(reason))
                throw new OperationalOperationException("Enter a reason when approving less than the requested amount.");
            advance.ApprovedAmount = approved;
            advance.ApprovedAtUtc = DateTimeOffset.UtcNow;
            advance.ApprovedBy = actor;
            advance.ApprovalReason = reason;
            advance.Status = FarmerAdvanceStatus.Approved;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(reason)) throw new OperationalOperationException("Enter a rejection reason.");
            advance.RejectedAtUtc = DateTimeOffset.UtcNow;
            advance.RejectedBy = actor;
            advance.RejectionReason = reason;
            advance.Status = FarmerAdvanceStatus.Rejected;
        }
        TouchVersion(advance);
        AddAudit(tenantId, "FarmerAdvance", advance.Id, request.Approve ? "Approved" : "Rejected", actor,
            request.Approve ? $"Approved {advance.ApprovedAmount:0.00} INR; {reason}" : reason);
        await Db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await MakeDetailsAsync(advance, cancellationToken);
    }

    public async Task CancelAsync(Guid advanceId, string expectedRowVersion, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesCreate, cancellationToken);
        var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance request not found in this dairy.");
        if (advance.Status is not (FarmerAdvanceStatus.Draft or FarmerAdvanceStatus.Submitted or FarmerAdvanceStatus.Approved))
            throw new OperationalOperationException("Only an advance with no confirmed disbursement can be cancelled.");
        if (await Db.FarmerAdvanceDisbursements.AnyAsync(x => x.TenantId == tenantId && x.FarmerAdvanceId == advanceId, cancellationToken))
            throw new OperationalOperationException("An advance with a confirmed disbursement cannot be cancelled.");
        CheckRowVersion(expectedRowVersion, advance.RowVersion);
        advance.Status = FarmerAdvanceStatus.Cancelled;
        advance.CancelledAtUtc = DateTimeOffset.UtcNow;
        advance.CancelledBy = actor;
        TouchVersion(advance);
        AddAudit(tenantId, "FarmerAdvance", advance.Id, "Cancelled", actor, "Cancelled before disbursement.");
        await Db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task<FarmerAdvanceDisbursementDetails> RecordDisbursementAsync(Guid advanceId,
        RecordFarmerAdvanceDisbursementRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesDisburse, cancellationToken);
        var actor = RequireUserId();
        ValidateMoney(request.Amount, "Disbursement");
        ValidateIdempotency(request.IdempotencyKey);
        ValidateMethod(request.PaymentMethod, request.TransactionReference);
        if (request.DisbursementDate == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid disbursement date.");
        var reference = CleanOptional(request.TransactionReference);
        var duplicate = await Db.FarmerAdvanceDisbursements.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null) { ValidateDisbursementReplay(duplicate, advanceId, request, reference); return ToDisbursementDetails(duplicate); }
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance not found in this dairy.");
        if (advance.Status is not (FarmerAdvanceStatus.Approved or FarmerAdvanceStatus.PartiallyDisbursed))
            throw new OperationalOperationException("Only an approved, not-yet-recovered advance can be disbursed.");
        var alreadyDisbursed = await Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advanceId)
            .SumAsync(x => x.Amount, cancellationToken);
        if (!advance.ApprovedAmount.HasValue || request.Amount > advance.ApprovedAmount.Value - alreadyDisbursed)
            throw new OperationalOperationException($"Disbursement exceeds the remaining approved amount of {Math.Max(0m, (advance.ApprovedAmount ?? 0m) - alreadyDisbursed):0.00}.");
        var id = Guid.NewGuid();
        var ledger = new FarmerLedgerEntry
        {
            TenantId = tenantId, FarmerId = advance.FarmerId, EntryDate = request.DisbursementDate,
            EntryType = FarmerLedgerEntryType.AdvanceDisbursement, SourceType = FarmerLedgerSourceType.AdvanceDisbursement,
            SourceId = id, DebitAmount = request.Amount, Description = $"Farmer advance disbursement · {advance.AdvanceNumber}",
            PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor
        };
        var disbursement = new FarmerAdvanceDisbursement
        {
            Id = id, TenantId = tenantId, FarmerId = advance.FarmerId, FarmerAdvanceId = advanceId,
            Amount = request.Amount, PaymentMethod = request.PaymentMethod, TransactionReference = reference,
            DisbursementDate = request.DisbursementDate, ConfirmedAtUtc = DateTimeOffset.UtcNow, ConfirmedBy = actor,
            IdempotencyKey = request.IdempotencyKey, FarmerLedgerEntryId = ledger.Id
        };
        if (!Db.Database.IsSqlServer()) { advance.RowVersion = NewVersion(); }
        advance.Status = request.Amount + alreadyDisbursed == advance.ApprovedAmount
            ? FarmerAdvanceStatus.Disbursed : FarmerAdvanceStatus.PartiallyDisbursed;
        Db.FarmerLedgerEntries.Add(ledger);
        Db.FarmerAdvanceDisbursements.Add(disbursement);
        AddAudit(tenantId, "FarmerAdvanceDisbursement", disbursement.Id, "Disbursed", actor,
            $"Advance {advance.AdvanceNumber}; {request.Amount:0.00} INR; {request.PaymentMethod}; confirmed, no external transfer initiated.");
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ToDisbursementDetails(disbursement);
        }
        catch (DbUpdateException)
        {
            try { await tx.RollbackAsync(CancellationToken.None); } catch { }
            Db.Entry(ledger).State = EntityState.Detached; Db.Entry(disbursement).State = EntityState.Detached;
            DetachAudit("FarmerAdvanceDisbursement", disbursement.Id);
            var concurrent = await Db.FarmerAdvanceDisbursements.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
            if (concurrent is null) throw;
            ValidateDisbursementReplay(concurrent, advanceId, request, reference);
            return ToDisbursementDetails(concurrent);
        }
    }

    public async Task<FarmerAdvancePlanDetails> SetRecoveryPlanAsync(Guid advanceId,
        SetFarmerAdvanceRecoveryPlanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesConfigureRecovery, cancellationToken);
        var actor = RequireUserId();
        ValidateMoney(request.FixedRecoveryAmountPerCycle, "Fixed recovery");
        var cycle = FarmerSettlementCycleCalculator.Calculate(request.EffectiveCycleStart);
        if (cycle.StartDate != request.EffectiveCycleStart) throw new OperationalOperationException("Recovery plan must begin on day 1, 11, or 21 of a settlement cycle.");
        var businessDate = await GetTenantBusinessDateAsync(tenantId, cancellationToken);
        var nextCycleStart = FarmerSettlementCycleCalculator.Calculate(businessDate).EndDate.AddDays(1);
        if (request.EffectiveCycleStart < nextCycleStart)
            throw new OperationalOperationException($"A recovery plan must start in a future settlement cycle, on or after {nextCycleStart:yyyy-MM-dd}.");
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance not found in this dairy.");
        CheckRowVersion(request.ExpectedRowVersion, advance.RowVersion);
        if (advance.Status is not (FarmerAdvanceStatus.Disbursed or FarmerAdvanceStatus.PartiallyDisbursed or FarmerAdvanceStatus.PartiallyRecovered))
            throw new OperationalOperationException("A recovery plan can be configured only after a confirmed disbursement and before full recovery.");
        if (await Db.FarmerAdvanceRecoveryPlans.AnyAsync(x => x.TenantId == tenantId && x.FarmerAdvanceId == advanceId
                && x.EffectiveCycleStart == request.EffectiveCycleStart, cancellationToken))
            throw new OperationalOperationException("A plan already exists for this advance and cycle. Add a new future cycle to change the policy.");
        var plan = new FarmerAdvanceRecoveryPlan
        {
            TenantId = tenantId, FarmerId = advance.FarmerId, FarmerAdvanceId = advanceId,
            FixedRecoveryAmountPerCycle = request.FixedRecoveryAmountPerCycle,
            EffectiveCycleStart = request.EffectiveCycleStart, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = actor
        };
        if (!Db.Database.IsSqlServer()) plan.RowVersion = NewVersion();
        Db.FarmerAdvanceRecoveryPlans.Add(plan);
        AddAudit(tenantId, "FarmerAdvanceRecoveryPlan", plan.Id, "PlanCreated", actor,
            $"Advance {advance.AdvanceNumber}; {plan.FixedRecoveryAmountPerCycle:0.00} INR per cycle from {plan.EffectiveCycleStart:yyyy-MM-dd}.");
        await Db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ToPlanDetails(plan);
    }

    public async Task<FarmerAdvanceRecoveryDetails> RecordManualRepaymentAsync(Guid advanceId,
        RecordFarmerAdvanceRepaymentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesRecordRepayment, cancellationToken);
        var actor = RequireUserId();
        ValidateMoney(request.Amount, "Repayment"); ValidateIdempotency(request.IdempotencyKey);
        ValidateMethod(request.PaymentMethod, request.TransactionReference);
        if (request.PaymentDate == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid repayment date.");
        var reference = CleanOptional(request.TransactionReference);
        var duplicate = await Db.FarmerAdvanceRecoveries.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null) { ValidateRepaymentReplay(duplicate, advanceId, request, reference); return ToRecoveryDetails(duplicate); }
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var advance = await Db.FarmerAdvances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken)
            ?? throw new OperationalOperationException("Advance not found in this dairy.");
        var outstanding = await GetOutstandingAsync(tenantId, advanceId, cancellationToken);
        if (request.Amount > outstanding) throw new OperationalOperationException($"Repayment exceeds outstanding principal of {outstanding:0.00}.");
        var recovery = new FarmerAdvanceRecovery
        {
            TenantId = tenantId, FarmerId = advance.FarmerId, FarmerAdvanceId = advanceId,
            RecoveryDate = request.PaymentDate, Amount = request.Amount, Source = FarmerAdvanceRecoverySource.ManualRepayment,
            IdempotencyKey = request.IdempotencyKey, PaymentMethod = request.PaymentMethod,
            TransactionReference = reference, Remarks = CleanOptional(request.Remarks),
            PostedAtUtc = DateTimeOffset.UtcNow, CreatedBy = actor
        };
        var ledger = new FarmerLedgerEntry
        {
            TenantId = tenantId, FarmerId = advance.FarmerId, EntryDate = request.PaymentDate,
            EntryType = FarmerLedgerEntryType.AdvanceRepayment, SourceType = FarmerLedgerSourceType.AdvanceRepayment,
            SourceId = recovery.Id, CreditAmount = request.Amount, Description = $"Farmer advance repayment · {advance.AdvanceNumber}",
            PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor
        };
        recovery.FarmerLedgerEntryId = ledger.Id;
        Db.FarmerAdvanceRecoveries.Add(recovery); Db.FarmerLedgerEntries.Add(ledger);
        advance.Status = request.Amount >= outstanding ? FarmerAdvanceStatus.Recovered : FarmerAdvanceStatus.PartiallyRecovered;
        TouchVersion(advance);
        AddAudit(tenantId, "FarmerAdvanceRecovery", recovery.Id, "ManualRepaymentPosted", actor,
            $"Advance {advance.AdvanceNumber}; {request.Amount:0.00} INR; {request.PaymentMethod}; confirmed repayment.");
        await Db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ToRecoveryDetails(recovery);
    }

    public async Task<FarmerAdvanceReversalDetails> RequestReversalAsync(Guid advanceId, Guid recoveryId,
        RequestFarmerAdvanceReversalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesReverse, cancellationToken);
        var actor = RequireUserId(); ValidateMoney(request.Amount, "Reversal"); ValidateIdempotency(request.IdempotencyKey);
        var reason = RequiredText(request.Reason, 5, 500, "Reversal reason");
        var duplicate = await Db.FarmerAdvanceReversalRequests.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.FarmerAdvanceId != advanceId || duplicate.OriginalRecoveryId != recoveryId || duplicate.Amount != request.Amount || duplicate.Reason != reason)
                throw new OperationalOperationException("This reversal key was already used with different details.");
            return ToReversalDetails(duplicate);
        }
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var original = await Db.FarmerAdvanceRecoveries.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.FarmerAdvanceId == advanceId && x.Id == recoveryId
            && x.Source == FarmerAdvanceRecoverySource.ManualRepayment, cancellationToken)
            ?? throw new OperationalOperationException("Only a manual repayment can use this reversal request. Settlement recoveries are reversed with their settlement.");
        var alreadyReversed = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId
                && x.ReversalOfRecoveryId == original.Id && x.Source == FarmerAdvanceRecoverySource.Reversal)
            .SumAsync(x => x.Amount, cancellationToken);
        var pending = await Db.FarmerAdvanceReversalRequests.Where(x => x.TenantId == tenantId
                && x.OriginalRecoveryId == original.Id && x.Status == FarmerAdvanceReversalStatus.PendingApproval)
            .SumAsync(x => x.Amount, cancellationToken);
        if (request.Amount > original.Amount - alreadyReversed - pending)
            throw new OperationalOperationException("Reversal exceeds the unreversed amount on this transaction.");
        var reversal = new FarmerAdvanceReversalRequest
        {
            TenantId = tenantId, FarmerId = original.FarmerId, FarmerAdvanceId = advanceId,
            OriginalRecoveryId = original.Id, IdempotencyKey = request.IdempotencyKey,
            Amount = request.Amount, Reason = reason, RequestedBy = actor, RequestedAtUtc = DateTimeOffset.UtcNow
        };
        if (!Db.Database.IsSqlServer()) reversal.RowVersion = NewVersion();
        Db.FarmerAdvanceReversalRequests.Add(reversal);
        AddAudit(tenantId, "FarmerAdvanceReversalRequest", reversal.Id, "ReversalRequested", actor,
            $"Recovery {original.Id}; {request.Amount:0.00} INR; {reason}");
        await Db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken);
        return ToReversalDetails(reversal);
    }

    public async Task<FarmerAdvanceReversalDetails> ReviewReversalAsync(Guid reversalId,
        ReviewFarmerAdvanceReversalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesReverse, cancellationToken);
        var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var reversal = await Db.FarmerAdvanceReversalRequests.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == reversalId, cancellationToken)
            ?? throw new OperationalOperationException("Reversal request not found in this dairy.");
        if (reversal.Status != FarmerAdvanceReversalStatus.PendingApproval) throw new OperationalOperationException("This reversal has already been reviewed.");
        if (reversal.RequestedBy == actor) throw new UnauthorizedAccessException("The reversal requester cannot approve their own reversal.");
        CheckRowVersion(request.ExpectedRowVersion, reversal.RowVersion);
        var notes = CleanOptional(request.ReviewNotes);
        reversal.ReviewedBy = actor; reversal.ReviewedAtUtc = DateTimeOffset.UtcNow; reversal.ReviewNotes = notes;
        if (request.Approve)
        {
            var original = await Db.FarmerAdvanceRecoveries.SingleAsync(x => x.TenantId == tenantId
                && x.Id == reversal.OriginalRecoveryId && x.FarmerAdvanceId == reversal.FarmerAdvanceId, cancellationToken);
            var alreadyReversed = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId
                    && x.ReversalOfRecoveryId == original.Id && x.Source == FarmerAdvanceRecoverySource.Reversal)
                .SumAsync(x => x.Amount, cancellationToken);
            if (reversal.Amount > original.Amount - alreadyReversed) throw new OperationalOperationException("Other approved reversals already used this amount. Refresh the request.");
            var reversalRecord = new FarmerAdvanceRecovery
            {
                TenantId = tenantId, FarmerId = reversal.FarmerId, FarmerAdvanceId = reversal.FarmerAdvanceId,
                RecoveryDate = DateOnly.FromDateTime(DateTime.UtcNow), Amount = reversal.Amount,
                Source = FarmerAdvanceRecoverySource.Reversal, SourceReferenceId = reversal.Id,
                ReversalOfRecoveryId = original.Id, IdempotencyKey = reversal.IdempotencyKey,
                Remarks = reversal.Reason, PostedAtUtc = DateTimeOffset.UtcNow, CreatedBy = actor
            };
            if (original.Source == FarmerAdvanceRecoverySource.ManualRepayment)
            {
                var ledger = new FarmerLedgerEntry
                {
                    TenantId = tenantId, FarmerId = reversal.FarmerId, EntryDate = reversalRecord.RecoveryDate,
                    EntryType = FarmerLedgerEntryType.AdvanceRepaymentReversal,
                    SourceType = FarmerLedgerSourceType.AdvanceRepaymentReversal, SourceId = reversalRecord.Id,
                    DebitAmount = reversal.Amount, Description = "Approved farmer advance repayment reversal",
                    Reason = reversal.Reason, PostedAtUtc = DateTimeOffset.UtcNow, PostedBy = actor
                };
                reversalRecord.FarmerLedgerEntryId = ledger.Id; Db.FarmerLedgerEntries.Add(ledger);
            }
            Db.FarmerAdvanceRecoveries.Add(reversalRecord);
            reversal.ReversalRecoveryId = reversalRecord.Id;
            reversal.Status = FarmerAdvanceReversalStatus.Approved;
            var advance = await Db.FarmerAdvances.SingleAsync(x => x.TenantId == tenantId && x.Id == reversal.FarmerAdvanceId, cancellationToken);
            var disbursed = await Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
            var recoveredNet = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -(decimal?)x.Amount : (decimal?)x.Amount, cancellationToken) ?? 0m;
            var outstandingAfter = Math.Max(0m, disbursed - recoveredNet + reversal.Amount);
            advance.Status = outstandingAfter <= 0 ? FarmerAdvanceStatus.Recovered
                : recoveredNet - reversal.Amount > 0 ? FarmerAdvanceStatus.PartiallyRecovered
                : disbursed < advance.ApprovedAmount ? FarmerAdvanceStatus.PartiallyDisbursed : FarmerAdvanceStatus.Disbursed;
            TouchVersion(advance);
            AddAudit(tenantId, "FarmerAdvanceRecovery", reversalRecord.Id, "RecoveryReversed", actor,
                $"Original recovery {original.Id}; {reversal.Amount:0.00} INR; {reversal.Reason}");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(notes)) throw new OperationalOperationException("Enter a reason when rejecting a reversal.");
            reversal.Status = FarmerAdvanceReversalStatus.Rejected;
        }
        TouchVersion(reversal);
        AddAudit(tenantId, "FarmerAdvanceReversalRequest", reversal.Id,
            request.Approve ? "ReversalApproved" : "ReversalRejected", actor, notes);
        if (request.Approve)
            await RecordSecuritySignalAsync("Payment.Reversed", tenantId, actor, SecuritySeverity.High, actor, cancellationToken);
        await Db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken);
        return ToReversalDetails(reversal);
    }

    public async Task<IReadOnlyList<FarmerAdvanceRecoveryDetails>> GetRecoveriesAsync(Guid advanceId, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        var exists = await Db.FarmerAdvances.AnyAsync(x => x.TenantId == tenantId && x.Id == advanceId, cancellationToken);
        if (!exists) return [];
        var rows = await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advanceId)
            .OrderBy(x => x.RecoveryDate).ThenBy(x => x.PostedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        return rows.Select(ToRecoveryDetails).ToArray();
    }

    public async Task<IReadOnlyList<FarmerAdvanceReversalDetails>> GetPendingReversalsAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesReverse, cancellationToken);
        var rows = await Db.FarmerAdvanceReversalRequests.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.Status == FarmerAdvanceReversalStatus.PendingApproval)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(cancellationToken);
        return rows.Select(ToReversalDetails).ToArray();
    }

    public async Task<IReadOnlyList<FarmerAdvanceListItem>> GetForFarmerAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var page = await SearchAsync(null, null, farmerId, 1, 100, cancellationToken);
        return page.Items;
    }

    public async Task<FarmerAdvanceBalance?> GetBalanceAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        var farmer = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == farmerId)
            .Select(x => new { x.Id, x.FarmerCode, x.FullName }).SingleOrDefaultAsync(cancellationToken);
        if (farmer is null) return null;
        var advances = await Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerId == farmerId).Select(x => x.Id).ToArrayAsync(cancellationToken);
        var disbursed = advances.Length == 0 ? 0m : await Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && advances.Contains(x.FarmerAdvanceId)).SumAsync(x => x.Amount, cancellationToken);
        var netRecovered = advances.Length == 0 ? 0m : await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && advances.Contains(x.FarmerAdvanceId))
            .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -x.Amount : x.Amount, cancellationToken);
        var outstanding = Math.Max(0m, disbursed - netRecovered);
        var active = await Db.FarmerAdvances.CountAsync(x => x.TenantId == tenantId && x.FarmerId == farmerId
            && (x.Status == FarmerAdvanceStatus.Disbursed || x.Status == FarmerAdvanceStatus.PartiallyDisbursed || x.Status == FarmerAdvanceStatus.PartiallyRecovered), cancellationToken);
        return new FarmerAdvanceBalance(farmer.Id, farmer.FarmerCode, farmer.FullName, disbursed, netRecovered,
            outstanding, active, DateTimeOffset.UtcNow);
    }

    public async Task<FarmerAdvanceDashboardSummary> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        var disbursed = await Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var recovered = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId)
            .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -(decimal?)x.Amount : (decimal?)x.Amount, cancellationToken) ?? 0m;
        var advances = await Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.Status != FarmerAdvanceStatus.Draft && x.Status != FarmerAdvanceStatus.Submitted
                && x.Status != FarmerAdvanceStatus.Rejected && x.Status != FarmerAdvanceStatus.Cancelled)
            .Select(x => new { x.Id, x.Status }).ToListAsync(cancellationToken);
        var outstandingCount = 0;
        foreach (var item in advances)
            if (await GetOutstandingAsync(tenantId, item.Id, cancellationToken) > 0) outstandingCount++;
        var (overdueCount, overdueAmount, upcomingAmount) = await GetScheduleSummaryAsync(tenantId, cancellationToken);
        return new FarmerAdvanceDashboardSummary(disbursed, recovered, Math.Max(0m, disbursed - recovered),
            outstandingCount, advances.Count(x => x.Status == FarmerAdvanceStatus.Recovered), overdueCount,
            DateTimeOffset.UtcNow, overdueAmount, upcomingAmount);
    }

    public async Task<DashboardPage<FarmerAdvanceListItem>> GetOutstandingReportAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from advance in Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId)
                    join farmer in Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on advance.FarmerId equals farmer.Id
                    let disbursed = Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                        .Sum(x => (decimal?)x.Amount) ?? 0m
                    let recovered = Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
                        .Sum(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -(decimal?)x.Amount : (decimal?)x.Amount) ?? 0m
                    where disbursed > recovered
                    select new FarmerAdvanceListItem(advance.Id, advance.FarmerId, farmer.FarmerCode, farmer.FullName,
                        advance.AdvanceNumber, advance.AdvanceTypeCode, advance.RequestedAmount, advance.ApprovedAmount,
                        disbursed, recovered, disbursed - recovered, advance.Status, advance.RequestDate);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.OutstandingAmount).ThenBy(x => x.FarmerCode)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new DashboardPage<FarmerAdvanceListItem>(rows, page, pageSize, total);
    }

    public async Task<DashboardPage<FarmerAdvanceRecoveryReportRow>> GetRecoveryReportAsync(DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = await RequireAsync(TenantMilkCollectionPermission.AdvancesView, cancellationToken);
        if (from.HasValue && to.HasValue && from.Value > to.Value) throw new OperationalOperationException("Start date must be on or before end date.");
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from recovery in Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId)
                    join advance in Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on recovery.FarmerAdvanceId equals advance.Id
                    join farmer in Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId)
                        on recovery.FarmerId equals farmer.Id
                    select new FarmerAdvanceRecoveryReportRow(advance.Id, advance.AdvanceNumber, farmer.Id,
                        farmer.FarmerCode, farmer.FullName, recovery.FarmerSettlementId, recovery.RecoveryDate,
                        recovery.Source == FarmerAdvanceRecoverySource.Reversal ? -recovery.Amount : recovery.Amount, recovery.Source);
        if (from.HasValue) query = query.Where(x => x.RecoveryDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.RecoveryDate <= to.Value);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.RecoveryDate).ThenBy(x => x.FarmerCode)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new DashboardPage<FarmerAdvanceRecoveryReportRow>(rows, page, pageSize, total);
    }

    internal async Task<decimal> GetOutstandingAsync(Guid tenantId, Guid advanceId, CancellationToken cancellationToken)
    {
        var disbursed = await Db.FarmerAdvanceDisbursements.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advanceId)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var recovered = await Db.FarmerAdvanceRecoveries.Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advanceId)
            .SumAsync(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -(decimal?)x.Amount : (decimal?)x.Amount, cancellationToken) ?? 0m;
        return Math.Max(0m, disbursed - recovered);
    }

    private async Task<FarmerAdvanceDetails> MakeDetailsAsync(FarmerAdvance advance, CancellationToken cancellationToken)
    {
        var tenantId = advance.TenantId;
        var farmer = await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == advance.FarmerId)
            .Select(x => new { x.FarmerCode, x.FullName }).SingleAsync(cancellationToken);
        var disbursements = await Db.FarmerAdvanceDisbursements.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
            .OrderBy(x => x.ConfirmedAtUtc).ToListAsync(cancellationToken);
        var plans = await Db.FarmerAdvanceRecoveryPlans.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
            .OrderBy(x => x.EffectiveCycleStart).ToListAsync(cancellationToken);
        var recoveries = await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId && x.FarmerAdvanceId == advance.Id)
            .OrderBy(x => x.RecoveryDate).ThenBy(x => x.PostedAtUtc).ToListAsync(cancellationToken);
        var totalDisbursed = disbursements.Sum(x => x.Amount);
        var totalRecovered = recoveries.Sum(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -x.Amount : x.Amount);
        var outstanding = Math.Max(0m, totalDisbursed - totalRecovered);
        return new FarmerAdvanceDetails(advance.Id, advance.FarmerId, farmer.FarmerCode, farmer.FullName,
            advance.AdvanceNumber, advance.AdvanceTypeCode, advance.AdvanceTypeName, advance.RequestedAmount,
            advance.ApprovedAmount, totalDisbursed, totalRecovered, outstanding, advance.Purpose, advance.RequestDate,
            advance.Remarks, advance.Status, advance.CreatedAtUtc, advance.CreatedBy, advance.SubmittedAtUtc,
            advance.ApprovedAtUtc, advance.ApprovedBy, advance.ApprovalReason, advance.RejectedAtUtc,
            advance.RejectedBy, advance.RejectionReason, Convert.ToBase64String(advance.RowVersion),
            disbursements.Select(ToDisbursementDetails).ToArray(), plans.Select(ToPlanDetails).ToArray(),
            recoveries.Select(ToRecoveryDetails).ToArray());
    }

    private async Task<(int Count, decimal OverdueAmount, decimal UpcomingAmount)> GetScheduleSummaryAsync(
        Guid tenantId, CancellationToken cancellationToken)
    {
        var today = await GetTenantBusinessDateAsync(tenantId, cancellationToken);
        var currentCycle = FarmerSettlementCycleCalculator.Calculate(today);
        var completedCycle = FarmerSettlementCycleCalculator.Calculate(currentCycle.StartDate.AddDays(-1));
        var upcomingCycleStart = currentCycle.EndDate.AddDays(1);
        var outstandingAdvances = await Db.FarmerAdvances.AsNoTracking().Where(x => x.TenantId == tenantId
                && (x.Status == FarmerAdvanceStatus.Disbursed || x.Status == FarmerAdvanceStatus.PartiallyDisbursed
                    || x.Status == FarmerAdvanceStatus.PartiallyRecovered))
            .Select(x => new { x.Id, x.FarmerId }).ToListAsync(cancellationToken);
        if (outstandingAdvances.Count == 0) return (0, 0m, 0m);
        var ids = outstandingAdvances.Select(x => x.Id).ToArray();
        var plans = await Db.FarmerAdvanceRecoveryPlans.AsNoTracking().Where(x => x.TenantId == tenantId
                && ids.Contains(x.FarmerAdvanceId) && x.EffectiveCycleStart <= upcomingCycleStart)
            .OrderBy(x => x.FarmerAdvanceId).ThenBy(x => x.EffectiveCycleStart).ToListAsync(cancellationToken);
        var planGroups = plans.GroupBy(x => x.FarmerAdvanceId).ToDictionary(x => x.Key, x => x.ToArray());
        var completedRecoveryTotals = await Db.FarmerAdvanceRecoveries.AsNoTracking().Where(x => x.TenantId == tenantId
                && ids.Contains(x.FarmerAdvanceId) && x.RecoveryDate >= completedCycle.StartDate
                && x.RecoveryDate <= completedCycle.EndDate)
            .GroupBy(x => x.FarmerAdvanceId)
            .Select(group => new { Id = group.Key, Net = group.Sum(x => x.Source == FarmerAdvanceRecoverySource.Reversal ? -x.Amount : x.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Net, cancellationToken);
        var count = 0;
        decimal overdueAmount = 0m, upcomingAmount = 0m;
        foreach (var advance in outstandingAdvances)
        {
            var outstanding = await GetOutstandingAsync(tenantId, advance.Id, cancellationToken);
            if (outstanding <= 0) continue;
            if (!planGroups.TryGetValue(advance.Id, out var advancePlans)) continue;
            var duePlan = advancePlans.LastOrDefault(x => x.EffectiveCycleStart <= completedCycle.StartDate);
            if (duePlan is not null)
            {
                var recovered = completedRecoveryTotals.TryGetValue(advance.Id, out var total) ? total : 0m;
                var due = Math.Min(duePlan.FixedRecoveryAmountPerCycle, outstanding);
                var missed = Math.Min(outstanding, Math.Max(0m, due - recovered));
                if (missed > 0) { count++; overdueAmount += missed; }
            }
            var upcomingPlan = advancePlans.LastOrDefault(x => x.EffectiveCycleStart <= upcomingCycleStart);
            if (upcomingPlan is not null) upcomingAmount += Math.Min(upcomingPlan.FixedRecoveryAmountPerCycle, outstanding);
        }
        return (count, overdueAmount, upcomingAmount);
    }

    private async Task<DateOnly> GetTenantBusinessDateAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(zoneId)) return DateOnly.FromDateTime(DateTime.UtcNow);
        try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zoneId)).DateTime); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The dairy collection time zone is not recognized."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The dairy collection time zone is invalid."); }
    }

    private async Task<Guid> RequireAsync(TenantMilkCollectionPermission permission, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (TenantContext.IsOwner) return tenantId;
        if (!TenantContext.IsManager || !await permissions.HasAsync(permission, cancellationToken))
            throw new UnauthorizedAccessException($"Owner access or the {permission} grant is required.");
        return tenantId;
    }

    private static FarmerAdvanceListItem ToListItem(FarmerAdvance advance, string farmerCode, string farmerName,
        decimal disbursed, decimal recovered) => new(advance.Id, advance.FarmerId, farmerCode, farmerName,
        advance.AdvanceNumber, advance.AdvanceTypeCode, advance.RequestedAmount, advance.ApprovedAmount,
        disbursed, recovered, Math.Max(0m, disbursed - recovered), advance.Status, advance.RequestDate);

    private static FarmerAdvanceDisbursementDetails ToDisbursementDetails(FarmerAdvanceDisbursement x) =>
        new(x.Id, x.Amount, x.PaymentMethod, x.TransactionReference, x.DisbursementDate, x.ConfirmedAtUtc, x.ConfirmedBy);
    private static FarmerAdvancePlanDetails ToPlanDetails(FarmerAdvanceRecoveryPlan x) =>
        new(x.Id, x.FixedRecoveryAmountPerCycle, x.EffectiveCycleStart, x.CreatedAtUtc, x.CreatedBy, Convert.ToBase64String(x.RowVersion));
    private static FarmerAdvanceRecoveryDetails ToRecoveryDetails(FarmerAdvanceRecovery x) =>
        new(x.Id, x.FarmerAdvanceId, x.FarmerSettlementId, x.RecoveryDate, x.Amount, x.Source,
            x.SourceReferenceId, x.ReversalOfRecoveryId, x.PaymentMethod, x.TransactionReference, x.Remarks, x.PostedAtUtc, x.CreatedBy);
    private static FarmerAdvanceReversalDetails ToReversalDetails(FarmerAdvanceReversalRequest x) =>
        new(x.Id, x.FarmerAdvanceId, x.OriginalRecoveryId, x.Amount, x.Reason, x.Status, x.RequestedBy,
            x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc, x.ReviewNotes, Convert.ToBase64String(x.RowVersion));

    private static void ValidateMoney(decimal amount, string label)
    {
        if (amount <= 0 || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new OperationalOperationException($"{label} amount must be positive and have no more than two decimal places.");
    }
    private static void ValidateIdempotency(Guid id) { if (id == Guid.Empty) throw new OperationalOperationException("Request idempotency key is missing. Reload and retry."); }
    private static string NormalizeTypeCode(string code)
    {
        var normalized = (code ?? "").Trim().ToUpperInvariant();
        if (normalized.Length is < 2 or > 32 || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '_')))
            throw new OperationalOperationException("Advance type code must be 2–32 letters, digits, or underscores.");
        return normalized;
    }
    private static string RequiredText(string value, int min, int max, string label)
    {
        var result = (value ?? "").Trim();
        if (result.Length < min || result.Length > max) throw new OperationalOperationException($"{label} must be {min}–{max} characters.");
        return result;
    }
    private static void ValidateMethod(FarmerAdvanceDisbursementMethod method, string? reference)
    {
        if (!Enum.IsDefined(method)) throw new OperationalOperationException("Choose a supported payment method.");
        if (method is FarmerAdvanceDisbursementMethod.Upi or FarmerAdvanceDisbursementMethod.BankTransfer && string.IsNullOrWhiteSpace(reference))
            throw new OperationalOperationException("Enter a UPI or bank transaction reference.");
    }
    private static void CheckRowVersion(string? expected, byte[] actual)
    {
        if (string.IsNullOrWhiteSpace(expected)) throw new OperationalOperationException("Refresh the record before saving.");
        byte[] value; try { value = Convert.FromBase64String(expected); } catch (FormatException) { throw new OperationalOperationException("Refresh the record before saving."); }
        if (!CryptographicOperations.FixedTimeEquals(value, actual)) throw new OperationalOperationException("This record changed. Refresh and review the latest values.");
    }
    private void SetVersionIfNeeded(FarmerAdvance advance) { if (!Db.Database.IsSqlServer()) advance.RowVersion = NewVersion(); }
    private void TouchVersion(FarmerAdvance advance) { if (!Db.Database.IsSqlServer()) advance.RowVersion = NewVersion(); }
    private void TouchVersion(FarmerAdvanceReversalRequest reversal) { if (!Db.Database.IsSqlServer()) reversal.RowVersion = NewVersion(); }
    private static byte[] NewVersion() => RandomNumberGenerator.GetBytes(8);
    private void DetachAudit(string type, Guid id)
    {
        foreach (var entry in Db.ChangeTracker.Entries<OperationalAuditLog>().Where(x => x.Entity.EntityType == type && x.Entity.EntityId == id).ToArray()) entry.State = EntityState.Detached;
    }
    private static void ValidateDisbursementReplay(FarmerAdvanceDisbursement existing, Guid advanceId,
        RecordFarmerAdvanceDisbursementRequest request, string? reference)
    {
        if (existing.FarmerAdvanceId != advanceId || existing.Amount != request.Amount || existing.PaymentMethod != request.PaymentMethod
            || existing.DisbursementDate != request.DisbursementDate || existing.TransactionReference != reference)
            throw new OperationalOperationException("This disbursement key was already used with different details.");
    }
    private static void ValidateRepaymentReplay(FarmerAdvanceRecovery existing, Guid advanceId,
        RecordFarmerAdvanceRepaymentRequest request, string? reference)
    {
        if (existing.FarmerAdvanceId != advanceId || existing.Source != FarmerAdvanceRecoverySource.ManualRepayment
            || existing.Amount != request.Amount || existing.PaymentMethod != request.PaymentMethod
            || existing.RecoveryDate != request.PaymentDate || existing.TransactionReference != reference)
            throw new OperationalOperationException("This repayment key was already used with different details.");
    }
}
