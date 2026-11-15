using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class WorkerWorkforceService
{
    public async Task<IReadOnlyList<WorkerLeaveTypeDetails>> GetLeaveTypesAsync(CancellationToken ct)
    {
        await RequireWorkforceReadAsync(ct);
        var tenantId = RequireTenantId();
        return await Db.WorkerLeaveTypes.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Name).Select(x => new WorkerLeaveTypeDetails(x.Id, x.Code, x.Name, x.IsPaid,
                x.AnnualEntitlementDays, x.AllowHalfDay, x.IsActive, x.EffectiveFrom, x.EffectiveTo)).ToListAsync(ct);
    }

    public async Task<WorkerLeaveTypeDetails> CreateLeaveTypeAsync(CreateWorkerLeaveTypeRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.LeaveManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var code = request.Code.Trim().ToUpperInvariant();
        if (request.EffectiveTo < request.EffectiveFrom) throw new OperationalOperationException("Leave type end date must be on or after its start date.");
        if (await Db.WorkerLeaveTypes.AnyAsync(x => x.TenantId == tenantId && x.Code == code, ct))
            throw new OperationalOperationException("A leave type with this code already exists.");
        var row = new WorkerLeaveType { TenantId = tenantId, Code = code, Name = request.Name.Trim(), IsPaid = request.IsPaid,
            AnnualEntitlementDays = request.AnnualEntitlementDays, AllowHalfDay = request.AllowHalfDay,
            EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo, CreatedBy = actor };
        Db.WorkerLeaveTypes.Add(row);
        AddAudit(tenantId, "WorkerLeaveType", row.Id, "LeaveTypeCreated", actor, $"code={code}; paid={row.IsPaid}; entitlement={row.AnnualEntitlementDays}.");
        await Db.SaveChangesAsync(ct);
        return new(row.Id, row.Code, row.Name, row.IsPaid, row.AnnualEntitlementDays, row.AllowHalfDay, row.IsActive, row.EffectiveFrom, row.EffectiveTo);
    }

    public async Task<WorkerLeaveDetails> RequestLeaveAsync(CreateWorkerLeaveRequest request, CancellationToken ct)
    {
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var worker = request.WorkerId == Guid.Empty ? await FindCurrentWorkerAsync(actor, tenantId, ct)
            ?? throw new OperationalOperationException("No worker profile is linked to your account.")
            : await RequireWorkerAsync(request.WorkerId, TenantMilkCollectionPermission.LeaveManage, ct);
        if (request.StartDate > request.EndDate) throw new OperationalOperationException("Leave start date must be on or before the end date.");
        if (request.StartDate.Year != request.EndDate.Year)
            throw new OperationalOperationException("Leave requests cannot cross a calendar-year entitlement boundary. Submit one request per year.");
        if (request.Duration == WorkerLeaveDuration.HalfDay && request.StartDate != request.EndDate)
            throw new OperationalOperationException("A half-day leave request must cover one date.");
        var leaveType = await Db.WorkerLeaveTypes.SingleOrDefaultAsync(x => x.Id == request.LeaveTypeId && x.TenantId == tenantId
            && x.IsActive && x.EffectiveFrom <= request.StartDate && (x.EffectiveTo == null || x.EffectiveTo >= request.EndDate), ct)
            ?? throw new OperationalOperationException("Choose a leave type effective for the requested dates.");
        if (request.Duration == WorkerLeaveDuration.HalfDay && !leaveType.AllowHalfDay)
            throw new OperationalOperationException("This leave type does not allow half-day requests.");
        var conflicts = await Db.WorkerLeaveRequests.AnyAsync(x => x.TenantId == tenantId && x.WorkerId == worker.Id
            && (x.Status == WorkerLeaveRequestStatus.PendingApproval || x.Status == WorkerLeaveRequestStatus.Approved)
            && x.StartDate <= request.EndDate && x.EndDate >= request.StartDate, ct);
        if (conflicts) throw new OperationalOperationException("A pending or approved leave request already overlaps these dates.");
        var settings = await Db.TenantWorkforceSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? new TenantWorkforceSettings { TenantId = tenantId, UpdatedBy = "System" };
        var isScheduledDay = (DateOnly date) => settings.WorkingDaysMask[(int)date.DayOfWeek == 0 ? 6 : (int)date.DayOfWeek - 1] == '1';
        var count = request.Duration == WorkerLeaveDuration.HalfDay ? .5m
            : Enumerable.Range(0, request.EndDate.DayNumber - request.StartDate.DayNumber + 1)
                .Select(request.StartDate.AddDays).Count(isScheduledDay);
        if (count == 0) throw new OperationalOperationException("The requested dates contain no scheduled workdays for this tenant.");
        var row = new WorkerLeaveRequest { TenantId = tenantId, WorkerId = worker.Id, LeaveTypeId = leaveType.Id,
            StartDate = request.StartDate, EndDate = request.EndDate, Duration = request.Duration,
            RequestedDays = count, Reason = request.Reason.Trim(), RequestedBy = actor };
        Touch(row); Db.WorkerLeaveRequests.Add(row);
        AddAudit(tenantId, "WorkerLeaveRequest", row.Id, "LeaveRequested", actor, $"worker={worker.Id}; {row.StartDate}..{row.EndDate}; days={count}; type={leaveType.Code}.");
        await Db.SaveChangesAsync(ct); return ToLeaveDetails(row, worker.FullName, leaveType);
    }

    public async Task<WorkerLeaveDetails> ReviewLeaveAsync(Guid leaveRequestId, ReviewWorkerLeaveRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.LeaveApprove, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerLeaveRequests.SingleOrDefaultAsync(x => x.Id == leaveRequestId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Leave request was not found.");
        ApplyExpectedVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.Status != WorkerLeaveRequestStatus.PendingApproval) throw new OperationalOperationException("This leave request has already been reviewed.");
        var worker = await Db.Workers.SingleAsync(x => x.Id == row.WorkerId && x.TenantId == tenantId, ct);
        await RequireWorkerScopeAsync(worker, TenantMilkCollectionPermission.LeaveApprove, ct);
        var type = await Db.WorkerLeaveTypes.SingleAsync(x => x.Id == row.LeaveTypeId && x.TenantId == tenantId, ct);
        if (request.Approve)
        {
            var conflict = await Db.WorkerLeaveRequests.AnyAsync(x => x.TenantId == tenantId && x.WorkerId == row.WorkerId
                && x.Id != row.Id && x.Status == WorkerLeaveRequestStatus.Approved && x.StartDate <= row.EndDate && x.EndDate >= row.StartDate, ct);
            if (conflict) throw new OperationalOperationException("Another approved leave now overlaps these dates.");
            if (type.AnnualEntitlementDays > 0)
            {
                var used = await Db.WorkerLeaveBalanceEntries.Where(x => x.TenantId == tenantId && x.WorkerId == row.WorkerId
                    && x.LeaveTypeId == type.Id && x.BusinessDate.Year == row.StartDate.Year)
                    .SumAsync(x => (decimal?)-x.DaysDelta, ct) ?? 0m;
                if (used + row.RequestedDays > type.AnnualEntitlementDays)
                    throw new OperationalOperationException($"This approval would exceed the {type.AnnualEntitlementDays:0.##}-day annual entitlement.");
            }
            if (type.IsPaid)
            {
                var payrollLocked = await Db.WorkerPayrollPeriods.AnyAsync(x => x.TenantId == tenantId
                    && (x.Status == WorkerPayrollStatus.Approved || x.Status == WorkerPayrollStatus.PartiallyPaid || x.Status == WorkerPayrollStatus.Paid)
                    && x.PeriodStart <= row.EndDate && x.PeriodEnd >= row.StartDate, ct);
                if (payrollLocked) throw new OperationalOperationException("These dates are already included in approved payroll. Use an approved payroll adjustment workflow instead.");
            }
            Db.WorkerLeaveBalanceEntries.Add(new WorkerLeaveBalanceEntry { TenantId = tenantId, WorkerId = row.WorkerId,
                LeaveTypeId = row.LeaveTypeId, BusinessDate = row.StartDate, DaysDelta = -row.RequestedDays,
                SourceType = "LeaveApproval", SourceId = row.Id, Reason = row.Reason, PostedBy = actor });
        }
        row.Status = request.Approve ? WorkerLeaveRequestStatus.Approved : WorkerLeaveRequestStatus.Rejected;
        row.ReviewedBy = actor; row.ReviewedAtUtc = DateTimeOffset.UtcNow; row.ReviewReason = request.Reason.Trim(); Touch(row);
        AddAudit(tenantId, "WorkerLeaveRequest", row.Id, request.Approve ? "LeaveApproved" : "LeaveRejected", actor, request.Reason.Trim());
        await Db.SaveChangesAsync(ct); return ToLeaveDetails(row, worker.FullName, type);
    }

    public async Task<WorkerLeaveDetails?> CancelLeaveAsync(Guid leaveRequestId, string reason, CancellationToken ct)
    {
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerLeaveRequests.SingleOrDefaultAsync(x => x.Id == leaveRequestId && x.TenantId == tenantId, ct);
        if (row is null) return null;
        var worker = await Db.Workers.SingleAsync(x => x.Id == row.WorkerId && x.TenantId == tenantId, ct);
        var self = worker.ApplicationUserId == actor || (worker.CollectorId.HasValue
            && await Db.Collectors.AnyAsync(x => x.Id == worker.CollectorId && x.TenantId == tenantId && x.ApplicationUserId == actor, ct));
        if (!self) await RequireManagerPermissionAsync(TenantMilkCollectionPermission.LeaveApprove, ct);
        if (row.Status is not (WorkerLeaveRequestStatus.PendingApproval or WorkerLeaveRequestStatus.Approved))
            throw new OperationalOperationException("Only pending or approved leave can be cancelled.");
        if (row.Status == WorkerLeaveRequestStatus.Approved && row.StartDate <= DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, GetTenantTimeZone(tenantId)).DateTime))
            throw new OperationalOperationException("Leave that has started cannot be cancelled through self-service; submit a correction for review.");
        if (row.Status == WorkerLeaveRequestStatus.Approved)
        {
            var source = await Db.WorkerLeaveBalanceEntries.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SourceType == "LeaveApproval" && x.SourceId == row.Id, ct);
            if (source is not null)
                Db.WorkerLeaveBalanceEntries.Add(new WorkerLeaveBalanceEntry { TenantId = tenantId, WorkerId = row.WorkerId,
                    LeaveTypeId = row.LeaveTypeId, BusinessDate = DateOnly.FromDateTime(DateTime.UtcNow), DaysDelta = row.RequestedDays,
                    SourceType = "LeaveCancellation", SourceId = row.Id, Reason = string.IsNullOrWhiteSpace(reason) ? "Leave cancelled" : reason.Trim(), PostedBy = actor });
        }
        row.Status = WorkerLeaveRequestStatus.Cancelled; row.ReviewedBy = actor; row.ReviewedAtUtc = DateTimeOffset.UtcNow;
        row.ReviewReason = string.IsNullOrWhiteSpace(reason) ? "Cancelled by requester" : reason.Trim(); Touch(row);
        AddAudit(tenantId, "WorkerLeaveRequest", row.Id, "LeaveCancelled", actor, row.ReviewReason);
        await Db.SaveChangesAsync(ct);
        var type = await Db.WorkerLeaveTypes.SingleAsync(x => x.Id == row.LeaveTypeId && x.TenantId == tenantId, ct);
        return ToLeaveDetails(row, worker.FullName, type);
    }

    public async Task<IReadOnlyList<WorkerLeaveDetails>> SearchLeavesAsync(Guid? workerId, WorkerLeaveRequestStatus? status,
        DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize); var tenantId = RequireTenantId();
        await RequireWorkforceReadAsync(ct);
        var query = Db.WorkerLeaveRequests.AsNoTracking().Where(x => x.TenantId == tenantId);
        var visibleWorkerIds = ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId).Select(x => x.Id);
        query = query.Where(x => visibleWorkerIds.Contains(x.WorkerId));
        if (workerId.HasValue) query = query.Where(x => x.WorkerId == workerId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (from.HasValue) query = query.Where(x => x.EndDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.StartDate <= to.Value);
        var rows = await query.OrderByDescending(x => x.StartDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<WorkerLeaveDetails>(rows.Count);
        foreach (var row in rows)
        {
            var details = await (from w in Db.Workers.AsNoTracking().Where(x => x.Id == row.WorkerId && x.TenantId == tenantId)
                join t in Db.WorkerLeaveTypes.AsNoTracking() on new { Id = row.LeaveTypeId, row.TenantId } equals new { Id = t.Id, t.TenantId }
                select new { w.FullName, Type = t }).SingleAsync(ct);
            result.Add(ToLeaveDetails(row, details.FullName, details.Type));
        }
        return result;
    }

    public async Task<WorkerLeaveBalanceDetails> GetLeaveBalanceAsync(Guid workerId, DateOnly onDate, CancellationToken ct)
    {
        var tenantId = RequireTenantId(); var worker = await RequireWorkerAsync(workerId, TenantMilkCollectionPermission.WorkforceView, ct);
        var types = await Db.WorkerLeaveTypes.Where(x => x.TenantId == tenantId && x.IsActive && x.EffectiveFrom <= onDate
            && (x.EffectiveTo == null || x.EffectiveTo >= onDate)).ToListAsync(ct);
        var type = types.FirstOrDefault() ?? throw new OperationalOperationException("No active leave type is configured.");
        var start = new DateOnly(onDate.Year, 1, 1); var end = new DateOnly(onDate.Year, 12, 31);
        var used = await Db.WorkerLeaveBalanceEntries.Where(x => x.TenantId == tenantId && x.WorkerId == workerId && x.LeaveTypeId == type.Id
            && x.BusinessDate >= start && x.BusinessDate <= end).SumAsync(x => (decimal?)-x.DaysDelta, ct) ?? 0m;
        var pending = await Db.WorkerLeaveRequests.Where(x => x.TenantId == tenantId && x.WorkerId == workerId && x.LeaveTypeId == type.Id
            && x.Status == WorkerLeaveRequestStatus.PendingApproval && x.StartDate.Year == onDate.Year).SumAsync(x => (decimal?)x.RequestedDays, ct) ?? 0m;
        var entitlement = worker.JoiningDate.Year > onDate.Year ? 0m : type.AnnualEntitlementDays;
        return new(workerId, type.Id, type.Name, onDate.Year, entitlement, used, pending, Math.Max(0m, entitlement - used - pending));
    }

    public async Task<WorkerHolidayDetails> AddHolidayAsync(CreateWorkerHolidayRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.LeaveManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        if (request.CentreId.HasValue && !await Db.ChillingCentres.AnyAsync(x => x.TenantId == tenantId && x.Id == request.CentreId, ct))
            throw new OperationalOperationException("Choose a centre from this dairy.");
        var row = new WorkerHoliday { TenantId = tenantId, BusinessDate = request.BusinessDate, Name = request.Name.Trim(),
            IsPaid = request.IsPaid, CentreScopeJson = request.CentreId.HasValue ? JsonSerializer.Serialize(new[] { request.CentreId.Value }) : null,
            CreatedBy = actor };
        Db.WorkerHolidays.Add(row); AddAudit(tenantId, "WorkerHoliday", row.Id, "HolidayAdded", actor, $"date={row.BusinessDate}; paid={row.IsPaid}; centre={request.CentreId}.");
        await Db.SaveChangesAsync(ct); return new(row.Id, row.BusinessDate, row.Name, row.IsPaid, request.CentreId);
    }

    public async Task<IReadOnlyList<WorkerHolidayDetails>> GetHolidaysAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        await RequireWorkforceReadAsync(ct);
        if (from > to) throw new OperationalOperationException("Holiday range start date must be before its end date.");
        var tenantId = RequireTenantId();
        var rows = await Db.WorkerHolidays.AsNoTracking().Where(x => x.TenantId == tenantId && x.BusinessDate >= from && x.BusinessDate <= to)
            .OrderBy(x => x.BusinessDate).ToListAsync(ct);
        return rows.Select(x => new WorkerHolidayDetails(x.Id, x.BusinessDate, x.Name, x.IsPaid,
            ParseCentre(x.CentreScopeJson))).ToList();
    }
    private static Guid? ParseCentre(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<Guid[]>(json)?.FirstOrDefault(); } catch (JsonException) { return null; }
    }

    private static WorkerLeaveDetails ToLeaveDetails(WorkerLeaveRequest row, string workerName, WorkerLeaveType type)
        => new(row.Id, row.WorkerId, workerName, row.LeaveTypeId, type.Name, row.StartDate, row.EndDate,
            row.Duration, row.RequestedDays, type.IsPaid, row.Status, row.Reason, row.RequestedBy,
            row.RequestedAtUtc, row.ReviewedBy, row.ReviewedAtUtc, row.ReviewReason, Convert.ToBase64String(row.RowVersion));

    public async Task<WorkerOvertimeDetails> RequestOvertimeAsync(Guid attendanceId, int minutes, string reason, CancellationToken ct)
    {
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        if (minutes is < 1 or > 1440 || string.IsNullOrWhiteSpace(reason)) throw new OperationalOperationException("Enter valid overtime minutes and a reason.");
        var attendance = await Db.WorkerAttendances.SingleOrDefaultAsync(x => x.Id == attendanceId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Attendance record was not found.");
        var worker = await Db.Workers.SingleAsync(x => x.Id == attendance.WorkerId && x.TenantId == tenantId, ct);
        await RequireWorkerScopeAsync(worker, TenantMilkCollectionPermission.OvertimeApprove, ct);
        if (minutes > attendance.OvertimeMinutes) throw new OperationalOperationException("Requested overtime cannot exceed the minutes recorded after the shift.");
        if (await Db.WorkerOvertimeRequests.AnyAsync(x => x.TenantId == tenantId && x.AttendanceId == attendanceId
            && x.Status == WorkerOvertimeStatus.PendingApproval, ct)) throw new OperationalOperationException("An overtime request is already pending for this attendance.");
        var row = new WorkerOvertimeRequest { TenantId = tenantId, AttendanceId = attendanceId, RequestedMinutes = minutes,
            Reason = reason.Trim(), RequestedBy = actor };
        Touch(row); Db.WorkerOvertimeRequests.Add(row); AddAudit(tenantId, "WorkerOvertimeRequest", row.Id, "OvertimeRequested", actor, $"attendance={attendanceId}; minutes={minutes}; {reason.Trim()}");
        await Db.SaveChangesAsync(ct); return ToOvertime(row);
    }

    public async Task<WorkerOvertimeDetails> ReviewOvertimeAsync(Guid requestId, bool approve, int approvedMinutes, string reason, CancellationToken ct)
    {
        await RequirePermissionAsync(TenantMilkCollectionPermission.OvertimeApprove, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.WorkerOvertimeRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Overtime request was not found.");
        var attendance = await Db.WorkerAttendances.SingleAsync(x => x.Id == row.AttendanceId && x.TenantId == tenantId, ct);
        var worker = await Db.Workers.SingleAsync(x => x.Id == attendance.WorkerId && x.TenantId == tenantId, ct);
        await RequireWorkerScopeAsync(worker, TenantMilkCollectionPermission.OvertimeApprove, ct);
        if (row.Status != WorkerOvertimeStatus.PendingApproval) throw new OperationalOperationException("This overtime request has already been reviewed.");
        if (approve && (approvedMinutes < 1 || approvedMinutes > row.RequestedMinutes)) throw new OperationalOperationException("Approved overtime must be between one minute and the requested amount.");
        row.Status = approve ? WorkerOvertimeStatus.Approved : WorkerOvertimeStatus.Rejected; row.ApprovedMinutes = approve ? approvedMinutes : 0;
        row.ReviewedBy = actor; row.ReviewedAtUtc = DateTimeOffset.UtcNow; row.ReviewReason = reason.Trim(); Touch(row);
        AddAudit(tenantId, "WorkerOvertimeRequest", row.Id, approve ? "OvertimeApproved" : "OvertimeRejected", actor, $"minutes={row.ApprovedMinutes}; {reason.Trim()}");
        await Db.SaveChangesAsync(ct); return ToOvertime(row);
    }
    private static WorkerOvertimeDetails ToOvertime(WorkerOvertimeRequest x) => new(x.Id, x.AttendanceId, x.RequestedMinutes,
        x.ApprovedMinutes, x.Status, x.Reason, x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy,
        x.ReviewedAtUtc, x.ReviewReason, Convert.ToBase64String(x.RowVersion));
}
