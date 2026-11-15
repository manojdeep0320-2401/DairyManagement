using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class WorkerWorkforceService
{
    public async Task<IReadOnlyList<WorkShiftDetails>> GetShiftsAsync(bool? activeOnly, CancellationToken ct)
    {
        await RequirePermissionAsync(TenantMilkCollectionPermission.WorkforceView, ct);
        var tenantId = RequireTenantId();
        return await Db.WorkShifts.AsNoTracking().Where(x => x.TenantId == tenantId && (!activeOnly.HasValue || x.IsActive == activeOnly.Value))
            .OrderBy(x => x.StartLocalTime).ThenBy(x => x.ShiftCode)
            .Select(x => new WorkShiftDetails(x.Id, x.ShiftCode, x.ShiftName, x.StartLocalTime, x.EndLocalTime,
                x.IsOvernight, x.GracePeriodMinutes, x.IsActive, Convert.ToBase64String(x.RowVersion))).ToListAsync(ct);
    }

    public async Task<WorkShiftDetails> CreateShiftAsync(CreateWorkShiftRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.ShiftManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        if (request.StartLocalTime == request.EndLocalTime) throw new OperationalOperationException("A shift must have a positive duration.");
        if (request.IsOvernight != (request.EndLocalTime < request.StartLocalTime))
            throw new OperationalOperationException("Mark a shift overnight only when its end time is earlier than its start time.");
        var code = request.ShiftCode.Trim().ToUpperInvariant();
        if (await Db.WorkShifts.AnyAsync(x => x.TenantId == tenantId && x.ShiftCode == code, ct))
            throw new OperationalOperationException("A shift with this code already exists.");
        var row = new WorkShift { TenantId = tenantId, ShiftCode = code, ShiftName = request.ShiftName.Trim(),
            StartLocalTime = request.StartLocalTime, EndLocalTime = request.EndLocalTime,
            IsOvernight = request.IsOvernight, GracePeriodMinutes = request.GracePeriodMinutes, CreatedBy = actor };
        Touch(row); Db.WorkShifts.Add(row);
        AddAudit(tenantId, "WorkShift", row.Id, "ShiftCreated", actor, $"{row.ShiftCode}; {row.StartLocalTime}-{row.EndLocalTime}; overnight={row.IsOvernight}.");
        await Db.SaveChangesAsync(ct);
        return new(row.Id, row.ShiftCode, row.ShiftName, row.StartLocalTime, row.EndLocalTime, row.IsOvernight,
            row.GracePeriodMinutes, row.IsActive, Convert.ToBase64String(row.RowVersion));
    }

    public async Task<WorkerShiftAssignmentDetails> AssignShiftAsync(WorkerShiftAssignmentRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.ShiftManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.Id == request.WorkerId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Worker was not found.");
        var shift = await Db.WorkShifts.SingleOrDefaultAsync(x => x.Id == request.ShiftId && x.TenantId == tenantId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active shift from this dairy.");
        if (request.EffectiveTo < request.EffectiveFrom) throw new OperationalOperationException("Shift assignment end date must be on or after its start date.");
        var overlaps = await Db.WorkerShiftAssignments.Where(x => x.TenantId == tenantId && x.WorkerId == worker.Id
                && x.EffectiveFrom <= (request.EffectiveTo ?? DateOnly.MaxValue)
                && (x.EffectiveTo == null || x.EffectiveTo >= request.EffectiveFrom))
            .Join(Db.WorkShifts, a => new { a.ShiftId, a.TenantId }, s => new { ShiftId = s.Id, s.TenantId },
                (a, s) => new { Assignment = a, Shift = s }).ToListAsync(ct);
        foreach (var existing in overlaps)
        {
            var sameDates = existing.Assignment.ShiftId == shift.Id;
            if (sameDates || !request.AllowMultipleShifts || !existing.Assignment.AllowMultipleShifts)
                throw new OperationalOperationException("The worker already has an overlapping shift assignment for these dates.");
            if (TimeWindowsOverlap(shift, existing.Shift))
                throw new OperationalOperationException("Multiple shifts are allowed for this worker, but their scheduled times cannot overlap.");
        }
        var row = new WorkerShiftAssignment { TenantId = tenantId, WorkerId = worker.Id, ShiftId = shift.Id,
            EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo,
            AllowMultipleShifts = request.AllowMultipleShifts, AssignedBy = actor };
        Touch(row); Db.WorkerShiftAssignments.Add(row);
        AddAudit(tenantId, "WorkerShiftAssignment", row.Id, "ShiftAssigned", actor,
            $"Worker={worker.Id}; shift={shift.Id}; from={row.EffectiveFrom}; to={row.EffectiveTo}; multiple={row.AllowMultipleShifts}.");
        await Db.SaveChangesAsync(ct);
        return new(row.Id, worker.Id, worker.FullName, shift.Id, shift.ShiftName, row.EffectiveFrom,
            row.EffectiveTo, row.AllowMultipleShifts, Convert.ToBase64String(row.RowVersion));
    }

    private static bool TimeWindowsOverlap(WorkShift a, WorkShift b)
    {
        static (int Start, int End) Window(WorkShift x)
        {
            var start = x.StartLocalTime.Hour * 60 + x.StartLocalTime.Minute;
            var end = x.EndLocalTime.Hour * 60 + x.EndLocalTime.Minute;
            if (x.IsOvernight) end += 1440;
            return (start, end);
        }
        var (aStart, aEnd) = Window(a); var (bStart, bEnd) = Window(b);
        return Enumerable.Range(-1, 3).Any(day => aStart < bEnd + day * 1440 && bStart + day * 1440 < aEnd);
    }

    public async Task<IReadOnlyList<WorkerShiftAssignmentDetails>> GetShiftAssignmentsAsync(Guid? workerId, DateOnly? onDate, CancellationToken ct)
    {
        await RequireWorkforceReadAsync(ct);
        var tenantId = RequireTenantId();
        var query = Db.WorkerShiftAssignments.AsNoTracking().Where(x => x.TenantId == tenantId);
        var visibleWorkerIds = await ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId)
            .Select(x => x.Id).ToListAsync(ct);
        query = query.Where(x => visibleWorkerIds.Contains(x.WorkerId));
        if (workerId.HasValue) query = query.Where(x => x.WorkerId == workerId.Value);
        if (onDate.HasValue) query = query.Where(x => x.EffectiveFrom <= onDate.Value && (x.EffectiveTo == null || x.EffectiveTo >= onDate.Value));
        return await (from a in query
            join w in Db.Workers.AsNoTracking() on new { a.WorkerId, a.TenantId } equals new { WorkerId = w.Id, w.TenantId }
            join s in Db.WorkShifts.AsNoTracking() on new { a.ShiftId, a.TenantId } equals new { ShiftId = s.Id, s.TenantId }
            orderby a.EffectiveFrom descending, w.FullName
            select new WorkerShiftAssignmentDetails(a.Id, a.WorkerId, w.FullName, a.ShiftId, s.ShiftName,
                a.EffectiveFrom, a.EffectiveTo, a.AllowMultipleShifts, Convert.ToBase64String(a.RowVersion))).ToListAsync(ct);
    }

    public async Task<WorkerAttendanceDetails> CheckInAsync(Guid? workerId, Guid? shiftAssignmentId,
        DateOnly? businessDate, RecordWorkerAttendanceEventRequest request, CancellationToken ct)
    {
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("An idempotency key is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        Worker worker;
        if (workerId.HasValue) worker = await RequireWorkerAsync(workerId.Value, TenantMilkCollectionPermission.AttendanceManage, ct);
        else worker = await FindCurrentWorkerAsync(actor, tenantId, ct)
            ?? throw new OperationalOperationException("No worker profile is linked to your account.");
        if (request.Method == WorkerAttendanceMethod.Gps && worker.ApplicationUserId != actor
            && !(worker.CollectorId.HasValue && await Db.Collectors.AnyAsync(x => x.Id == worker.CollectorId && x.ApplicationUserId == actor, ct)))
            throw new UnauthorizedAccessException("GPS attendance can only be submitted by the worker's linked account.");
        var isSelf = worker.ApplicationUserId == actor || (worker.CollectorId.HasValue
            && await Db.Collectors.AnyAsync(x => x.Id == worker.CollectorId && x.TenantId == tenantId && x.ApplicationUserId == actor, ct));
        if (request.Method == WorkerAttendanceMethod.Manual && !isSelf)
            await RequirePermissionAsync(TenantMilkCollectionPermission.AttendanceManage, ct);
        var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, GetTenantTimeZone(tenantId));
        var date = businessDate ?? DateOnly.FromDateTime(localNow.DateTime);
        var assignments = await Db.WorkerShiftAssignments.Where(x => x.TenantId == tenantId && x.WorkerId == worker.Id
                && x.EffectiveFrom <= date && (x.EffectiveTo == null || x.EffectiveTo >= date))
            .Join(Db.WorkShifts, a => new { a.ShiftId, a.TenantId }, s => new { ShiftId = s.Id, s.TenantId },
                (a, s) => new { Assignment = a, Shift = s }).ToListAsync(ct);
        var assigned = shiftAssignmentId.HasValue ? assignments.SingleOrDefault(x => x.Assignment.Id == shiftAssignmentId.Value)
            : assignments.Count == 1 ? assignments[0] : null;
        if (assigned is null)
            throw new OperationalOperationException(assignments.Count == 0
                ? "No active shift is assigned to this worker for the selected business date."
                : "Choose the shift assignment because this worker has multiple active shifts.");
        var (startsAt, endsAt) = ShiftWindow(assigned.Shift, date, GetTenantTimeZone(tenantId));
        await ValidateAttendanceCaptureAsync(worker, assigned.Assignment, request, ct);

        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var duplicate = await Db.WorkerAttendanceEvents.AsNoTracking().Where(x => x.TenantId == tenantId && x.IdempotencyKey == request.IdempotencyKey)
            .Select(x => (Guid?)x.AttendanceId).FirstOrDefaultAsync(ct);
        if (duplicate.HasValue)
        {
            var result = await GetAttendanceDetailsAsync(duplicate.Value, ct);
            await transaction.CommitAsync(ct); return result;
        }
        var occurrence = await Db.WorkerShiftOccurrences.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.WorkerId == worker.Id
            && x.ShiftAssignmentId == assigned.Assignment.Id && x.BusinessDate == date, ct);
        if (occurrence is null)
        {
            occurrence = new WorkerShiftOccurrence { TenantId = tenantId, WorkerId = worker.Id,
                ShiftAssignmentId = assigned.Assignment.Id, BusinessDate = date, StartsAtUtc = startsAt, EndsAtUtc = endsAt };
            Db.WorkerShiftOccurrences.Add(occurrence);
        }
        else if (occurrence.IsAbsenceFinalized)
            throw new OperationalOperationException("This shift's absence or holiday status has already been finalized. Submit an attendance correction request for review.");
        var attendance = await Db.WorkerAttendances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ShiftOccurrenceId == occurrence.Id, ct);
        if (attendance is null)
        {
            attendance = new WorkerAttendance { TenantId = tenantId, WorkerId = worker.Id, ShiftOccurrenceId = occurrence.Id,
                Status = WorkerAttendanceStatus.PendingReview, CreatedBy = actor };
            Touch(attendance); Db.WorkerAttendances.Add(attendance);
        }
        if (attendance.CheckInAtUtc.HasValue) throw new OperationalOperationException("This shift already has a check-in. Duplicate attendance was not recorded.");
        attendance.CheckInAtUtc = DateTimeOffset.UtcNow; attendance.CheckInMethod = request.Method; attendance.Remarks = CleanOptional(request.Remarks);
        var startLocal = TimeZoneInfo.ConvertTime(startsAt, GetTenantTimeZone(tenantId));
        var checkInLocal = TimeZoneInfo.ConvertTime(attendance.CheckInAtUtc.Value, GetTenantTimeZone(tenantId));
        attendance.LateMinutes = Math.Max(0, (int)Math.Floor((checkInLocal - startLocal).TotalMinutes) - assigned.Shift.GracePeriodMinutes);
        Touch(attendance);
        Db.WorkerAttendanceEvents.Add(CreateAttendanceEvent(tenantId, attendance.Id, WorkerAttendanceEventType.CheckIn, request, actor));
        AddAudit(tenantId, "WorkerAttendance", attendance.Id, "CheckInRecorded", actor,
            $"worker={worker.Id}; businessDate={date}; method={request.Method}; capturedGps={request.Latitude.HasValue}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return await GetAttendanceDetailsAsync(attendance.Id, ct);
    }

    private async Task<Worker?> FindCurrentWorkerAsync(string actor, Guid tenantId, CancellationToken ct)
        => await Db.Workers.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ApplicationUserId == actor, ct)
            ?? await (from w in Db.Workers where w.TenantId == tenantId && w.CollectorId != null
                join c in Db.Collectors on new { Id = w.CollectorId, w.TenantId } equals new { Id = (Guid?)c.Id, c.TenantId }
                where c.ApplicationUserId == actor select w).SingleOrDefaultAsync(ct);

    private static (DateTimeOffset StartsAt, DateTimeOffset EndsAt) ShiftWindow(WorkShift shift, DateOnly businessDate, TimeZoneInfo zone)
    {
        var startDateTime = businessDate.ToDateTime(shift.StartLocalTime, DateTimeKind.Unspecified);
        var endDateTime = businessDate.ToDateTime(shift.EndLocalTime, DateTimeKind.Unspecified);
        if (shift.IsOvernight) endDateTime = endDateTime.AddDays(1);
        if (zone.IsInvalidTime(startDateTime) || zone.IsInvalidTime(endDateTime))
            throw new OperationalOperationException("The shift falls inside a daylight-saving time gap for the tenant time zone.");
        if (zone.IsAmbiguousTime(startDateTime) || zone.IsAmbiguousTime(endDateTime))
            throw new OperationalOperationException("The shift falls inside an ambiguous daylight-saving time period; adjust the tenant-local shift time.");
        return (new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(startDateTime, zone), TimeSpan.Zero),
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(endDateTime, zone), TimeSpan.Zero));
    }

    private async Task ValidateAttendanceCaptureAsync(Worker worker, WorkerShiftAssignment assignment,
        RecordWorkerAttendanceEventRequest request, CancellationToken ct)
    {
        var settings = await Db.TenantWorkforceSettings.SingleOrDefaultAsync(x => x.TenantId == worker.TenantId, ct)
            ?? new TenantWorkforceSettings { TenantId = worker.TenantId, UpdatedBy = "System" };
        var hasCoords = request.Latitude.HasValue && request.Longitude.HasValue && request.AccuracyMeters.HasValue
            && request.LocationCapturedAtUtc.HasValue;
        if ((request.Latitude.HasValue || request.Longitude.HasValue) && !hasCoords)
            throw new OperationalOperationException("GPS latitude, longitude, accuracy, and capture time must be supplied together.");
        var gpsAvailable = request.LocationPermissionStatus == WorkerLocationPermissionStatus.Granted && hasCoords;
        if (settings.GpsPolicy == WorkerGpsPolicy.Strict && !gpsAvailable)
            throw new OperationalOperationException("This dairy requires a valid GPS reading. Check location permission and retry while online.");
        if (settings.GpsPolicy == WorkerGpsPolicy.RequireWhenAvailable && request.Method == WorkerAttendanceMethod.Manual
            && request.LocationPermissionStatus == WorkerLocationPermissionStatus.NotRequested)
            throw new OperationalOperationException("Try GPS first. Manual attendance is allowed only after the device reports that location is unavailable or denied.");
        if (settings.GpsPolicy == WorkerGpsPolicy.RequireWhenAvailable && (request.LocationPermissionStatus is WorkerLocationPermissionStatus.Denied or WorkerLocationPermissionStatus.Unavailable)
            && !settings.AllowManualFallbackWhenGpsUnavailable)
            throw new OperationalOperationException("GPS is unavailable and this dairy has disabled manual fallback.");
        if (request.Method == WorkerAttendanceMethod.Gps && !gpsAvailable)
            throw new OperationalOperationException("GPS check-in requires granted location permission and a complete location reading.");
        if (!gpsAvailable) return;
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180 || request.AccuracyMeters <= 0)
            throw new OperationalOperationException("The GPS coordinates or accuracy are outside valid ranges.");
        var age = DateTimeOffset.UtcNow - request.LocationCapturedAtUtc!.Value.ToUniversalTime();
        if (age < TimeSpan.FromMinutes(-2) || age > TimeSpan.FromMinutes(settings.MaximumGpsAgeMinutes))
            throw new OperationalOperationException("The GPS reading is stale or from the future. Capture a fresh location and retry.");
        if (request.AccuracyMeters > settings.MaximumGpsAccuracyMeters)
            throw new OperationalOperationException("The GPS reading is too inaccurate for this dairy's attendance policy.");
        var businessDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, GetTenantTimeZone(worker.TenantId)).DateTime);
        var centreId = await Db.WorkerWorksiteAssignments.AsNoTracking().Where(x => x.TenantId == worker.TenantId
                && x.WorkerId == worker.Id && x.Kind == WorkerAssignmentKind.Centre && x.EffectiveFrom <= businessDate
                && (x.EffectiveTo == null || x.EffectiveTo >= businessDate))
            .OrderByDescending(x => x.EffectiveFrom).Select(x => x.CentreId).FirstOrDefaultAsync(ct) ?? worker.PrimaryCentreId;
        if (settings.WorksiteGeofenceRadiusMeters.HasValue && centreId.HasValue)
        {
            var centre = await Db.ChillingCentres.AsNoTracking().SingleOrDefaultAsync(x => x.Id == centreId && x.TenantId == worker.TenantId, ct);
            if (centre?.Latitude is decimal latitude && centre.Longitude is decimal longitude
                && DistanceMeters((double)latitude, (double)longitude, (double)request.Latitude.GetValueOrDefault(), (double)request.Longitude.GetValueOrDefault()) > (double)settings.WorksiteGeofenceRadiusMeters.GetValueOrDefault())
                throw new OperationalOperationException("The captured location is outside the configured worksite radius.");
        }
    }

    private static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double radius = 6_371_000;
        var dLat = Degrees(lat2 - lat1); var dLon = Degrees(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Degrees(lat1)) * Math.Cos(Degrees(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return radius * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        static double Degrees(double value) => value * Math.PI / 180;
    }

    private static WorkerAttendanceEvent CreateAttendanceEvent(Guid tenantId, Guid attendanceId, WorkerAttendanceEventType type,
        RecordWorkerAttendanceEventRequest request, string actor)
        => new() { TenantId = tenantId, AttendanceId = attendanceId, EventType = type, Method = request.Method,
            IdempotencyKey = request.IdempotencyKey, ClientReportedAtUtc = request.ClientReportedAtUtc?.ToUniversalTime(),
            Latitude = request.Latitude, Longitude = request.Longitude, AccuracyMeters = request.AccuracyMeters,
            LocationCapturedAtUtc = request.LocationCapturedAtUtc?.ToUniversalTime(), LocationPermissionStatus = request.LocationPermissionStatus,
            DeviceId = CleanOptional(request.DeviceId), Remarks = CleanOptional(request.Remarks), PerformedBy = actor };

    public async Task<WorkerAttendanceDetails> CheckOutAsync(Guid attendanceId, RecordWorkerAttendanceEventRequest request, CancellationToken ct)
    {
        if (request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("An idempotency key is required.");
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var duplicate = await Db.WorkerAttendanceEvents.AsNoTracking().Where(x => x.TenantId == tenantId && x.IdempotencyKey == request.IdempotencyKey)
            .Select(x => (Guid?)x.AttendanceId).FirstOrDefaultAsync(ct);
        if (duplicate.HasValue) { var existingResult = await GetAttendanceDetailsAsync(duplicate.Value, ct); await transaction.CommitAsync(ct); return existingResult; }
        var attendance = await Db.WorkerAttendances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == attendanceId, ct)
            ?? throw new OperationalOperationException("Attendance record was not found.");
        var worker = await Db.Workers.SingleAsync(x => x.TenantId == tenantId && x.Id == attendance.WorkerId, ct);
        await RequireWorkerScopeAsync(worker, TenantMilkCollectionPermission.AttendanceManage, ct);
        var isSelf = worker.ApplicationUserId == actor || (worker.CollectorId.HasValue
            && await Db.Collectors.AnyAsync(x => x.Id == worker.CollectorId && x.TenantId == tenantId && x.ApplicationUserId == actor, ct));
        if (request.Method == WorkerAttendanceMethod.Gps && !isSelf)
            throw new UnauthorizedAccessException("GPS checkout can only be submitted by the worker's linked account.");
        if (request.Method == WorkerAttendanceMethod.Manual && !isSelf)
            await RequirePermissionAsync(TenantMilkCollectionPermission.AttendanceManage, ct);
        var shiftAssignmentId = await Db.WorkerShiftOccurrences.Where(o => o.TenantId == tenantId && o.Id == attendance.ShiftOccurrenceId)
            .Select(o => o.ShiftAssignmentId).SingleAsync(ct);
        var assignment = await Db.WorkerShiftAssignments.SingleAsync(x => x.TenantId == tenantId && x.Id == shiftAssignmentId, ct);
        await ValidateAttendanceCaptureAsync(worker, assignment, request, ct);
        if (!attendance.CheckInAtUtc.HasValue) throw new OperationalOperationException("This attendance record has no check-in to check out.");
        if (attendance.CheckOutAtUtc.HasValue) throw new OperationalOperationException("This shift already has a check-out.");
        var now = DateTimeOffset.UtcNow;
        if (now < attendance.CheckInAtUtc.Value) throw new OperationalOperationException("Checkout time cannot be earlier than check-in time.");
        var occurrence = await Db.WorkerShiftOccurrences.SingleAsync(x => x.TenantId == tenantId && x.Id == attendance.ShiftOccurrenceId, ct);
        var shift = await Db.WorkShifts.SingleAsync(x => x.TenantId == tenantId && x.Id == assignment.ShiftId, ct);
        var settings = await Db.TenantWorkforceSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? new TenantWorkforceSettings { TenantId = tenantId, UpdatedBy = "System" };
        attendance.CheckOutAtUtc = now; attendance.CheckOutMethod = request.Method;
        attendance.WorkedMinutes = Math.Max(0, (int)Math.Floor((now - attendance.CheckInAtUtc.Value).TotalMinutes));
        var localNow = TimeZoneInfo.ConvertTime(now, GetTenantTimeZone(tenantId));
        var localEnd = TimeZoneInfo.ConvertTime(occurrence.EndsAtUtc, GetTenantTimeZone(tenantId));
        attendance.EarlyDepartureMinutes = Math.Max(0, (int)Math.Floor((localEnd - localNow).TotalMinutes));
        attendance.OvertimeMinutes = Math.Max(0, (int)Math.Floor((now - occurrence.EndsAtUtc).TotalMinutes));
        var plannedMinutes = Math.Max(1, (int)Math.Floor((occurrence.EndsAtUtc - occurrence.StartsAtUtc).TotalMinutes));
        var ratio = (decimal)attendance.WorkedMinutes.Value / plannedMinutes;
        attendance.Status = ratio >= 1m ? WorkerAttendanceStatus.PendingReview
            : ratio >= settings.HalfDayMinimumWorkedRatio ? WorkerAttendanceStatus.HalfDay
            : WorkerAttendanceStatus.PendingReview;
        attendance.Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? attendance.Remarks : request.Remarks.Trim();
        Touch(attendance); Db.WorkerAttendanceEvents.Add(CreateAttendanceEvent(tenantId, attendance.Id, WorkerAttendanceEventType.CheckOut, request, actor));
        AddAudit(tenantId, "WorkerAttendance", attendance.Id, "CheckOutRecorded", actor,
            $"worker={worker.Id}; method={request.Method}; workedMinutes={attendance.WorkedMinutes}; overtimePending={attendance.OvertimeMinutes}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return await GetAttendanceDetailsAsync(attendance.Id, ct);
    }

    public async Task<int> FinalizeAbsencesAsync(DateOnly businessDate, CancellationToken ct)
    {
        await RequirePermissionAsync(TenantMilkCollectionPermission.AttendanceManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId(); var zone = GetTenantTimeZone(tenantId);
        var now = DateTimeOffset.UtcNow;
        var settings = await Db.TenantWorkforceSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? new TenantWorkforceSettings { TenantId = tenantId, UpdatedBy = "System" };
        if (settings.WorkingDaysMask[(int)businessDate.DayOfWeek == 0 ? 6 : (int)businessDate.DayOfWeek - 1] != '1') return 0;
        var scopedWorkerIds = await ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId).Select(x => x.Id).ToListAsync(ct);
        var holidayRows = await Db.WorkerHolidays.AsNoTracking().Where(x => x.TenantId == tenantId && x.BusinessDate == businessDate).ToListAsync(ct);
        var leaveRows = await Db.WorkerLeaveRequests.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.Status == WorkerLeaveRequestStatus.Approved && x.StartDate <= businessDate && x.EndDate >= businessDate)
            .Select(x => x.WorkerId).ToListAsync(ct);
        var assignments = await Db.WorkerShiftAssignments.Where(x => x.TenantId == tenantId && scopedWorkerIds.Contains(x.WorkerId) && x.EffectiveFrom <= businessDate
                && (x.EffectiveTo == null || x.EffectiveTo >= businessDate))
            .Join(Db.WorkShifts, a => new { a.ShiftId, a.TenantId }, s => new { ShiftId = s.Id, s.TenantId },
                (a, s) => new { Assignment = a, Shift = s }).Join(Db.Workers,
                a => new { a.Assignment.WorkerId, a.Assignment.TenantId }, w => new { WorkerId = w.Id, w.TenantId },
                (a, w) => new { a.Assignment, a.Shift, Worker = w })
            .Where(x => x.Worker.EmploymentStatus == WorkerEmploymentStatus.Active).ToListAsync(ct);
        var finalized = 0;
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        foreach (var item in assignments)
        {
            var (startsAt, endsAt) = ShiftWindow(item.Shift, businessDate, zone);
            if (now < endsAt.AddMinutes(settings.AbsenceCutoffAfterShiftEndMinutes)) continue;
            var centreId = await Db.WorkerWorksiteAssignments.AsNoTracking().Where(x => x.TenantId == tenantId
                    && x.WorkerId == item.Worker.Id && x.Kind == WorkerAssignmentKind.Centre && x.EffectiveFrom <= businessDate
                    && (x.EffectiveTo == null || x.EffectiveTo >= businessDate))
                .OrderByDescending(x => x.EffectiveFrom).Select(x => x.CentreId).FirstOrDefaultAsync(ct) ?? item.Worker.PrimaryCentreId;
            var holiday = holidayRows.Any(x => x.CentreScopeJson == null || ParseCentre(x.CentreScopeJson) == centreId);
            var isOnLeave = leaveRows.Contains(item.Worker.Id);
            var occurrence = await Db.WorkerShiftOccurrences.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.WorkerId == item.Worker.Id
                && x.ShiftAssignmentId == item.Assignment.Id && x.BusinessDate == businessDate, ct);
            if (occurrence is null)
            {
                occurrence = new WorkerShiftOccurrence { TenantId = tenantId, WorkerId = item.Worker.Id,
                    ShiftAssignmentId = item.Assignment.Id, BusinessDate = businessDate, StartsAtUtc = startsAt, EndsAtUtc = endsAt };
                Db.WorkerShiftOccurrences.Add(occurrence);
            }
            if (occurrence.IsAbsenceFinalized) continue;
            occurrence.IsAbsenceFinalized = true;
            var attendance = await Db.WorkerAttendances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ShiftOccurrenceId == occurrence.Id, ct);
            if (attendance is null)
            {
                var finalStatus = isOnLeave ? WorkerAttendanceStatus.OnLeave
                    : holiday ? WorkerAttendanceStatus.Holiday : WorkerAttendanceStatus.Absent;
                attendance = new WorkerAttendance { TenantId = tenantId, WorkerId = item.Worker.Id, ShiftOccurrenceId = occurrence.Id,
                    Status = finalStatus, CreatedBy = actor };
                Touch(attendance); Db.WorkerAttendances.Add(attendance);
                if (finalStatus == WorkerAttendanceStatus.Absent) finalized++;
            }
        }
        AddAudit(tenantId, "WorkerAttendance", Guid.NewGuid(), "AbsencesFinalized", actor, $"date={businessDate}; created={finalized}.");
        await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return finalized;
    }

    public async Task<WorkerAttendanceDetails> ReviewAttendanceAsync(Guid attendanceId,
        ReviewWorkerAttendanceRequest request, CancellationToken ct)
    {
        await RequirePermissionAsync(TenantMilkCollectionPermission.AttendanceManage, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var attendance = await Db.WorkerAttendances.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == attendanceId, ct)
            ?? throw new OperationalOperationException("Attendance record was not found.");
        var targetWorker = await Db.Workers.SingleAsync(x => x.TenantId == tenantId && x.Id == attendance.WorkerId, ct);
        await RequireWorkerScopeAsync(targetWorker, TenantMilkCollectionPermission.AttendanceManage, ct);
        ApplyExpectedVersion(attendance.RowVersion, request.ExpectedRowVersion);
        if (attendance.CheckInAtUtc.HasValue && request.Status == WorkerAttendanceStatus.Absent)
            throw new OperationalOperationException("Attendance with a captured check-in cannot be finalized as absent. Submit a correction request.");
        if (!Enum.IsDefined(request.Status) || request.Status == WorkerAttendanceStatus.PendingReview)
            throw new OperationalOperationException("Choose a final attendance status.");
        attendance.Status = request.Status;
        if (!string.IsNullOrWhiteSpace(request.Remarks)) attendance.Remarks = request.Remarks.Trim();
        Touch(attendance); AddAudit(tenantId, "WorkerAttendance", attendance.Id, "AttendanceReviewed", actor, $"status={request.Status}; remarks={CleanOptional(request.Remarks)}.");
        await Db.SaveChangesAsync(ct); return await GetAttendanceDetailsAsync(attendance.Id, ct);
    }

    public async Task<IReadOnlyList<WorkerAttendanceDetails>> SearchAttendanceAsync(DateOnly from, DateOnly to,
        Guid? workerId, Guid? centreId, int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize); await RequireWorkforceReadAsync(ct);
        if (from > to || to.DayNumber - from.DayNumber > 366) throw new OperationalOperationException("Choose a valid date range of no more than one year.");
        var tenantId = RequireTenantId();
        var query = Db.WorkerAttendances.AsNoTracking().Where(x => x.TenantId == tenantId);
        var visibleWorkerIds = await ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId)
            .Select(x => x.Id).ToListAsync(ct);
        query = query.Where(x => visibleWorkerIds.Contains(x.WorkerId));
        var occurrences = Db.WorkerShiftOccurrences.AsNoTracking().Where(x => x.TenantId == tenantId && x.BusinessDate >= from && x.BusinessDate <= to);
        if (workerId.HasValue) query = query.Where(x => x.WorkerId == workerId.Value);
        if (centreId.HasValue)
        {
            var workerIds = Db.WorkerWorksiteAssignments.AsNoTracking().Where(x => x.TenantId == tenantId && x.Kind == WorkerAssignmentKind.Centre
                && x.CentreId == centreId && x.EffectiveFrom <= to && (x.EffectiveTo == null || x.EffectiveTo >= from)).Select(x => x.WorkerId);
            query = query.Where(x => workerIds.Contains(x.WorkerId));
        }
        var ids = await (from a in query join o in occurrences on new { a.ShiftOccurrenceId, a.TenantId } equals new { ShiftOccurrenceId = o.Id, o.TenantId }
            orderby o.BusinessDate descending, a.CreatedAtUtc descending select a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var results = new List<WorkerAttendanceDetails>(ids.Count);
        foreach (var id in ids) results.Add(await GetAttendanceDetailsAsync(id, ct));
        return results;
    }

    private async Task<WorkerAttendanceDetails> GetAttendanceDetailsAsync(Guid id, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var data = await (from a in Db.WorkerAttendances.AsNoTracking().Where(x => x.Id == id && x.TenantId == tenantId)
            join w in Db.Workers.AsNoTracking() on new { a.WorkerId, a.TenantId } equals new { WorkerId = w.Id, w.TenantId }
            join o in Db.WorkerShiftOccurrences.AsNoTracking() on new { a.ShiftOccurrenceId, a.WorkerId, a.TenantId } equals new { ShiftOccurrenceId = o.Id, o.WorkerId, o.TenantId }
            join sa in Db.WorkerShiftAssignments.AsNoTracking() on new { o.ShiftAssignmentId, o.TenantId } equals new { ShiftAssignmentId = sa.Id, sa.TenantId }
            join s in Db.WorkShifts.AsNoTracking() on new { sa.ShiftId, sa.TenantId } equals new { ShiftId = s.Id, s.TenantId }
            select new { Attendance = a, Worker = w, Occurrence = o, Shift = s }).SingleOrDefaultAsync(ct)
            ?? throw new OperationalOperationException("Attendance record was not found.");
        var canLocation = await HasPermissionAsync(TenantMilkCollectionPermission.AttendanceLocationView, ct);
        var events = await Db.WorkerAttendanceEvents.AsNoTracking().Where(x => x.TenantId == tenantId && x.AttendanceId == id)
            .OrderBy(x => x.ReceivedAtUtc).Select(x => new WorkerAttendanceEventDetails(x.Id, x.EventType, x.Method, x.ReceivedAtUtc,
                canLocation ? x.Latitude : null, canLocation ? x.Longitude : null, canLocation ? x.AccuracyMeters : null,
                canLocation ? x.LocationCapturedAtUtc : null, x.LocationPermissionStatus, x.DeviceId, x.Remarks)).ToListAsync(ct);
        return new WorkerAttendanceDetails(data.Attendance.Id, data.Attendance.WorkerId, data.Worker.WorkerCode,
            data.Worker.FullName, data.Occurrence.Id, data.Occurrence.BusinessDate, data.Shift.ShiftName,
            data.Occurrence.StartsAtUtc, data.Occurrence.EndsAtUtc, data.Attendance.CheckInAtUtc,
            data.Attendance.CheckOutAtUtc, data.Attendance.Status, data.Attendance.CheckInMethod,
            data.Attendance.CheckOutMethod, data.Attendance.WorkedMinutes, data.Attendance.LateMinutes,
            data.Attendance.EarlyDepartureMinutes, data.Attendance.OvertimeMinutes, data.Attendance.Remarks,
            Convert.ToBase64String(data.Attendance.RowVersion), events);
    }

    public async Task<AttendanceCorrectionDetails> RequestAttendanceCorrectionAsync(Guid attendanceId,
        AttendanceCorrectionRequest request, CancellationToken ct)
    {
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var attendance = await Db.WorkerAttendances.SingleOrDefaultAsync(x => x.Id == attendanceId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Attendance record was not found.");
        var worker = await Db.Workers.SingleAsync(x => x.Id == attendance.WorkerId && x.TenantId == tenantId, ct);
        await RequireWorkerScopeAsync(worker, TenantMilkCollectionPermission.AttendanceManage, ct);
        ApplyExpectedVersion(attendance.RowVersion, request.ExpectedRowVersion);
        if (request.ProposedCheckOutAtUtc < request.ProposedCheckInAtUtc)
            throw new OperationalOperationException("Proposed checkout cannot be earlier than proposed check-in.");
        var pending = await Db.WorkerAttendanceCorrectionRequests.AnyAsync(x => x.TenantId == tenantId && x.AttendanceId == attendanceId
            && x.Status == WorkerAttendanceCorrectionStatus.PendingApproval, ct);
        if (pending) throw new OperationalOperationException("A correction request is already awaiting review for this attendance record.");
        var approvedPeriod = await (from line in Db.WorkerPayrollLines.AsNoTracking()
            join period in Db.WorkerPayrollPeriods.AsNoTracking() on new { line.PayrollPeriodId, line.TenantId } equals new { PayrollPeriodId = period.Id, period.TenantId }
            where line.TenantId == tenantId && line.WorkerId == worker.Id && (period.Status == WorkerPayrollStatus.Approved
                || period.Status == WorkerPayrollStatus.PartiallyPaid || period.Status == WorkerPayrollStatus.Paid)
            select (bool?)(period.PeriodStart <= Db.WorkerShiftOccurrences.Where(o => o.Id == attendance.ShiftOccurrenceId).Select(o => o.BusinessDate).FirstOrDefault()
                && period.PeriodEnd >= Db.WorkerShiftOccurrences.Where(o => o.Id == attendance.ShiftOccurrenceId).Select(o => o.BusinessDate).FirstOrDefault()))
            .AnyAsync(x => x == true, ct);
        if (request.ProposedStatus == WorkerAttendanceStatus.PendingReview || !Enum.IsDefined(request.ProposedStatus))
            throw new OperationalOperationException("Choose a valid proposed final attendance status.");
        var before = JsonSerializer.Serialize(new { attendance.CheckInAtUtc, attendance.CheckOutAtUtc, attendance.Status, attendance.WorkedMinutes, attendance.LateMinutes, attendance.EarlyDepartureMinutes, attendance.OvertimeMinutes });
        var proposed = JsonSerializer.Serialize(new { CheckInAtUtc = request.ProposedCheckInAtUtc?.ToUniversalTime(), CheckOutAtUtc = request.ProposedCheckOutAtUtc?.ToUniversalTime(), Status = request.ProposedStatus });
        var correction = new WorkerAttendanceCorrectionRequest { TenantId = tenantId, AttendanceId = attendanceId,
            OriginalSnapshotJson = before, ProposedSnapshotJson = proposed, Reason = request.Reason.Trim(), RequestedBy = actor,
            ExpectedAttendanceRowVersion = attendance.RowVersion.ToArray(), RequiresPayrollAdjustment = approvedPeriod };
        Touch(correction); Db.WorkerAttendanceCorrectionRequests.Add(correction);
        AddAudit(tenantId, "WorkerAttendanceCorrectionRequest", correction.Id, "CorrectionRequested", actor,
            $"attendance={attendanceId}; priorApprovedPayroll={approvedPeriod}; reason={correction.Reason}");
        await Db.SaveChangesAsync(ct);
        return await GetCorrectionDetailsAsync(correction, ct);
    }

    public async Task<AttendanceCorrectionDetails> ReviewAttendanceCorrectionAsync(Guid correctionId,
        ReviewAttendanceCorrectionRequest request, CancellationToken ct)
    {
        await RequireManagerPermissionAsync(TenantMilkCollectionPermission.AttendanceCorrectionApprove, ct);
        var tenantId = RequireTenantId(); var actor = RequireUserId();
        var correction = await Db.WorkerAttendanceCorrectionRequests.SingleOrDefaultAsync(x => x.Id == correctionId && x.TenantId == tenantId, ct)
            ?? throw new OperationalOperationException("Correction request was not found.");
        var targetAttendance = await Db.WorkerAttendances.SingleAsync(x => x.Id == correction.AttendanceId && x.TenantId == tenantId, ct);
        var targetWorker = await Db.Workers.SingleAsync(x => x.Id == targetAttendance.WorkerId && x.TenantId == tenantId, ct);
        await RequireWorkerScopeAsync(targetWorker, TenantMilkCollectionPermission.AttendanceCorrectionApprove, ct);
        ApplyExpectedVersion(correction.RowVersion, request.ExpectedRowVersion);
        if (correction.Status != WorkerAttendanceCorrectionStatus.PendingApproval) throw new OperationalOperationException("This correction request has already been reviewed.");
        var attendance = await Db.WorkerAttendances.SingleAsync(x => x.Id == correction.AttendanceId && x.TenantId == tenantId, ct);
        ApplyExpectedVersion(attendance.RowVersion, Convert.ToBase64String(correction.ExpectedAttendanceRowVersion));
        correction.ReviewedBy = actor; correction.ReviewedAtUtc = DateTimeOffset.UtcNow; correction.ReviewReason = request.Reason.Trim();
        correction.Status = request.Approve ? WorkerAttendanceCorrectionStatus.Approved : WorkerAttendanceCorrectionStatus.Rejected;
        if (request.Approve)
        {
            if (correction.RequiresPayrollAdjustment && !request.PayrollImpactReviewed)
                throw new OperationalOperationException("This attendance is already in approved payroll. Review its payroll impact before approving the correction.");
            using var proposed = JsonDocument.Parse(correction.ProposedSnapshotJson);
            var root = proposed.RootElement;
            attendance.CheckInAtUtc = root.GetProperty("CheckInAtUtc").ValueKind == JsonValueKind.Null ? null : root.GetProperty("CheckInAtUtc").GetDateTimeOffset().ToUniversalTime();
            attendance.CheckOutAtUtc = root.GetProperty("CheckOutAtUtc").ValueKind == JsonValueKind.Null ? null : root.GetProperty("CheckOutAtUtc").GetDateTimeOffset().ToUniversalTime();
            attendance.Status = ReadStatus(root.GetProperty("Status"));
            attendance.WorkedMinutes = attendance.CheckInAtUtc.HasValue && attendance.CheckOutAtUtc.HasValue
                ? Math.Max(0, (int)(attendance.CheckOutAtUtc.Value - attendance.CheckInAtUtc.Value).TotalMinutes) : null;
            Touch(attendance);
            Db.WorkerAttendanceEvents.Add(new WorkerAttendanceEvent { TenantId = tenantId, AttendanceId = attendance.Id,
                EventType = WorkerAttendanceEventType.Correction, Method = WorkerAttendanceMethod.Manual,
                IdempotencyKey = Guid.NewGuid(), LocationPermissionStatus = WorkerLocationPermissionStatus.NotRequested,
                PerformedBy = actor, Remarks = correction.Reason });
            if (correction.RequiresPayrollAdjustment)
            {
                var occurrence = await Db.WorkerShiftOccurrences.SingleAsync(x => x.Id == attendance.ShiftOccurrenceId && x.TenantId == tenantId, ct);
                var period = await (from p in Db.WorkerPayrollPeriods
                    join l in Db.WorkerPayrollLines on new { PayrollPeriodId = p.Id, p.TenantId } equals new { l.PayrollPeriodId, l.TenantId }
                    where p.TenantId == tenantId && l.WorkerId == attendance.WorkerId && p.PeriodStart <= occurrence.BusinessDate && p.PeriodEnd >= occurrence.BusinessDate
                        && (p.Status == WorkerPayrollStatus.Approved || p.Status == WorkerPayrollStatus.PartiallyPaid || p.Status == WorkerPayrollStatus.Paid)
                    select p).FirstOrDefaultAsync(ct);
                if (period is not null)
                {
                    var line = await Db.WorkerPayrollLines.SingleAsync(x => x.TenantId == tenantId && x.PayrollPeriodId == period.Id && x.WorkerId == attendance.WorkerId, ct);
                    var oldDays = SnapshotPayableDays(correction.OriginalSnapshotJson);
                    var newDays = PayableDayValue(attendance.Status);
                    var dailyRate = line.CompensationType == WorkerCompensationType.MonthlySalary
                        ? line.BaseRate / Math.Max(1m, line.ScheduledDays) : line.BaseRate;
                    var delta = decimal.Round((newDays - oldDays) * dailyRate, 2, MidpointRounding.AwayFromZero);
                    Db.WorkerPayrollAdjustments.Add(new WorkerPayrollAdjustment { TenantId = tenantId, PayrollPeriodId = period.Id,
                        WorkerId = attendance.WorkerId, SourceCorrectionId = correction.Id, Kind = WorkerPayrollAdjustmentKind.PostPayrollCorrection,
                        AmountDelta = delta, Reason = $"Attendance correction {correction.Id}: {correction.Reason}",
                        RequestedBy = actor, Status = WorkerPayrollAdjustmentStatus.PendingApproval });
                }
            }
        }
        Touch(correction);
        AddAudit(tenantId, "WorkerAttendanceCorrectionRequest", correction.Id,
            request.Approve ? "CorrectionApproved" : "CorrectionRejected", actor,
            $"reason={request.Reason}; payrollImpactReviewed={request.PayrollImpactReviewed}.");
        await Db.SaveChangesAsync(ct); return await GetCorrectionDetailsAsync(correction, ct);
    }

    private static decimal SnapshotPayableDays(string json)
    {
        using var document = JsonDocument.Parse(json);
        return PayableDayValue(ReadStatus(document.RootElement.GetProperty("Status")));
    }
    private static WorkerAttendanceStatus ReadStatus(JsonElement element) => element.ValueKind == JsonValueKind.String
        ? Enum.Parse<WorkerAttendanceStatus>(element.GetString()!, true)
        : (WorkerAttendanceStatus)element.GetInt32();
    private static decimal PayableDayValue(WorkerAttendanceStatus status) => status switch
    {
        WorkerAttendanceStatus.Present or WorkerAttendanceStatus.Holiday => 1m,
        WorkerAttendanceStatus.HalfDay => .5m,
        _ => 0m
    };

    private async Task<AttendanceCorrectionDetails> GetCorrectionDetailsAsync(WorkerAttendanceCorrectionRequest row, CancellationToken ct)
    {
        var name = await Db.WorkerAttendances.Where(x => x.Id == row.AttendanceId && x.TenantId == row.TenantId)
            .Join(Db.Workers, a => new { a.WorkerId, a.TenantId }, w => new { WorkerId = w.Id, w.TenantId }, (_, w) => w.FullName).SingleAsync(ct);
        return new(row.Id, row.AttendanceId, name, row.OriginalSnapshotJson, row.ProposedSnapshotJson, row.Reason,
            row.Status, row.RequestedBy, row.RequestedAtUtc, row.ReviewedBy, row.ReviewedAtUtc,
            row.ReviewReason, row.RequiresPayrollAdjustment, Convert.ToBase64String(row.RowVersion));
    }

    public async Task<IReadOnlyList<AttendanceCorrectionDetails>> SearchAttendanceCorrectionsAsync(bool? pendingOnly, int page, int pageSize, CancellationToken ct)
    {
        ValidatePage(page, pageSize); await RequireWorkforceReadAsync(ct);
        var tenantId = RequireTenantId(); var query = Db.WorkerAttendanceCorrectionRequests.Where(x => x.TenantId == tenantId);
        var visibleWorkerIds = ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId).Select(x => x.Id);
        query = query.Where(x => Db.WorkerAttendances.Any(a => a.Id == x.AttendanceId && a.TenantId == tenantId && visibleWorkerIds.Contains(a.WorkerId)));
        if (pendingOnly == true) query = query.Where(x => x.Status == WorkerAttendanceCorrectionStatus.PendingApproval);
        var rows = await query.OrderByDescending(x => x.RequestedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<AttendanceCorrectionDetails>(rows.Count);
        foreach (var row in rows) result.Add(await GetCorrectionDetailsAsync(row, ct));
        return result;
    }
}
