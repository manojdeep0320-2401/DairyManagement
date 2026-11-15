using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class WorkerWorkforceService
{
    public async Task<WorkerCompensationRateDetails> SetCompensationAsync(SetWorkerCompensationRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.CompensationManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == request.WorkerId && x.TenantId == tenantId
            && x.EmploymentStatus != WorkerEmploymentStatus.Terminated, ct)
            ?? throw new OperationalOperationException("Active worker was not found.");
        var overlap = await Db.WorkerCompensationRateHistory.AnyAsync(x => x.TenantId == tenantId && x.WorkerId == worker.Id
            && x.EffectiveFrom == request.EffectiveFrom, ct);
        if (overlap) throw new OperationalOperationException("A compensation rate already starts on this date. Choose another effective date.");
        var open = await Db.WorkerCompensationRateHistory.Where(x => x.TenantId == tenantId && x.WorkerId == worker.Id
            && (x.EffectiveTo == null || x.EffectiveTo >= request.EffectiveFrom)).OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct);
        if (open.Any(x => x.EffectiveFrom > request.EffectiveFrom))
            throw new OperationalOperationException("A future compensation rate already exists. Set the new rate after the latest effective start date.");
        foreach (var previous in open)
        {
            if (previous.EffectiveFrom < request.EffectiveFrom) previous.EffectiveTo = request.EffectiveFrom.AddDays(-1);
            else throw new OperationalOperationException("The effective date overlaps an existing compensation rate.");
        }
        var row = new WorkerCompensationRateHistory { TenantId = tenantId, WorkerId = worker.Id,
            Type = request.Type, RateAmount = decimal.Round(request.RateAmount, 2, MidpointRounding.AwayFromZero),
            EffectiveFrom = request.EffectiveFrom, CurrencyCode = "INR", ChangeReason = request.ChangeReason.Trim(), ChangedBy = actor };
        Db.WorkerCompensationRateHistory.Add(row);
        AddAudit(tenantId, "WorkerCompensationRateHistory", row.Id, "CompensationRateChanged", actor,
            $"worker={worker.Id}; type={row.Type}; amount={row.RateAmount}; effective={row.EffectiveFrom}; reason={row.ChangeReason}.");
        await Db.SaveChangesAsync(ct);
        return new(row.Id, row.WorkerId, row.Type, row.RateAmount, row.CurrencyCode, row.EffectiveFrom,
            row.EffectiveTo, row.ChangedBy, row.ChangedAtUtc);
    }

    public async Task<IReadOnlyList<WorkerCompensationRateDetails>> GetCompensationHistoryAsync(Guid workerId, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == workerId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Worker was not found.");
        var self = worker.ApplicationUserId == TenantContext.UserId || (worker.CollectorId.HasValue
            && await Db.Collectors.AnyAsync(x => x.Id == worker.CollectorId && x.TenantId == tenantId && x.ApplicationUserId == TenantContext.UserId, ct));
        if (!TenantContext.IsOwner && !(TenantContext.IsManager && await _permissions.HasAsync(TenantMilkCollectionPermission.CompensationManage, ct)) && !self)
            throw new UnauthorizedAccessException("Compensation history is restricted to the worker and authorized payroll staff.");
        return await Db.WorkerCompensationRateHistory.AsNoTracking().Where(x => x.TenantId == worker.TenantId && x.WorkerId == workerId)
            .OrderByDescending(x => x.EffectiveFrom).Select(x => new WorkerCompensationRateDetails(x.Id, x.WorkerId, x.Type,
                x.RateAmount, x.CurrencyCode, x.EffectiveFrom, x.EffectiveTo, x.ChangedBy, x.ChangedAtUtc)).ToListAsync(ct);
    }

    public async Task<WorkerPayrollDetails> GeneratePayrollAsync(GenerateWorkerPayrollRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.PayrollGenerate, ct);
        if (request.Year is < 2000 or > 9999 || request.Month is < 1 or > 12 || request.IdempotencyKey == Guid.Empty)
            throw new OperationalOperationException("Enter a valid payroll month and unique idempotency key.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var now = DateTimeOffset.UtcNow; var zone = GetTenantTimeZone(tenantId);
        var periodStart = new DateOnly(request.Year, request.Month, 1); var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var priorByKey = await Db.WorkerPayrollPeriods.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (priorByKey is not null) { var detail = await GetPayrollDetailsAsync(priorByKey.Id, ct); await transaction.CommitAsync(ct); return detail; }
        if (await Db.WorkerPayrollPeriods.AnyAsync(x => x.TenantId == tenantId && x.Year == request.Year && x.Month == request.Month, ct))
            throw new OperationalOperationException("Payroll already exists for this tenant-local month. Open the existing payroll instead of generating a duplicate.");
        if (await (from attendance in Db.WorkerAttendances
            join occurrence in Db.WorkerShiftOccurrences on new { attendance.ShiftOccurrenceId, attendance.TenantId } equals new { ShiftOccurrenceId = occurrence.Id, occurrence.TenantId }
            where attendance.TenantId == tenantId && attendance.Status == WorkerAttendanceStatus.PendingReview
                && occurrence.BusinessDate >= periodStart && occurrence.BusinessDate <= periodEnd
            select attendance.Id).AnyAsync(ct))
            throw new OperationalOperationException("Review pending attendance records before generating payroll.");
        var pendingIncentives = await Db.WorkerIncentiveCalculations.AnyAsync(x => x.TenantId == tenantId
            && x.Status == WorkerIncentiveStatus.PendingApproval && x.PeriodStart <= periodEnd && x.PeriodEnd >= periodStart, ct);
        if (pendingIncentives) throw new OperationalOperationException("Approve or reject pending incentive calculations before generating payroll.");
        var settings = await Db.TenantWorkforceSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? new TenantWorkforceSettings { TenantId = tenantId, UpdatedBy = "System" };
        var holidays = await Db.WorkerHolidays.Where(x => x.TenantId == tenantId && x.BusinessDate >= periodStart && x.BusinessDate <= periodEnd)
            .ToDictionaryAsync(x => x.BusinessDate, ct);
        var workers = await Db.Workers.Where(x => x.TenantId == tenantId && x.EmploymentStatus != WorkerEmploymentStatus.Terminated
            && x.JoiningDate <= periodEnd && (x.LeavingDate == null || x.LeavingDate >= periodStart)).OrderBy(x => x.WorkerCode).ToListAsync(ct);
        var period = new WorkerPayrollPeriod { TenantId = tenantId, Year = request.Year, Month = request.Month,
            PeriodStart = periodStart, PeriodEnd = periodEnd, IdempotencyKey = request.IdempotencyKey,
            CreatedBy = actor, CreatedAtUtc = now, Status = WorkerPayrollStatus.Draft };
        Touch(period); Db.WorkerPayrollPeriods.Add(period);
        await Db.SaveChangesAsync(ct);

        var lines = new List<WorkerPayrollLine>();
        foreach (var worker in workers)
        {
            var rate = await Db.WorkerCompensationRateHistory.Where(x => x.TenantId == tenantId && x.WorkerId == worker.Id
                && x.EffectiveFrom <= periodEnd && (x.EffectiveTo == null || x.EffectiveTo >= periodStart))
                .OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct);
            if (rate is null) continue;
            var scheduledDates = Enumerable.Range(0, periodEnd.DayNumber - periodStart.DayNumber + 1)
                .Select(periodStart.AddDays).Where(date => settings.WorkingDaysMask[(int)date.DayOfWeek == 0 ? 6 : (int)date.DayOfWeek - 1] == '1')
                .ToArray();
            var scheduledDays = scheduledDates.Length;
            var attendance = await (from a in Db.WorkerAttendances.AsNoTracking()
                join occurrence in Db.WorkerShiftOccurrences.AsNoTracking() on new { a.ShiftOccurrenceId, a.TenantId } equals new { ShiftOccurrenceId = occurrence.Id, occurrence.TenantId }
                where a.TenantId == tenantId && a.WorkerId == worker.Id && occurrence.BusinessDate >= periodStart && occurrence.BusinessDate <= periodEnd
                select new { occurrence.BusinessDate, a.Status }).ToListAsync(ct);
            var payableAttendance = attendance.GroupBy(x => x.BusinessDate).ToDictionary(g => g.Key,
                g => g.Any(x => x.Status == WorkerAttendanceStatus.Present) ? 1m
                    : g.Any(x => x.Status == WorkerAttendanceStatus.HalfDay) ? .5m : 0m);
            var leaveRows = await (from leave in Db.WorkerLeaveRequests.AsNoTracking()
                join type in Db.WorkerLeaveTypes.AsNoTracking() on new { leave.LeaveTypeId, leave.TenantId } equals new { LeaveTypeId = type.Id, type.TenantId }
                where leave.TenantId == tenantId && leave.WorkerId == worker.Id && leave.Status == WorkerLeaveRequestStatus.Approved
                    && leave.StartDate <= periodEnd && leave.EndDate >= periodStart select new { leave, type.IsPaid }).ToListAsync(ct);
            var paidLeaveDates = new Dictionary<DateOnly, decimal>(); var unpaidLeaveDates = new Dictionary<DateOnly, decimal>();
            foreach (var item in leaveRows)
            {
                for (var date = item.leave.StartDate < periodStart ? periodStart : item.leave.StartDate;
                    date <= (item.leave.EndDate > periodEnd ? periodEnd : item.leave.EndDate); date = date.AddDays(1))
                {
                    var value = item.leave.Duration == WorkerLeaveDuration.HalfDay ? .5m : 1m;
                    var target = item.IsPaid ? paidLeaveDates : unpaidLeaveDates;
                    target[date] = Math.Max(target.GetValueOrDefault(date), value);
                }
            }
            decimal payableDays = 0m, paidLeave = 0m, unpaidLeave = 0m;
            foreach (var date in scheduledDates)
            {
                if (date < worker.JoiningDate || (worker.LeavingDate.HasValue && date > worker.LeavingDate.Value)) continue;
                var worked = payableAttendance.GetValueOrDefault(date);
                var leavePaid = Math.Max(0m, paidLeaveDates.GetValueOrDefault(date) - worked);
                var leaveUnpaid = Math.Max(0m, unpaidLeaveDates.GetValueOrDefault(date) - Math.Max(worked, paidLeaveDates.GetValueOrDefault(date)));
                paidLeave += leavePaid; unpaidLeave += leaveUnpaid;
                var holidayCredit = settings.PaidHolidaysCountAsPayableDay && holidays.TryGetValue(date, out var holiday) && holiday.IsPaid ? 1m : 0m;
                payableDays += Math.Min(1m, Math.Max(Math.Max(worked, paidLeaveDates.GetValueOrDefault(date)), holidayCredit));
            }
            payableDays = Math.Min(payableDays, scheduledDays);

            var overtimeRows = await (from o in Db.WorkerOvertimeRequests.AsNoTracking()
                join a in Db.WorkerAttendances.AsNoTracking() on new { o.AttendanceId, o.TenantId } equals new { AttendanceId = a.Id, a.TenantId }
                join occurrence in Db.WorkerShiftOccurrences.AsNoTracking() on new { a.ShiftOccurrenceId, a.TenantId } equals new { ShiftOccurrenceId = occurrence.Id, occurrence.TenantId }
                where o.TenantId == tenantId && a.WorkerId == worker.Id && o.Status == WorkerOvertimeStatus.Approved
                    && occurrence.BusinessDate >= periodStart && occurrence.BusinessDate <= periodEnd
                select new { o.ApprovedMinutes, occurrence.BusinessDate }).ToListAsync(ct);
            var overtimeMinutes = overtimeRows.Sum(x => x.ApprovedMinutes);
            var baseDaily = rate.Type == WorkerCompensationType.MonthlySalary
                ? (scheduledDays > 0 ? rate.RateAmount / scheduledDays : 0m) : rate.RateAmount;
            var overtimeAmount = settings.OvertimeHourlyRateMultiplier > 0 && scheduledDays > 0
                ? decimal.Round(baseDaily / 8m * settings.OvertimeHourlyRateMultiplier * overtimeMinutes / 60m, 2, MidpointRounding.AwayFromZero) : 0m;
            var incentive = await (from calc in Db.WorkerIncentiveCalculations
                where calc.TenantId == tenantId && calc.WorkerId == worker.Id && calc.Status == WorkerIncentiveStatus.Approved
                    && calc.PeriodStart >= periodStart && calc.PeriodEnd <= periodEnd
                select (decimal?)calc.Amount).SumAsync(ct) ?? 0m;
            incentive += await (from adjustment in Db.WorkerIncentiveAdjustments
                join calc in Db.WorkerIncentiveCalculations on new { adjustment.CalculationId, adjustment.TenantId } equals new { CalculationId = calc.Id, calc.TenantId }
                where adjustment.TenantId == tenantId && calc.WorkerId == worker.Id && adjustment.Status == WorkerPayrollAdjustmentStatus.Approved
                    && calc.PeriodStart >= periodStart && calc.PeriodEnd <= periodEnd
                select (decimal?)adjustment.AmountDelta).SumAsync(ct) ?? 0m;
            var carryAdjustments = await (from adjustment in Db.WorkerPayrollAdjustments
                join oldPeriod in Db.WorkerPayrollPeriods on new { adjustment.PayrollPeriodId, adjustment.TenantId } equals new { PayrollPeriodId = oldPeriod.Id, oldPeriod.TenantId }
                where adjustment.TenantId == tenantId && adjustment.WorkerId == worker.Id && adjustment.Kind == WorkerPayrollAdjustmentKind.PostPayrollCorrection
                    && adjustment.Status == WorkerPayrollAdjustmentStatus.Approved && (oldPeriod.Status == WorkerPayrollStatus.Approved
                        || oldPeriod.Status == WorkerPayrollStatus.PartiallyPaid || oldPeriod.Status == WorkerPayrollStatus.Paid)
                    && oldPeriod.PeriodStart < periodStart
                select adjustment).ToListAsync(ct);
            var carryDelta = carryAdjustments.Sum(x => x.AmountDelta);
            foreach (var item in carryAdjustments) item.PayrollPeriodId = period.Id;
            var ordinaryAdjustments = await Db.WorkerPayrollAdjustments.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id
                && x.WorkerId == worker.Id && x.Status == WorkerPayrollAdjustmentStatus.Approved
                && (x.Kind == WorkerPayrollAdjustmentKind.Allowance || x.Kind == WorkerPayrollAdjustmentKind.Deduction)).ToListAsync(ct);
            var allowances = ordinaryAdjustments.Where(x => x.Kind == WorkerPayrollAdjustmentKind.Allowance).Sum(x => x.AmountDelta);
            var deductions = ordinaryAdjustments.Where(x => x.Kind == WorkerPayrollAdjustmentKind.Deduction).Sum(x => x.AmountDelta);
            var grossBase = rate.Type == WorkerCompensationType.MonthlySalary
                ? decimal.Round(rate.RateAmount * (scheduledDays == 0 ? 0m : payableDays / scheduledDays), 2, MidpointRounding.AwayFromZero)
                : decimal.Round(rate.RateAmount * payableDays, 2, MidpointRounding.AwayFromZero);
            var gross = Math.Max(0m, grossBase + overtimeAmount + incentive + allowances + Math.Max(0m, carryDelta));
            deductions += Math.Max(0m, -carryDelta);
            var net = Math.Max(0m, decimal.Round(gross - deductions, 2, MidpointRounding.AwayFromZero));
            var snapshot = JsonSerializer.Serialize(new { rate.Id, rate.Type, rate.RateAmount, rate.EffectiveFrom, settings.WorkingDaysMask,
                ScheduledDays = scheduledDays, PayableDays = payableDays, PaidLeaveDays = paidLeave, UnpaidLeaveDays = unpaidLeave,
                Attendance = payableAttendance, ApprovedOvertimeMinutes = overtimeMinutes, OvertimeRateMultiplier = settings.OvertimeHourlyRateMultiplier,
                IncentiveAmount = incentive, Allowances = allowances, Deductions = deductions, CarryForwardCorrection = carryDelta,
                TenantZone = zone.Id, PeriodStart = periodStart, PeriodEnd = periodEnd });
            lines.Add(new WorkerPayrollLine { TenantId = tenantId, PayrollPeriodId = period.Id, WorkerId = worker.Id,
                CompensationRateId = rate.Id, CompensationType = rate.Type, BaseRate = rate.RateAmount,
                ScheduledDays = scheduledDays, PayableDays = payableDays, PaidLeaveDays = paidLeave, UnpaidLeaveDays = unpaidLeave,
                ApprovedOvertimeMinutes = overtimeMinutes, OvertimeAmount = overtimeAmount, IncentiveAmount = incentive,
                Allowances = allowances + Math.Max(0m, carryDelta), Deductions = deductions, GrossAmount = gross, NetAmount = net,
                CalculationSnapshotJson = snapshot });
        }
        if (lines.Count == 0) throw new OperationalOperationException("No workers have an effective compensation rate for this payroll month.");
        Db.WorkerPayrollLines.AddRange(lines);
        period.TotalGross = lines.Sum(x => x.GrossAmount); period.TotalDeductions = lines.Sum(x => x.Deductions);
        period.TotalNet = lines.Sum(x => x.NetAmount); period.TotalPaid = 0m;
        Touch(period);
        AddAudit(tenantId, "WorkerPayrollPeriod", period.Id, "PayrollGenerated", actor,
            $"period={request.Year}-{request.Month:00}; workers={lines.Count}; gross={period.TotalGross}; deductions={period.TotalDeductions}; net={period.TotalNet}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return await GetPayrollDetailsAsync(period.Id, ct);
    }

    public async Task<IReadOnlyList<WorkerPayrollDetails>> SearchPayrollAsync(int? year, int? month, WorkerPayrollStatus? status,
        int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize);
        var tenantId = RequireTenantId(); var query = Db.WorkerPayrollPeriods.Where(x => x.TenantId == tenantId);
        var canViewAll = TenantContext.IsOwner || TenantContext.IsManager
            && await _permissions.HasAsync(TenantMilkCollectionPermission.PayrollView, ct);
        Guid? ownWorkerId = null;
        if (!canViewAll)
        {
            var worker = await FindCurrentWorkerAsync(RequireUserId(), tenantId, ct)
                ?? throw new UnauthorizedAccessException("Payroll view permission is required.");
            ownWorkerId = worker.Id;
            query = query.Where(x => Db.WorkerPayrollLines.Any(line => line.TenantId == tenantId
                && line.PayrollPeriodId == x.Id && line.WorkerId == worker.Id));
        }
        if (year.HasValue) query = query.Where(x => x.Year == year.Value);
        if (month.HasValue) query = query.Where(x => x.Month == month.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var ids = await query.OrderByDescending(x => x.Year).ThenByDescending(x => x.Month)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(x => x.Id).ToListAsync(ct);
        var result = new List<WorkerPayrollDetails>(ids.Count);
        foreach (var id in ids) result.Add(canViewAll ? await GetPayrollDetailsAsync(id, ct)
            : await GetPayrollDetailsForWorkerAsync(id, ownWorkerId!.Value, ct));
        return result;
    }

    public async Task<WorkerPayrollDetails?> GetPayrollAsync(Guid payrollPeriodId, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var period = await Db.WorkerPayrollPeriods.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == payrollPeriodId, ct);
        if (period is null) return null;
        var canViewAll = TenantContext.IsOwner || TenantContext.IsManager
            && await _permissions.HasAsync(TenantMilkCollectionPermission.PayrollView, ct);
        if (!canViewAll)
        {
            var worker = await FindCurrentWorkerAsync(RequireUserId(), tenantId, ct);
            if (worker is null) throw new UnauthorizedAccessException("Payroll view permission is required.");
            return await GetPayrollDetailsForWorkerAsync(payrollPeriodId, worker.Id, ct);
        }
        return await GetPayrollDetailsAsync(payrollPeriodId, ct);
    }

    private async Task<WorkerPayrollDetails> GetPayrollDetailsForWorkerAsync(Guid id, Guid workerId, CancellationToken ct)
    {
        var details = await GetPayrollDetailsAsync(id, ct);
        var lines = details.Lines.Where(x => x.WorkerId == workerId).ToList();
        if (lines.Count == 0) throw new UnauthorizedAccessException("You can only view your own payroll details.");
        var paid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == RequireTenantId()
            && x.PayrollPeriodId == id && x.WorkerId == workerId && x.Status == WorkerPaymentStatus.Posted)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        return details with { Lines = lines, TotalGross = lines.Sum(x => x.GrossAmount),
            TotalDeductions = lines.Sum(x => x.Deductions), TotalNet = lines.Sum(x => x.NetAmount), TotalPaid = paid,
            Payments = (details.Payments ?? []).Where(x => x.WorkerId == workerId).ToList(),
            Adjustments = (details.Adjustments ?? []).Where(x => x.WorkerId == workerId).ToList() };
    }

    public async Task<WorkerPayrollDetails> ApprovePayrollAsync(Guid payrollPeriodId, ApproveWorkerPayrollRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.PayrollApprove, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var period = await Db.WorkerPayrollPeriods.SingleOrDefaultAsync(x => x.Id == payrollPeriodId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Payroll period was not found.");
        ApplyExpectedVersion(period.RowVersion, request.ExpectedRowVersion);
        if (period.Status != WorkerPayrollStatus.Draft) throw new OperationalOperationException("Only draft payroll can be approved.");
        if (await Db.WorkerAttendanceCorrectionRequests.AnyAsync(x => x.TenantId == tenantId && x.Status == WorkerAttendanceCorrectionStatus.PendingApproval
            && Db.WorkerAttendances.Any(a => a.Id == x.AttendanceId && a.TenantId == tenantId
                && Db.WorkerShiftOccurrences.Any(o => o.Id == a.ShiftOccurrenceId && o.BusinessDate >= period.PeriodStart && o.BusinessDate <= period.PeriodEnd)), ct))
            throw new OperationalOperationException("Review attendance corrections before approving payroll.");
        if (await Db.WorkerLeaveRequests.AnyAsync(x => x.TenantId == tenantId && x.Status == WorkerLeaveRequestStatus.PendingApproval
            && x.StartDate <= period.PeriodEnd && x.EndDate >= period.PeriodStart, ct))
            throw new OperationalOperationException("Review pending leave requests before approving payroll.");
        if (await Db.WorkerOvertimeRequests.AnyAsync(x => x.TenantId == tenantId && x.Status == WorkerOvertimeStatus.PendingApproval
            && Db.WorkerAttendances.Any(a => a.Id == x.AttendanceId && a.TenantId == tenantId
                && Db.WorkerShiftOccurrences.Any(o => o.Id == a.ShiftOccurrenceId && o.BusinessDate >= period.PeriodStart && o.BusinessDate <= period.PeriodEnd)), ct))
            throw new OperationalOperationException("Review pending overtime requests before approving payroll.");
        if (await Db.WorkerPayrollAdjustments.AnyAsync(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id
            && x.Status == WorkerPayrollAdjustmentStatus.PendingApproval, ct))
            throw new OperationalOperationException("Review pending payroll adjustments before approving payroll.");
        var lines = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id).OrderBy(x => x.WorkerId).ToListAsync(ct);
        if (lines.Count == 0) throw new OperationalOperationException("Payroll has no worker lines to approve.");
        var hash = HashPayroll(lines);
        period.Status = WorkerPayrollStatus.Approved; period.ApprovedBy = actor; period.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(period);
        Db.WorkerPayrollApprovals.Add(new WorkerPayrollApproval { TenantId = tenantId, PayrollPeriodId = period.Id,
            ApprovedBy = actor, ApprovedAtUtc = DateTimeOffset.UtcNow, Reason = request.Reason.Trim(), SnapshotHash = hash });
        AddAudit(tenantId, "WorkerPayrollPeriod", period.Id, "PayrollApproved", actor,
            $"reason={request.Reason.Trim()}; lines={lines.Count}; snapshotHash={hash}.");
        await Db.SaveChangesAsync(ct); return await GetPayrollDetailsAsync(period.Id, ct);
    }

    private async Task<WorkerPayrollDetails> GetPayrollDetailsAsync(Guid id, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var period = await Db.WorkerPayrollPeriods.SingleAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        var lines = await (from line in Db.WorkerPayrollLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.PayrollPeriodId == id)
            join worker in Db.Workers.AsNoTracking() on new { line.WorkerId, line.TenantId } equals new { WorkerId = worker.Id, worker.TenantId }
            orderby worker.WorkerCode select new WorkerPayrollLineDetails(worker.Id, worker.WorkerCode, worker.FullName,
                line.CompensationType, line.BaseRate, line.ScheduledDays, line.PayableDays, line.PaidLeaveDays,
                line.UnpaidLeaveDays, line.ApprovedOvertimeMinutes, line.OvertimeAmount, line.IncentiveAmount,
                line.Allowances, line.Deductions, line.GrossAmount, line.NetAmount)).ToListAsync(ct);
        var payments = await Db.WorkerPayrollPayments.AsNoTracking().Where(x => x.TenantId == tenantId && x.PayrollPeriodId == id)
            .OrderByDescending(x => x.PaymentDate).ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new WorkerPayrollPaymentDetails(x.Id, x.PayrollPeriodId, x.WorkerId, x.Amount,
                x.Method, x.PaymentReference, x.PaymentDate, x.Status, x.RecordedBy, x.RecordedAtUtc,
                x.ReversalReason)).ToListAsync(ct);
        var adjustments = await Db.WorkerPayrollAdjustments.AsNoTracking().Where(x => x.TenantId == tenantId && x.PayrollPeriodId == id)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(ct);
        return new(period.Id, period.Year, period.Month, period.PeriodStart, period.PeriodEnd, period.Status,
            period.TotalGross, period.TotalDeductions, period.TotalNet, period.TotalPaid, period.CreatedBy,
            period.CreatedAtUtc, period.ApprovedBy, period.ApprovedAtUtc, Convert.ToBase64String(period.RowVersion), lines,
            payments, adjustments.Select(ToPayrollAdjustment).ToList());
    }

    private static string HashPayroll(IEnumerable<WorkerPayrollLine> lines)
    {
        var value = string.Join("\n", lines.OrderBy(x => x.WorkerId).Select(x => $"{x.WorkerId:N}|{x.CalculationSnapshotJson}|{x.NetAmount.ToString(CultureInfo.InvariantCulture)}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    public async Task<byte[]> GeneratePayslipPdfAsync(Guid payrollPeriodId, Guid workerId, CancellationToken ct)
    {
        var tenantId = RequireTenantId(); var worker = await RequireWorkerAsync(workerId, TenantMilkCollectionPermission.PayrollView, ct);
        var canViewAll = TenantContext.IsOwner || TenantContext.IsManager
            && await _permissions.HasAsync(TenantMilkCollectionPermission.PayrollView, ct);
        if (!canViewAll && worker.ApplicationUserId != TenantContext.UserId
            && !(worker.CollectorId.HasValue && await Db.Collectors.AnyAsync(x => x.Id == worker.CollectorId
                && x.TenantId == tenantId && x.ApplicationUserId == TenantContext.UserId, ct)))
            throw new UnauthorizedAccessException("You can only view your own payslip.");
        var period = await Db.WorkerPayrollPeriods.AsNoTracking().SingleOrDefaultAsync(x => x.Id == payrollPeriodId && x.TenantId == tenantId
            && (x.Status == WorkerPayrollStatus.Approved || x.Status == WorkerPayrollStatus.PartiallyPaid || x.Status == WorkerPayrollStatus.Paid), ct)
            ?? throw new OperationalOperationException("Payslips are available only after payroll approval.");
        var approval = await Db.WorkerPayrollApprovals.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id, ct)
            ?? throw new OperationalOperationException("Payroll approval snapshot is missing.");
        var lines = await Db.WorkerPayrollLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id).ToListAsync(ct);
        if (HashPayroll(lines) != approval.SnapshotHash) throw new OperationalOperationException("Payroll snapshot integrity check failed. Contact an administrator before sharing payslips.");
        var line = lines.SingleOrDefault(x => x.WorkerId == workerId) ?? throw new OperationalOperationException("No payslip exists for this worker in the selected period.");
        var name = worker.FullName;
        var payments = await Db.WorkerPayrollPayments.AsNoTracking().Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id
            && x.WorkerId == workerId && x.Status == WorkerPaymentStatus.Posted).OrderBy(x => x.PaymentDate).ToListAsync(ct);
        var rows = new[] {
            $"Worker: {name} ({worker.WorkerCode})",
            $"Payroll period: {period.PeriodStart:dd MMM yyyy} to {period.PeriodEnd:dd MMM yyyy}",
            $"Compensation: {line.CompensationType}  Rate: INR {line.BaseRate:0.00}",
            $"Scheduled days: {line.ScheduledDays:0.##}  Payable days: {line.PayableDays:0.##}",
            $"Paid leave: {line.PaidLeaveDays:0.##}  Unpaid leave: {line.UnpaidLeaveDays:0.##}",
            $"Overtime: {line.ApprovedOvertimeMinutes} minutes  INR {line.OvertimeAmount:0.00}",
            $"Approved incentives: INR {line.IncentiveAmount:0.00}",
            $"Allowances: INR {line.Allowances:0.00}  Deductions: INR {line.Deductions:0.00}",
            $"Gross: INR {line.GrossAmount:0.00}  Net payable: INR {line.NetAmount:0.00}",
            $"Paid to date: INR {payments.Sum(x => x.Amount):0.00}  Outstanding: INR {Math.Max(0m, line.NetAmount - payments.Sum(x => x.Amount)):0.00}",
            $"Approval: {period.ApprovedBy} at {period.ApprovedAtUtc:O}"
        };
        AddAudit(tenantId, "WorkerPayrollPeriod", period.Id, "PayslipDownloaded", RequireUserId(), $"worker={worker.Id}; period={period.Year}-{period.Month:00}.");
        await Db.SaveChangesAsync(ct);
        return SimplePdf("DAIRYFLOW | WORKER PAYSLIP", rows);
    }

    private static byte[] SimplePdf(string title, IReadOnlyList<string> lines)
    {
        static string Escape(string x) => x.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)").Replace("\r", " ").Replace("\n", " ");
        var content = new StringBuilder("BT /F1 16 Tf 48 790 Td (").Append(Escape(title)).AppendLine(") Tj /F1 10 Tf");
        foreach (var line in lines) content.Append("0 -27 Td (").Append(Escape(line)).AppendLine(") Tj");
        content.AppendLine("ET");
        var stream = content.ToString();
        var objects = new[] {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream"
        };
        var pdf = new StringBuilder("%PDF-1.4\n"); var offsets = new List<int> { 0 };
        for (var i = 0; i < objects.Length; i++) { offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString())); pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n"); }
        var xref = Encoding.ASCII.GetByteCount(pdf.ToString()); pdf.Append($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) pdf.Append(offset.ToString("0000000000", CultureInfo.InvariantCulture)).AppendLine(" 00000 n ");
        pdf.Append($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    public async Task<WorkerPayrollPaymentDetails> RecordPaymentAsync(Guid payrollPeriodId,
        RecordWorkerPayrollPaymentRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.PayrollPaymentRecord, ct);
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Payment idempotency key is required.");
        if (request.Amount is < 0.01m or > 999_999_999.99m) throw new OperationalOperationException("Payment amount must be positive and within the supported limit.");
        if (!Enum.IsDefined(request.Method)) throw new OperationalOperationException("Choose a valid payment method.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await Db.WorkerPayrollPayments.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) { await transaction.CommitAsync(ct); return ToPayment(existing); }
        var period = await Db.WorkerPayrollPeriods.SingleOrDefaultAsync(x => x.Id == payrollPeriodId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Payroll period was not found.");
        if (period.Status is not (WorkerPayrollStatus.Approved or WorkerPayrollStatus.PartiallyPaid))
            throw new OperationalOperationException("Payments can be recorded only against approved payroll.");
        var line = await Db.WorkerPayrollLines.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id && x.WorkerId == request.WorkerId, ct)
            ?? throw new OperationalOperationException("This worker is not included in the payroll period.");
        var paid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id
            && x.WorkerId == request.WorkerId && x.Status == WorkerPaymentStatus.Posted).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (paid + request.Amount > line.NetAmount) throw new OperationalOperationException("Payment amount exceeds this worker's outstanding payroll balance.");
        var payment = new WorkerPayrollPayment { TenantId = tenantId, PayrollPeriodId = period.Id, WorkerId = request.WorkerId,
            IdempotencyKey = request.IdempotencyKey, Amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            Method = request.Method, PaymentReference = CleanOptional(request.PaymentReference), PaymentDate = request.PaymentDate, RecordedBy = actor };
        Touch(payment); Db.WorkerPayrollPayments.Add(payment);
        await Db.SaveChangesAsync(ct);
        period.TotalPaid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id && x.Status == WorkerPaymentStatus.Posted)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var totalNet = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id).SumAsync(x => (decimal?)x.NetAmount, ct) ?? 0m;
        period.Status = period.TotalPaid >= totalNet ? WorkerPayrollStatus.Paid : WorkerPayrollStatus.PartiallyPaid; Touch(period);
        AddAudit(tenantId, "WorkerPayrollPayment", payment.Id, "PayrollPaymentRecorded", actor,
            $"period={period.Id}; worker={payment.WorkerId}; amount={payment.Amount}; method={payment.Method}; reference={payment.PaymentReference}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return ToPayment(payment);
    }

    public async Task<WorkerPayrollPaymentDetails?> ReversePaymentAsync(Guid paymentId, string reason, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.PayrollPaymentReverse, ct);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3 || reason.Trim().Length > 500)
            throw new OperationalOperationException("A payment reversal reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var payment = await Db.WorkerPayrollPayments.SingleOrDefaultAsync(x => x.Id == paymentId && x.TenantId == tenantId, ct);
        if (payment is null) return null;
        if (payment.Status != WorkerPaymentStatus.Posted) throw new OperationalOperationException("This payment has already been reversed.");
        payment.Status = WorkerPaymentStatus.Reversed; payment.ReversalReason = reason.Trim(); Touch(payment);
        var period = await Db.WorkerPayrollPeriods.SingleAsync(x => x.Id == payment.PayrollPeriodId && x.TenantId == tenantId, ct);
        period.TotalPaid = await Db.WorkerPayrollPayments.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id && x.Status == WorkerPaymentStatus.Posted)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        period.Status = period.TotalPaid == 0m ? WorkerPayrollStatus.Approved : WorkerPayrollStatus.PartiallyPaid; Touch(period);
        AddAudit(tenantId, "WorkerPayrollPayment", payment.Id, "PayrollPaymentReversed", actor, reason.Trim());
        await RecordSecuritySignalAsync("Payment.Reversed", tenantId, actor, SecuritySeverity.High, actor, ct);
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return ToPayment(payment);
    }

    private static WorkerPayrollPaymentDetails ToPayment(WorkerPayrollPayment x) => new(x.Id, x.PayrollPeriodId,
        x.WorkerId, x.Amount, x.Method, x.PaymentReference, x.PaymentDate, x.Status, x.RecordedBy, x.RecordedAtUtc,
        x.ReversalReason);

    public async Task<WorkerPayrollAdjustmentDetails> CreatePayrollAdjustmentAsync(Guid payrollPeriodId,
        CreateWorkerPayrollAdjustmentRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.PayrollGenerate, ct);
        if (request.Kind == WorkerPayrollAdjustmentKind.PostPayrollCorrection)
            throw new OperationalOperationException("Post-payroll correction adjustments are created by the attendance correction workflow.");
        if (!Enum.IsDefined(request.Kind) || request.Kind is not (WorkerPayrollAdjustmentKind.Allowance or WorkerPayrollAdjustmentKind.Deduction))
            throw new OperationalOperationException("Choose a supported payroll adjustment type.");
        if (request.Amount is < 0.01m or > 999_999_999.99m)
            throw new OperationalOperationException("Adjustment amount must be positive and within the supported limit.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3 || request.Reason.Trim().Length > 500)
            throw new OperationalOperationException("An adjustment reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var period = await Db.WorkerPayrollPeriods.SingleOrDefaultAsync(x => x.Id == payrollPeriodId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Payroll period was not found.");
        if (period.Status != WorkerPayrollStatus.Draft) throw new OperationalOperationException("An approved payroll cannot be edited. Request a separately approved adjustment.");
        if (!await Db.WorkerPayrollLines.AnyAsync(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id && x.WorkerId == request.WorkerId, ct))
            throw new OperationalOperationException("This worker is not included in the draft payroll.");
        var row = new WorkerPayrollAdjustment { TenantId = tenantId, PayrollPeriodId = period.Id, WorkerId = request.WorkerId,
            Kind = request.Kind, AmountDelta = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            Reason = request.Reason.Trim(), RequestedBy = actor, Status = WorkerPayrollAdjustmentStatus.PendingApproval };
        Touch(row); Db.WorkerPayrollAdjustments.Add(row);
        AddAudit(tenantId, "WorkerPayrollAdjustment", row.Id, "PayrollAdjustmentRequested", actor, $"worker={row.WorkerId}; kind={row.Kind}; amount={row.AmountDelta}; {row.Reason}");
        await Db.SaveChangesAsync(ct); return ToPayrollAdjustment(row);
    }

    public async Task<WorkerPayrollAdjustmentDetails> ReviewPayrollAdjustmentAsync(Guid adjustmentId,
        ReviewWorkerPayrollAdjustmentRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.PayrollApprove, ct);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3 || request.Reason.Trim().Length > 500)
            throw new OperationalOperationException("A review reason of 3 to 500 characters is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerPayrollAdjustments.SingleOrDefaultAsync(x => x.Id == adjustmentId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Payroll adjustment was not found.");
        ApplyExpectedVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != WorkerPayrollAdjustmentStatus.PendingApproval) throw new OperationalOperationException("This payroll adjustment has already been reviewed.");
        var period = await Db.WorkerPayrollPeriods.SingleAsync(x => x.Id == row.PayrollPeriodId && x.TenantId == tenantId, ct);
        if (period.Status != WorkerPayrollStatus.Draft && row.Kind != WorkerPayrollAdjustmentKind.PostPayrollCorrection)
            throw new OperationalOperationException("The associated payroll is approved. Its snapshot cannot be modified.");
        row.Status = request.Approve ? WorkerPayrollAdjustmentStatus.Approved : WorkerPayrollAdjustmentStatus.Rejected;
        row.ApprovedBy = actor; row.ApprovedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        if (request.Approve && period.Status == WorkerPayrollStatus.Draft)
        {
            var line = await Db.WorkerPayrollLines.SingleAsync(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id && x.WorkerId == row.WorkerId, ct);
            if (row.Kind == WorkerPayrollAdjustmentKind.Allowance) line.Allowances += row.AmountDelta;
            if (row.Kind == WorkerPayrollAdjustmentKind.Deduction) line.Deductions += row.AmountDelta;
            line.GrossAmount += row.Kind == WorkerPayrollAdjustmentKind.Allowance ? row.AmountDelta : 0m;
            line.NetAmount = Math.Max(0m, line.GrossAmount - line.Deductions);
            line.CalculationSnapshotJson += $"\nAdjustment:{row.Id:N}|{row.Kind}|{row.AmountDelta.ToString(CultureInfo.InvariantCulture)}|{row.Reason}";
            period.TotalGross = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id).SumAsync(x => (decimal?)x.GrossAmount, ct) ?? 0m;
            period.TotalDeductions = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id).SumAsync(x => (decimal?)x.Deductions, ct) ?? 0m;
            period.TotalNet = await Db.WorkerPayrollLines.Where(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id).SumAsync(x => (decimal?)x.NetAmount, ct) ?? 0m;
            Touch(period);
        }
        AddAudit(tenantId, "WorkerPayrollAdjustment", row.Id, request.Approve ? "PayrollAdjustmentApproved" : "PayrollAdjustmentRejected", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return ToPayrollAdjustment(row);
    }

    private static WorkerPayrollAdjustmentDetails ToPayrollAdjustment(WorkerPayrollAdjustment x)
        => new(x.Id, x.PayrollPeriodId, x.WorkerId, x.Kind, x.AmountDelta, x.Reason, x.Status,
            x.RequestedBy, x.RequestedAtUtc, x.ApprovedBy, x.ApprovedAtUtc, Convert.ToBase64String(x.RowVersion));
}
