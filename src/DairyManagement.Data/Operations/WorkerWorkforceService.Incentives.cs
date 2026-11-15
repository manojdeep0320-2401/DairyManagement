using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class WorkerWorkforceService
{
    public async Task<WorkerIncentiveRuleDetails> CreateIncentiveRuleAsync(CreateWorkerIncentiveRuleRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveRuleManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        if (request.IncludeUntestedCollections && !TenantContext.IsOwner)
            throw new UnauthorizedAccessException("Only the dairy owner can create an incentive rule that includes untested milk.");
        var code = request.RuleCode.Trim().ToUpperInvariant();
        if (request.EffectiveTo < request.EffectiveFrom) throw new OperationalOperationException("Incentive rule end date must be on or after its start date.");
        if (await Db.WorkerIncentiveRules.AnyAsync(x => x.TenantId == tenantId && x.RuleCode == code && x.EffectiveFrom == request.EffectiveFrom, ct))
            throw new OperationalOperationException("An incentive rule version with this code and effective date already exists.");
        var rule = new WorkerIncentiveRule { TenantId = tenantId, RuleCode = code, Name = request.Name.Trim(),
            EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo,
            RatePerAcceptedLitre = request.RatePerAcceptedLitre, IncludeUntestedCollections = request.IncludeUntestedCollections,
            CreatedBy = actor, Status = WorkerIncentiveRuleStatus.Draft };
        Touch(rule); Db.WorkerIncentiveRules.Add(rule);
        AddAudit(tenantId, "WorkerIncentiveRule", rule.Id, "IncentiveRuleCreated", actor,
            $"code={code}; effective={rule.EffectiveFrom}..{rule.EffectiveTo}; rate={rule.RatePerAcceptedLitre}; includeUntested={rule.IncludeUntestedCollections}.");
        await Db.SaveChangesAsync(ct); return ToRule(rule);
    }

    public async Task<WorkerIncentiveRuleDetails> ApproveIncentiveRuleAsync(Guid ruleId, string reason, string expectedRowVersion, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var rule = await Db.WorkerIncentiveRules.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == ruleId, ct)
            ?? throw new OperationalOperationException("Incentive rule was not found.");
        ApplyExpectedVersion(rule.RowVersion, expectedRowVersion);
        if (rule.Status != WorkerIncentiveRuleStatus.Draft) throw new OperationalOperationException("Only draft incentive rules can be approved.");
        if (rule.IncludeUntestedCollections && !TenantContext.IsOwner)
            throw new UnauthorizedAccessException("Only the dairy owner can approve a rule that includes untested milk.");
        var activeRules = await Db.WorkerIncentiveRules.Where(x => x.TenantId == tenantId && x.Id != rule.Id
            && x.Status == WorkerIncentiveRuleStatus.Approved && x.EffectiveFrom <= (rule.EffectiveTo ?? DateOnly.MaxValue)
            && (x.EffectiveTo == null || x.EffectiveTo >= rule.EffectiveFrom)).ToListAsync(ct);
        var priorRules = activeRules.Where(x => x.EffectiveFrom < rule.EffectiveFrom).ToList();
        if (activeRules.Except(priorRules).Any())
            throw new OperationalOperationException("This rule overlaps an already approved future version. Choose non-overlapping effective dates.");
        foreach (var prior in priorRules)
        {
            if (priorRules.Count > 1) throw new OperationalOperationException("Approved rule history overlaps already. Resolve the overlapping versions before adding another.");
            prior.EffectiveTo = rule.EffectiveFrom.AddDays(-1);
            Touch(prior);
            AddAudit(tenantId, "WorkerIncentiveRule", prior.Id, "IncentiveRuleSuperseded", actor,
                $"Rule {rule.RuleCode} approved effective {rule.EffectiveFrom}; prior rule end date set to {prior.EffectiveTo}.");
        }
        rule.Status = WorkerIncentiveRuleStatus.Approved; rule.ApprovedBy = actor; rule.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(rule);
        AddAudit(tenantId, "WorkerIncentiveRule", rule.Id, "IncentiveRuleApproved", actor,
            $"reason={reason.Trim()}; includeUntested={rule.IncludeUntestedCollections}.");
        await Db.SaveChangesAsync(ct); return ToRule(rule);
    }

    public async Task<IReadOnlyList<WorkerIncentiveRuleDetails>> GetIncentiveRulesAsync(CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        var tenantId = RequireTenantId();
        return await Db.WorkerIncentiveRules.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.EffectiveFrom).Select(x => new WorkerIncentiveRuleDetails(x.Id, x.RuleCode, x.Name,
                x.EffectiveFrom, x.EffectiveTo, x.RatePerAcceptedLitre, x.IncludeUntestedCollections, x.Status,
                x.ApprovedBy, x.ApprovedAtUtc, Convert.ToBase64String(x.RowVersion))).ToListAsync(ct);
    }

    private static WorkerIncentiveRuleDetails ToRule(WorkerIncentiveRule x) => new(x.Id, x.RuleCode, x.Name,
        x.EffectiveFrom, x.EffectiveTo, x.RatePerAcceptedLitre, x.IncludeUntestedCollections,
        x.Status, x.ApprovedBy, x.ApprovedAtUtc, Convert.ToBase64String(x.RowVersion));

    public async Task<WorkerIncentiveCalculationDetails> CalculateIncentivesAsync(CalculateWorkerIncentivesRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveRuleManage, ct);
        if (request.IdempotencyKey == Guid.Empty || request.PeriodStart > request.PeriodEnd || request.PeriodEnd.DayNumber - request.PeriodStart.DayNumber > 366)
            throw new OperationalOperationException("Enter a unique idempotency key and a valid incentive date range of at most one year.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == request.WorkerId && x.TenantId == tenantId
            && x.EmploymentStatus != WorkerEmploymentStatus.Terminated, ct)
            ?? throw new OperationalOperationException("Eligible worker was not found.");
        if (!worker.CollectorId.HasValue) throw new OperationalOperationException("This worker is not linked to a collector, so milk collection incentive cannot be calculated.");
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await Db.WorkerIncentiveCalculations.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) { var detail = await GetIncentiveDetailsAsync(existing.Id, ct); await transaction.CommitAsync(ct); return detail; }
        var rule = await Db.WorkerIncentiveRules.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Status == WorkerIncentiveRuleStatus.Approved && x.EffectiveFrom <= request.PeriodStart
            && (x.EffectiveTo == null || x.EffectiveTo >= request.PeriodEnd), ct)
            ?? throw new OperationalOperationException("No single approved incentive rule covers this full period. Split the calculation at the rule version boundary.");
        var collections = await Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.CollectorId == worker.CollectorId && x.CollectionDate >= request.PeriodStart && x.CollectionDate <= request.PeriodEnd
            && x.CollectionStatus != MilkCollectionStatus.RequiresReview && x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded)
            .OrderBy(x => x.CollectionDate).ThenBy(x => x.CollectionTimeUtc).ToListAsync(ct);
        var ids = collections.Select(x => x.Id).ToArray();
        var decisions = ids.Length == 0 ? [] : await Db.MilkQualityDecisions.AsNoTracking().Where(x => x.TenantId == tenantId && ids.Contains(x.MilkCollectionId))
            .OrderBy(x => x.SequenceNumber).ToListAsync(ct);
        var latestDecision = decisions.GroupBy(x => x.MilkCollectionId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.SequenceNumber).First());
        var qualityPolicies = await Db.TenantQualityConfigurations.AsNoTracking().Where(x => x.TenantId == tenantId && x.EffectiveFrom <= request.PeriodEnd)
            .OrderBy(x => x.EffectiveFrom).ToListAsync(ct);
        var receiptAccepted = ids.Length == 0 ? new Dictionary<Guid, decimal>() : await (from source in Db.MilkReceiptSources.AsNoTracking()
            join receipt in Db.MilkReceipts.AsNoTracking() on new { Id = source.ReceiptId, source.TenantId } equals new { Id = receipt.Id, receipt.TenantId }
            where source.TenantId == tenantId && source.MilkCollectionId != null && ids.Contains(source.MilkCollectionId.Value)
                && receipt.Status == MilkReceiptStatus.Posted
            group source by source.MilkCollectionId!.Value into g select new { Id = g.Key, Litres = g.Sum(x => x.AcceptedQuantityLitres) })
            .ToDictionaryAsync(x => x.Id, x => x.Litres, ct);
        var excluded = ids.Length == 0 ? new HashSet<Guid>() : (await Db.WorkerCollectionIncentiveExclusions.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == WorkerCollectionExclusionStatus.Approved && ids.Contains(x.MilkCollectionId))
            .Select(x => x.MilkCollectionId).ToListAsync(ct)).ToHashSet();
        var lines = new List<WorkerIncentiveCalculationLine>(); decimal litresTotal = 0m; decimal amountTotal = 0m;
        foreach (var collection in collections)
        {
            if (excluded.Contains(collection.Id)) continue;
            var policy = qualityPolicies.LastOrDefault(x => x.EffectiveFrom <= collection.CollectionDate);
            var testingRequired = policy?.QualityTestingRequired ?? true;
            decimal accepted;
            Guid? decisionId = null;
            if (latestDecision.TryGetValue(collection.Id, out var decision))
            {
                decisionId = decision.Id;
                if (decision.Status is not (MilkQualityDecisionStatus.Accepted or MilkQualityDecisionStatus.PartiallyAccepted)) continue;
                accepted = Math.Min(collection.QuantityLitres, decision.AcceptedQuantityLitres);
            }
            else
            {
                if (testingRequired || !rule.IncludeUntestedCollections) continue;
                accepted = collection.QuantityLitres;
            }
            if (receiptAccepted.TryGetValue(collection.Id, out var physicalAccepted)) accepted = Math.Min(accepted, physicalAccepted);
            if (accepted <= 0m) continue;
            var amount = decimal.Round(accepted * rule.RatePerAcceptedLitre, 2, MidpointRounding.AwayFromZero);
            var snapshot = JsonSerializer.Serialize(new { collection.Id, collection.CollectionDate, collection.CollectionTimeUtc,
                collection.CollectorId, collection.QuantityLitres, AcceptedLitres = accepted, DecisionId = decisionId,
                RuleId = rule.Id, RuleVersion = rule.EffectiveFrom, rule.RatePerAcceptedLitre, testingRequired });
            lines.Add(new WorkerIncentiveCalculationLine { TenantId = tenantId, MilkCollectionId = collection.Id,
                QualityDecisionId = decisionId, EligibleLitres = accepted, RatePerLitre = rule.RatePerAcceptedLitre,
                Amount = amount, SnapshotJson = snapshot });
            litresTotal += accepted; amountTotal += amount;
        }
        var calculation = new WorkerIncentiveCalculation { TenantId = tenantId, WorkerId = worker.Id, RuleId = rule.Id,
            PeriodStart = request.PeriodStart, PeriodEnd = request.PeriodEnd, Status = WorkerIncentiveStatus.PendingApproval,
            AcceptedLitres = litresTotal, Amount = amountTotal, IdempotencyKey = request.IdempotencyKey, CreatedBy = actor };
        Touch(calculation);
        foreach (var line in lines) line.CalculationId = calculation.Id;
        Db.WorkerIncentiveCalculations.Add(calculation); Db.WorkerIncentiveCalculationLines.AddRange(lines);
        AddAudit(tenantId, "WorkerIncentiveCalculation", calculation.Id, "IncentiveCalculated", actor,
            $"worker={worker.Id}; rule={rule.Id}; period={request.PeriodStart}..{request.PeriodEnd}; collections={lines.Count}; litres={litresTotal}; amount={amountTotal}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return await GetIncentiveDetailsAsync(calculation.Id, ct);
    }

    public async Task<WorkerIncentiveCalculationDetails> ReviewIncentivesAsync(Guid calculationId,
        ReviewWorkerIncentiveRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerIncentiveCalculations.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == calculationId, ct)
            ?? throw new OperationalOperationException("Incentive calculation was not found.");
        ApplyExpectedVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != WorkerIncentiveStatus.PendingApproval) throw new OperationalOperationException("This incentive calculation has already been reviewed.");
        row.Status = request.Approve ? WorkerIncentiveStatus.Approved : WorkerIncentiveStatus.Reversed;
        row.ApprovedBy = actor; row.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        AddAudit(tenantId, "WorkerIncentiveCalculation", row.Id, request.Approve ? "IncentiveApproved" : "IncentiveRejected", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return await GetIncentiveDetailsAsync(row.Id, ct);
    }

    public async Task<IReadOnlyList<WorkerIncentiveCalculationDetails>> SearchIncentivesAsync(DateOnly from, DateOnly to,
        Guid? workerId, WorkerIncentiveStatus? status, int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize); await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        var tenantId = RequireTenantId();
        if (from > to) throw new OperationalOperationException("Incentive date range is invalid.");
        var query = Db.WorkerIncentiveCalculations.Where(x => x.TenantId == tenantId && x.PeriodStart <= to && x.PeriodEnd >= from);
        if (workerId.HasValue) query = query.Where(x => x.WorkerId == workerId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var ids = await query.OrderByDescending(x => x.PeriodStart).ThenBy(x => x.WorkerId).Skip((page - 1) * pageSize).Take(pageSize).Select(x => x.Id).ToListAsync(ct);
        var result = new List<WorkerIncentiveCalculationDetails>(ids.Count);
        foreach (var id in ids) result.Add(await GetIncentiveDetailsAsync(id, ct));
        return result;
    }

    private async Task<WorkerIncentiveCalculationDetails> GetIncentiveDetailsAsync(Guid id, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var row = await Db.WorkerIncentiveCalculations.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct)
            ?? throw new OperationalOperationException("Incentive calculation was not found.");
        var worker = await Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == row.WorkerId).Select(x => x.FullName).SingleAsync(ct);
        var rule = await Db.WorkerIncentiveRules.AsNoTracking().Where(x => x.TenantId == tenantId && x.Id == row.RuleId)
            .Select(x => x.RuleCode).SingleAsync(ct);
        var lines = await Db.WorkerIncentiveCalculationLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.CalculationId == id)
            .OrderBy(x => x.MilkCollectionId).Select(x => new WorkerIncentiveLineDetails(x.MilkCollectionId, x.QualityDecisionId,
                x.EligibleLitres, x.RatePerLitre, x.Amount)).ToListAsync(ct);
        var adjustments = await Db.WorkerIncentiveAdjustments.AsNoTracking().Where(x => x.TenantId == tenantId && x.CalculationId == id)
            .OrderBy(x => x.RequestedAtUtc).Select(x => new WorkerIncentiveAdjustmentDetails(x.Id, x.CalculationId,
                x.AmountDelta, x.Reason, x.Status, x.RequestedBy, x.RequestedAtUtc, x.ApprovedBy, x.ApprovedAtUtc,
                Convert.ToBase64String(x.RowVersion))).ToListAsync(ct);
        return new(row.Id, row.WorkerId, worker, row.RuleId, rule, row.PeriodStart, row.PeriodEnd, row.Status,
            row.AcceptedLitres, row.Amount, row.ApprovedBy, row.ApprovedAtUtc, Convert.ToBase64String(row.RowVersion), lines, adjustments);
    }

    public async Task<WorkerIncentiveAdjustmentDetails> CreateIncentiveAdjustmentAsync(Guid calculationId,
        CreateWorkerIncentiveAdjustmentRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveRuleManage, ct);
        var delta = decimal.Round(request.AmountDelta, 2, MidpointRounding.AwayFromZero);
        if (delta == 0m || delta > 999_999_999.99m || delta < -999_999_999.99m) throw new OperationalOperationException("Incentive adjustment must be non-zero and within the supported limit.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3 || request.Reason.Trim().Length > 500)
            throw new OperationalOperationException("An adjustment reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var calculation = await Db.WorkerIncentiveCalculations.SingleOrDefaultAsync(x => x.Id == calculationId && x.TenantId == tenantId
            && x.Status == WorkerIncentiveStatus.Approved, ct) ?? throw new OperationalOperationException("Only approved incentive calculations can be adjusted.");
        var row = new WorkerIncentiveAdjustment { TenantId = tenantId, CalculationId = calculationId,
            AmountDelta = delta, Reason = request.Reason.Trim(), RequestedBy = actor };
        Touch(row); Db.WorkerIncentiveAdjustments.Add(row);
        AddAudit(tenantId, "WorkerIncentiveAdjustment", row.Id, "IncentiveAdjustmentRequested", actor,
            $"calculation={calculationId}; delta={row.AmountDelta}; reason={row.Reason}.");
        await Db.SaveChangesAsync(ct); return ToIncentiveAdjustment(row);
    }

    public async Task<WorkerIncentiveAdjustmentDetails> ReviewIncentiveAdjustmentAsync(Guid adjustmentId, bool approve, string reason,
        string expectedRowVersion, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3 || reason.Trim().Length > 500)
            throw new OperationalOperationException("A review reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerIncentiveAdjustments.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == adjustmentId, ct)
            ?? throw new OperationalOperationException("Incentive adjustment was not found.");
        ApplyExpectedVersion(row.RowVersion, expectedRowVersion);
        if (row.Status != WorkerPayrollAdjustmentStatus.PendingApproval) throw new OperationalOperationException("This incentive adjustment has already been reviewed.");
        row.Status = approve ? WorkerPayrollAdjustmentStatus.Approved : WorkerPayrollAdjustmentStatus.Rejected;
        row.ApprovedBy = actor; row.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        if (approve)
        {
            var calculation = await Db.WorkerIncentiveCalculations.SingleAsync(x => x.TenantId == tenantId && x.Id == row.CalculationId, ct);
            var coveringPeriod = await Db.WorkerPayrollPeriods.Where(x => x.TenantId == tenantId
                && x.PeriodStart <= calculation.PeriodEnd && x.PeriodEnd >= calculation.PeriodStart
                && x.Status != WorkerPayrollStatus.Cancelled).OrderByDescending(x => x.PeriodStart).FirstOrDefaultAsync(ct);
            if (coveringPeriod is not null && coveringPeriod.Status == WorkerPayrollStatus.Draft)
            {
                var line = await Db.WorkerPayrollLines.SingleOrDefaultAsync(x => x.TenantId == tenantId
                    && x.PayrollPeriodId == coveringPeriod.Id && x.WorkerId == calculation.WorkerId, ct);
                if (line is not null)
                {
                    var adjustedIncentive = Math.Max(0m, line.IncentiveAmount + row.AmountDelta);
                    var appliedDelta = adjustedIncentive - line.IncentiveAmount;
                    line.IncentiveAmount = adjustedIncentive;
                    line.GrossAmount = Math.Max(0m, line.GrossAmount + appliedDelta);
                    line.NetAmount = Math.Max(0m, line.GrossAmount - line.Deductions);
                    line.CalculationSnapshotJson += $"\nIncentiveAdjustment:{row.Id:N}|{row.AmountDelta}|{row.Reason}";
                    coveringPeriod.TotalGross = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == coveringPeriod.Id).SumAsync(x => (decimal?)x.GrossAmount, ct) ?? 0m;
                    coveringPeriod.TotalNet = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == coveringPeriod.Id).SumAsync(x => (decimal?)x.NetAmount, ct) ?? 0m;
                    Touch(coveringPeriod);
                }
            }
            else if (coveringPeriod is not null)
            {
                var payrollAdjustment = new WorkerPayrollAdjustment
                {
                    TenantId = tenantId, PayrollPeriodId = coveringPeriod.Id, WorkerId = calculation.WorkerId,
                    Kind = WorkerPayrollAdjustmentKind.PostPayrollCorrection, AmountDelta = row.AmountDelta,
                    Reason = $"Approved incentive adjustment: {row.Reason}", RequestedBy = actor, ApprovedBy = actor,
                    ApprovedAtUtc = DateTimeOffset.UtcNow, Status = WorkerPayrollAdjustmentStatus.Approved
                };
                Touch(payrollAdjustment);
                Db.WorkerPayrollAdjustments.Add(payrollAdjustment);
            }
        }
        AddAudit(tenantId, "WorkerIncentiveAdjustment", row.Id, approve ? "IncentiveAdjustmentApproved" : "IncentiveAdjustmentRejected", actor, reason.Trim());
        await Db.SaveChangesAsync(ct); return ToIncentiveAdjustment(row);
    }

    private static WorkerIncentiveAdjustmentDetails ToIncentiveAdjustment(WorkerIncentiveAdjustment x)
        => new(x.Id, x.CalculationId, x.AmountDelta, x.Reason, x.Status, x.RequestedBy, x.RequestedAtUtc,
            x.ApprovedBy, x.ApprovedAtUtc, Convert.ToBase64String(x.RowVersion));

    public async Task<WorkerCollectionIncentiveExclusionDetails> RequestCollectionExclusionAsync(Guid collectionId,
        WorkerCollectionIncentiveExclusionRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveRuleManage, ct);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3 || request.Reason.Trim().Length > 500)
            throw new OperationalOperationException("An exclusion reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var collection = await Db.MilkCollections.SingleOrDefaultAsync(x => x.Id == collectionId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Milk collection was not found.");
        if (await Db.WorkerIncentiveCalculationLines.AnyAsync(x => x.TenantId == tenantId && x.MilkCollectionId == collectionId, ct))
            throw new OperationalOperationException("This collection already has an incentive snapshot. Create a negative adjustment against its calculation to preserve the financial history.");
        var row = new WorkerCollectionIncentiveExclusion { TenantId = tenantId, MilkCollectionId = collectionId,
            Reason = request.Reason.Trim(), RequestedBy = actor };
        Touch(row); Db.WorkerCollectionIncentiveExclusions.Add(row);
        AddAudit(tenantId, "WorkerCollectionIncentiveExclusion", row.Id, "CollectionExclusionRequested", actor, $"collection={collection.Id}; {row.Reason}");
        await Db.SaveChangesAsync(ct); return ToExclusion(row);
    }

    public async Task<WorkerCollectionIncentiveExclusionDetails> ReviewCollectionExclusionAsync(Guid exclusionId,
        ReviewWorkerCollectionExclusionRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3 || request.Reason.Trim().Length > 500)
            throw new OperationalOperationException("A review reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerCollectionIncentiveExclusions.SingleOrDefaultAsync(x => x.Id == exclusionId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Collection exclusion request was not found.");
        ApplyExpectedVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != WorkerCollectionExclusionStatus.PendingApproval) throw new OperationalOperationException("This exclusion has already been reviewed.");
        row.Status = request.Approve ? WorkerCollectionExclusionStatus.Approved : WorkerCollectionExclusionStatus.Rejected;
        row.ReviewedBy = actor; row.ReviewedAtUtc = DateTimeOffset.UtcNow; row.ReviewReason = request.Reason.Trim(); Touch(row);
        AddAudit(tenantId, "WorkerCollectionIncentiveExclusion", row.Id, request.Approve ? "CollectionExclusionApproved" : "CollectionExclusionRejected", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return ToExclusion(row);
    }

    private static WorkerCollectionIncentiveExclusionDetails ToExclusion(WorkerCollectionIncentiveExclusion x)
        => new(x.Id, x.MilkCollectionId, x.Status, x.Reason, x.RequestedBy, x.RequestedAtUtc,
            x.ReviewedBy, x.ReviewedAtUtc, x.ReviewReason, Convert.ToBase64String(x.RowVersion));

    public async Task<IReadOnlyList<WorkerCollectionIncentiveExclusionDetails>> SearchCollectionExclusionsAsync(
        WorkerCollectionExclusionStatus? status, int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize);
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.IncentiveApprove, ct);
        var tenantId = RequireTenantId();
        var query = Db.WorkerCollectionIncentiveExclusions.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        return await query.OrderByDescending(x => x.RequestedAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new WorkerCollectionIncentiveExclusionDetails(x.Id, x.MilkCollectionId, x.Status,
                x.Reason, x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc, x.ReviewReason,
                Convert.ToBase64String(x.RowVersion))).ToListAsync(ct);
    }
}
