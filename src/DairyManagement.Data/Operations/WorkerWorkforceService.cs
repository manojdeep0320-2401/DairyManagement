using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class WorkerWorkforceService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions, ISecurityComplianceService? securityCompliance = null)
    : TenantOperationsServiceBase(db, tenantContext, securityCompliance), IWorkerWorkforceService
{
    private readonly ITenantMilkCollectionPermissionService _permissions = permissions;

    private async Task RequirePermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!(TenantContext.IsManager || TenantContext.IsSupervisor) || !await _permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException("Your account does not have permission for this workforce action.");
    }

    private async Task RequireManagerPermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await _permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException("This workforce action is restricted to the owner or an authorized manager.");
    }

    private IQueryable<Worker> ScopeWorkers(IQueryable<Worker> query, Guid tenantId)
    {
        if (TenantContext.IsOwner || TenantContext.IsManager) return query;
        var actor = TenantContext.UserId;
        if (actor is null) return query.Where(_ => false);
        if (TenantContext.IsSupervisor)
        {
            var centreIds = Db.ChillingCentreUserAssignments.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.UserId == actor && x.IsActive)
                .Select(x => x.ChillingCentreId);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return query.Where(w => Db.WorkerWorksiteAssignments.Any(a => a.TenantId == tenantId && a.WorkerId == w.Id
                    && a.Kind == WorkerAssignmentKind.Centre && a.CentreId.HasValue && centreIds.Contains(a.CentreId.Value)
                    && a.EffectiveFrom <= today && (a.EffectiveTo == null || a.EffectiveTo >= today)));
        }
        return query.Where(w => w.ApplicationUserId == actor || (w.CollectorId != null
            && Db.Collectors.Any(c => c.Id == w.CollectorId && c.TenantId == tenantId && c.ApplicationUserId == actor)));
    }

    private async Task RequireWorkforceReadAsync(CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        if (TenantContext.IsManager && await _permissions.HasAsync(TenantMilkCollectionPermission.WorkforceView, ct)) return;
        if (TenantContext.IsSupervisor && (await _permissions.HasAsync(TenantMilkCollectionPermission.WorkforceView, ct)
            || await _permissions.HasAsync(TenantMilkCollectionPermission.AttendanceManage, ct))) return;
        if (TenantContext.IsWorker || TenantContext.IsCollector) return;
        throw new UnauthorizedAccessException("Workforce view permission is required.");
    }

    private async Task<bool> HasPermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
        => TenantContext.IsOwner || (TenantContext.IsManager || TenantContext.IsSupervisor)
            && await _permissions.HasAsync(permission, ct);

    private async Task<Worker> RequireWorkerAsync(Guid id, TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Worker was not found.");
        await RequireWorkerScopeAsync(worker, permission, ct);
        return worker;
    }

    private async Task RequireWorkerScopeAsync(Worker worker, TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        var actor = RequireUserId();
        if (worker.ApplicationUserId == actor) return;
        if (worker.CollectorId.HasValue && await Db.Collectors.AsNoTracking().AnyAsync(x => x.Id == worker.CollectorId
            && x.TenantId == worker.TenantId && x.ApplicationUserId == actor, ct)) return;
        if (TenantContext.IsSupervisor)
        {
            var centreIds = await Db.ChillingCentreUserAssignments.AsNoTracking()
                .Where(x => x.TenantId == worker.TenantId && x.UserId == actor && x.IsActive)
                .Select(x => x.ChillingCentreId).ToListAsync(ct);
            if (centreIds.Count > 0 && await Db.WorkerWorksiteAssignments.AsNoTracking().AnyAsync(x => x.TenantId == worker.TenantId
                && x.WorkerId == worker.Id && x.Kind == WorkerAssignmentKind.Centre && x.CentreId != null
                && centreIds.Contains(x.CentreId.Value) && x.EffectiveFrom <= DateOnly.FromDateTime(DateTime.UtcNow)
                && (x.EffectiveTo == null || x.EffectiveTo >= DateOnly.FromDateTime(DateTime.UtcNow)), ct)) return;
        }
        if (TenantContext.IsManager && await _permissions.HasAsync(permission, ct)) return;
        throw new UnauthorizedAccessException("You can only access workers assigned to your account or authorized worksite.");
    }

    private static void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 200) throw new OperationalOperationException("Page must be positive and page size must be between 1 and 200.");
    }

    private void Touch(object entity)
    {
        if (Db.Database.IsSqlServer()) return;
        var entry = Db.Entry(entity);
        var property = entry.Metadata.FindProperty("RowVersion");
        if (property is not null) entry.Property("RowVersion").CurrentValue = RandomNumberGenerator.GetBytes(8);
    }

    private async Task<WorkerDetails> ToWorkerDetailsAsync(Worker worker, CancellationToken ct)
    {
        var tenantId = worker.TenantId;
        var item = await (from w in Db.Workers.AsNoTracking()
            where w.TenantId == tenantId && w.Id == worker.Id
            join c in Db.ChillingCentres.AsNoTracking() on new { Id = w.PrimaryCentreId, w.TenantId } equals new { Id = (Guid?)c.Id, c.TenantId } into centres
            from centre in centres.DefaultIfEmpty()
            select new WorkerListItem(w.Id, w.WorkerCode, w.FullName, w.MobileNumber, w.Email, w.WorkerType,
                w.EmploymentStatus, w.CollectorId, w.ApplicationUserId, w.PrimaryCentreId, centre == null ? null : centre.CentreCode, w.JoiningDate))
            .SingleAsync(ct);
        var assignments = await (from a in Db.WorkerWorksiteAssignments.AsNoTracking().Where(x => x.TenantId == tenantId && x.WorkerId == worker.Id)
            join c in Db.ChillingCentres.AsNoTracking() on new { Id = a.CentreId, a.TenantId } equals new { Id = (Guid?)c.Id, c.TenantId } into centres
            from centre in centres.DefaultIfEmpty()
            join r in Db.CollectionRoutes.AsNoTracking() on new { Id = a.RouteId, a.TenantId } equals new { Id = (Guid?)r.Id, r.TenantId } into routes
            from route in routes.DefaultIfEmpty()
            orderby a.EffectiveFrom descending
            select new WorkerWorksiteAssignmentDetails(a.Id, a.WorkerId, a.Kind, a.CentreId, centre == null ? null : centre.CentreCode,
                a.RouteId, route == null ? null : route.RouteCode, a.EffectiveFrom, a.EffectiveTo, a.AssignedBy, a.AssignedAtUtc,
                Convert.ToBase64String(a.RowVersion))).ToListAsync(ct);
        var rates = await Db.WorkerCompensationRateHistory.AsNoTracking().Where(x => x.TenantId == tenantId && x.WorkerId == worker.Id)
            .OrderByDescending(x => x.EffectiveFrom).Select(x => new WorkerCompensationRateDetails(x.Id, x.WorkerId, x.Type,
                x.RateAmount, x.CurrencyCode, x.EffectiveFrom, x.EffectiveTo, x.ChangedBy, x.ChangedAtUtc)).ToListAsync(ct);
        return new WorkerDetails(item, Convert.ToBase64String(worker.RowVersion), assignments, rates);
    }

    public async Task<WorkerPage> SearchWorkersAsync(string? search, bool? activeOnly, int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize);
        var tenantId = RequireTenantId();
        await RequireWorkforceReadAsync(ct);
        var query = ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId);
        if (activeOnly == true) query = query.Where(x => x.EmploymentStatus == WorkerEmploymentStatus.Active);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.WorkerCode.Contains(term) || x.FullName.Contains(term)
                || x.MobileNumber.Contains(term) || (x.Email != null && x.Email.Contains(term)));
        }
        var total = await query.CountAsync(ct);
        var items = await (from w in query orderby w.FullName, w.WorkerCode
            join c in Db.ChillingCentres.AsNoTracking() on new { Id = w.PrimaryCentreId, w.TenantId } equals new { Id = (Guid?)c.Id, c.TenantId } into centres
            from centre in centres.DefaultIfEmpty()
            select new WorkerListItem(w.Id, w.WorkerCode, w.FullName, w.MobileNumber, w.Email, w.WorkerType,
                w.EmploymentStatus, w.CollectorId, w.ApplicationUserId, w.PrimaryCentreId, centre == null ? null : centre.CentreCode, w.JoiningDate))
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new WorkerPage(items, page, pageSize, total);
    }

    public async Task<WorkerDetails?> GetWorkerAsync(Guid workerId, CancellationToken ct)
    {
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == workerId && x.TenantId == RequireTenantId(), ct);
        if (worker is null) return null;
        await RequireWorkerScopeAsync(worker, TenantMilkCollectionPermission.WorkforceView, ct);
        return await ToWorkerDetailsAsync(worker, ct);
    }

    public async Task<WorkerDetails> CreateWorkerAsync(CreateWorkerRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.WorkerManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var code = request.WorkerCode.Trim().ToUpperInvariant();
        if (await Db.Workers.AnyAsync(x => x.TenantId == tenantId && x.WorkerCode == code, ct))
            throw new OperationalOperationException("A worker with this code already exists in the dairy.");
        string? userId = CleanOptional(request.ApplicationUserId);
        Collector? collector = null;
        if (request.CollectorId.HasValue)
        {
            collector = await Db.Collectors.SingleOrDefaultAsync(x => x.Id == request.CollectorId && x.TenantId == tenantId, ct)
                ?? throw new OperationalOperationException("Select a collector from this dairy.");
            if (userId is not null && collector.ApplicationUserId is not null && collector.ApplicationUserId != userId)
                throw new OperationalOperationException("The linked collector already has a different login identity.");
            userId ??= collector.ApplicationUserId;
            if (await Db.Workers.AnyAsync(x => x.TenantId == tenantId && x.CollectorId == request.CollectorId, ct))
                throw new OperationalOperationException("This collector is already linked to a worker profile.");
        }
        if (userId is not null && !await Db.Users.AnyAsync(x => x.Id == userId && x.TenantId == tenantId && x.IsActive, ct))
            throw new OperationalOperationException("Select an active login account from this dairy.");
        if (userId is not null && await Db.Workers.AnyAsync(x => x.TenantId == tenantId && x.ApplicationUserId == userId, ct))
            throw new OperationalOperationException("This login account is already linked to a worker profile.");
        if (request.PrimaryCentreId.HasValue && !await Db.ChillingCentres.AnyAsync(x => x.Id == request.PrimaryCentreId && x.TenantId == tenantId && x.IsActive, ct))
            throw new OperationalOperationException("Select an active chilling centre from this dairy.");
        var worker = new Worker { TenantId = tenantId, WorkerCode = code, FullName = request.FullName.Trim(),
            MobileNumber = request.MobileNumber.Trim(), Email = CleanOptional(request.Email), WorkerType = request.WorkerType,
            ApplicationUserId = userId, CollectorId = collector?.Id, PrimaryCentreId = request.PrimaryCentreId,
            JoiningDate = request.JoiningDate, CreatedBy = actor };
        Touch(worker); Db.Workers.Add(worker);
        AddAudit(tenantId, "Worker", worker.Id, "WorkerCreated", actor, $"Worker {code}; type={worker.WorkerType}; collector={worker.CollectorId}.");
        await Db.SaveChangesAsync(ct);
        return await ToWorkerDetailsAsync(worker, ct);
    }

    public async Task<WorkerDetails?> UpdateWorkerAsync(Guid workerId, UpdateWorkerRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.WorkerManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == workerId && x.TenantId == tenantId, ct);
        if (worker is null) return null;
        ApplyExpectedVersion(worker.RowVersion, request.ExpectedRowVersion);
        if (request.PrimaryCentreId.HasValue && !await Db.ChillingCentres.AnyAsync(x => x.Id == request.PrimaryCentreId && x.TenantId == tenantId && x.IsActive, ct))
            throw new OperationalOperationException("Select an active chilling centre from this dairy.");
        if (request.LeavingDate.HasValue && request.LeavingDate < worker.JoiningDate)
            throw new OperationalOperationException("Leaving date cannot be before joining date.");
        var before = $"status={worker.EmploymentStatus}; centre={worker.PrimaryCentreId}; name={worker.FullName}";
        worker.FullName = request.FullName.Trim(); worker.MobileNumber = request.MobileNumber.Trim(); worker.Email = CleanOptional(request.Email);
        worker.WorkerType = request.WorkerType; worker.PrimaryCentreId = request.PrimaryCentreId;
        worker.EmploymentStatus = request.EmploymentStatus; worker.LeavingDate = request.LeavingDate;
        worker.UpdatedBy = actor; worker.UpdatedAtUtc = DateTimeOffset.UtcNow; Touch(worker);
        AddAudit(tenantId, "Worker", worker.Id, "WorkerUpdated", actor, $"{before}; after status={worker.EmploymentStatus}; centre={worker.PrimaryCentreId}; name={worker.FullName}.");
        await Db.SaveChangesAsync(ct); return await ToWorkerDetailsAsync(worker, ct);
    }

    public async Task<WorkerWorksiteAssignmentDetails> AssignWorksiteAsync(WorkerWorksiteAssignmentRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.WorksiteAssign, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == request.WorkerId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Worker was not found.");
        if (request.EffectiveTo < request.EffectiveFrom) throw new OperationalOperationException("Assignment end date must be on or after its start date.");
        if (request.Kind == WorkerAssignmentKind.Centre)
        {
            if (!request.CentreId.HasValue || request.RouteId.HasValue || !await Db.ChillingCentres.AnyAsync(x => x.Id == request.CentreId && x.TenantId == tenantId, ct))
                throw new OperationalOperationException("Choose a valid centre assignment scope.");
        }
        else if (!request.RouteId.HasValue || request.CentreId.HasValue || !await Db.CollectionRoutes.AnyAsync(x => x.Id == request.RouteId && x.TenantId == tenantId, ct))
            throw new OperationalOperationException("Choose a valid route assignment scope.");
        var conflict = await Db.WorkerWorksiteAssignments.AnyAsync(x => x.TenantId == tenantId && x.WorkerId == worker.Id
            && x.Kind == request.Kind && x.Id != Guid.Empty && x.EffectiveFrom <= (request.EffectiveTo ?? DateOnly.MaxValue)
            && (x.EffectiveTo == null || x.EffectiveTo >= request.EffectiveFrom), ct);
        if (conflict) throw new OperationalOperationException("This worker has an overlapping assignment of the same kind. End the existing assignment first.");
        var row = new WorkerWorksiteAssignment { TenantId = tenantId, WorkerId = worker.Id, Kind = request.Kind,
            CentreId = request.CentreId, RouteId = request.RouteId, EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo, AssignedBy = actor };
        Touch(row); Db.WorkerWorksiteAssignments.Add(row);
        AddAudit(tenantId, "WorkerWorksiteAssignment", row.Id, "WorksiteAssigned", actor, $"Worker={worker.Id}; kind={row.Kind}; centre={row.CentreId}; route={row.RouteId}; from={row.EffectiveFrom}; to={row.EffectiveTo}.");
        await Db.SaveChangesAsync(ct);
        return (await ToWorkerDetailsAsync(worker, ct)).Assignments.Single(x => x.Id == row.Id);
    }

    public async Task<TenantWorkforceSettingsDetails> GetSettingsAsync(CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!await HasPermissionAsync(TenantMilkCollectionPermission.WorkforceView, ct) && !TenantContext.IsWorker && !TenantContext.IsCollector)
            throw new UnauthorizedAccessException("Workforce view permission is required.");
        var row = await Db.TenantWorkforceSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        return row is null ? new(WorkerGpsPolicy.Optional, true, 100m, 5, null, 120, 90, .5m, 1m, 15,
                DateTimeOffset.MinValue, "System", "1111110", true)
            : ToSettings(row);
    }

    public async Task<TenantWorkforceSettingsDetails> UpdateSettingsAsync(TenantWorkforceSettingsRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.WorkforceSettingsManage, ct);
        if (!Enum.IsDefined(request.GpsPolicy) || request.WorkingDaysMask.Length != 7 || request.WorkingDaysMask.Any(x => x is not ('0' or '1')) || !request.WorkingDaysMask.Contains('1'))
            throw new OperationalOperationException("Choose a valid GPS policy and a seven-day working schedule (Monday through Sunday).");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var row = await Db.TenantWorkforceSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (row is null)
        {
            row = new TenantWorkforceSettings { TenantId = tenantId, UpdatedBy = actor };
            Db.TenantWorkforceSettings.Add(row);
        }
        row.GpsPolicy = request.GpsPolicy; row.AllowManualFallbackWhenGpsUnavailable = request.AllowManualFallbackWhenGpsUnavailable;
        row.MaximumGpsAccuracyMeters = request.MaximumGpsAccuracyMeters; row.MaximumGpsAgeMinutes = request.MaximumGpsAgeMinutes;
        row.WorksiteGeofenceRadiusMeters = request.WorksiteGeofenceRadiusMeters; row.AbsenceCutoffAfterShiftEndMinutes = request.AbsenceCutoffAfterShiftEndMinutes;
        row.GpsRetentionDays = request.GpsRetentionDays; row.HalfDayMinimumWorkedRatio = request.HalfDayMinimumWorkedRatio;
        row.OvertimeHourlyRateMultiplier = request.OvertimeHourlyRateMultiplier; row.OvertimeRoundingMinutes = request.OvertimeRoundingMinutes;
        row.WorkingDaysMask = request.WorkingDaysMask; row.PaidHolidaysCountAsPayableDay = request.PaidHolidaysCountAsPayableDay;
        row.UpdatedAtUtc = DateTimeOffset.UtcNow; row.UpdatedBy = actor; Touch(row);
        AddAudit(tenantId, "TenantWorkforceSettings", tenantId, "WorkforceSettingsUpdated", actor,
            $"gps={row.GpsPolicy}; manualFallback={row.AllowManualFallbackWhenGpsUnavailable}; workdays={row.WorkingDaysMask}; retention={row.GpsRetentionDays}.");
        await Db.SaveChangesAsync(ct); return ToSettings(row);
    }

    private static TenantWorkforceSettingsDetails ToSettings(TenantWorkforceSettings x) => new(x.GpsPolicy,
        x.AllowManualFallbackWhenGpsUnavailable, x.MaximumGpsAccuracyMeters, x.MaximumGpsAgeMinutes,
        x.WorksiteGeofenceRadiusMeters, x.AbsenceCutoffAfterShiftEndMinutes, x.GpsRetentionDays,
        x.HalfDayMinimumWorkedRatio, x.OvertimeHourlyRateMultiplier, x.OvertimeRoundingMinutes,
        x.UpdatedAtUtc, x.UpdatedBy, x.WorkingDaysMask, x.PaidHolidaysCountAsPayableDay);

    private static void ApplyExpectedVersion(byte[] actual, string expected)
    {
        byte[] parsed;
        try { parsed = Convert.FromBase64String(expected); }
        catch (FormatException) { throw new OperationalOperationException("The record version is invalid. Refresh the page and retry."); }
        if (!CryptographicOperations.FixedTimeEquals(actual, parsed))
            throw new DbUpdateConcurrencyException("This record changed after you opened it. Refresh and retry your update.");
    }

    private TimeZoneInfo GetTenantTimeZone(Guid tenantId)
    {
        var id = Db.TenantMilkCollectionSettings.IgnoreQueryFilters().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).FirstOrDefault();
        try { return TimeZoneInfo.FindSystemTimeZoneById(id ?? "Asia/Kolkata"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
    }

    public async Task<WorkerWorkforceDashboard> GetDashboardAsync(DateOnly businessDate, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!await HasPermissionAsync(TenantMilkCollectionPermission.WorkforceView, ct) && !TenantContext.IsWorker && !TenantContext.IsCollector)
            throw new UnauthorizedAccessException("Workforce view permission is required.");
        await RequireWorkforceReadAsync(ct);
        var workers = ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId && x.EmploymentStatus == WorkerEmploymentStatus.Active), tenantId);
        var workerIds = await workers.Select(x => x.Id).ToListAsync(ct);
        var occurrences = Db.WorkerShiftOccurrences.AsNoTracking().Where(x => x.TenantId == tenantId && x.BusinessDate == businessDate && workerIds.Contains(x.WorkerId));
        var scheduled = await occurrences.CountAsync(ct);
        var occurrenceIds = occurrences.Select(x => x.Id);
        var attendance = Db.WorkerAttendances.AsNoTracking().Where(x => x.TenantId == tenantId && occurrenceIds.Contains(x.ShiftOccurrenceId) && workerIds.Contains(x.WorkerId));
        var checkedIn = await attendance.CountAsync(x => x.CheckInAtUtc != null && x.CheckOutAtUtc == null, ct);
        var checkedOut = await attendance.CountAsync(x => x.CheckOutAtUtc != null, ct);
        var absent = await attendance.CountAsync(x => x.Status == WorkerAttendanceStatus.Absent, ct);
        var pending = await attendance.CountAsync(x => x.Status == WorkerAttendanceStatus.PendingReview, ct);
        var pendingLeaves = await Db.WorkerLeaveRequests.CountAsync(x => x.TenantId == tenantId && x.Status == WorkerLeaveRequestStatus.PendingApproval && workerIds.Contains(x.WorkerId), ct);
        var pendingCorrections = await (from correction in Db.WorkerAttendanceCorrectionRequests
            join attendanceRow in Db.WorkerAttendances on new { Id = correction.AttendanceId, correction.TenantId } equals new { Id = attendanceRow.Id, attendanceRow.TenantId }
            where correction.TenantId == tenantId && correction.Status == WorkerAttendanceCorrectionStatus.PendingApproval
                && workerIds.Contains(attendanceRow.WorkerId) select correction.Id).CountAsync(ct);
        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, GetTenantTimeZone(tenantId));
        var monthStart = new DateOnly(now.Year, now.Month, 1); var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var incentiveSum = await Db.WorkerIncentiveCalculations.Where(x => x.TenantId == tenantId && x.Status == WorkerIncentiveStatus.Approved
            && x.PeriodStart <= monthEnd && x.PeriodEnd >= monthStart && workerIds.Contains(x.WorkerId)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        decimal outstanding = 0m;
        if (TenantContext.IsOwner || TenantContext.IsManager
            && await _permissions.HasAsync(TenantMilkCollectionPermission.PayrollView, ct))
            outstanding = await Db.WorkerPayrollPeriods.Where(x => x.TenantId == tenantId && x.Status != WorkerPayrollStatus.Cancelled)
                .SumAsync(x => (decimal?)(x.TotalNet - x.TotalPaid), ct) ?? 0m;
        return new WorkerWorkforceDashboard(businessDate, workerIds.Count, scheduled, checkedIn, checkedOut, absent,
            pending, pendingLeaves, pendingCorrections, incentiveSum, outstanding);
    }
}
