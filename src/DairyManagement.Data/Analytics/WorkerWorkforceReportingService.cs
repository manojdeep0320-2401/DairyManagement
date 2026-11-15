using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class WorkerWorkforceService
{
    public async Task<IReadOnlyList<WorkerAttendanceReportRow>> GetAttendanceReportAsync(DateOnly startDate, DateOnly endDate,
        Guid? centreId, int page, int pageSize, CancellationToken ct)
    {
        ValidateReportRange(startDate, endDate, page, pageSize);
        await RequireWorkforceReadAsync(ct);
        var tenantId = RequireTenantId();
        var visibleWorkerIds = await ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId), tenantId)
            .Select(x => x.Id).ToListAsync(ct);
        var attendance = await (from row in Db.WorkerAttendances.AsNoTracking()
            join occurrence in Db.WorkerShiftOccurrences.AsNoTracking() on new { row.ShiftOccurrenceId, row.TenantId } equals new { ShiftOccurrenceId = occurrence.Id, occurrence.TenantId }
            join worker in Db.Workers.AsNoTracking() on new { row.WorkerId, row.TenantId } equals new { WorkerId = worker.Id, worker.TenantId }
            where row.TenantId == tenantId && visibleWorkerIds.Contains(row.WorkerId)
                && occurrence.BusinessDate >= startDate && occurrence.BusinessDate <= endDate
            select new { Worker = worker, row.Status, row.LateMinutes, row.OvertimeMinutes, occurrence.BusinessDate }).ToListAsync(ct);
        var query = attendance.GroupBy(x => new { x.Worker.Id, x.Worker.WorkerCode, x.Worker.FullName })
            .Select(g => new WorkerAttendanceReportRow(g.Key.Id, g.Key.WorkerCode, g.Key.FullName, null, null,
                g.Count(x => x.Status == WorkerAttendanceStatus.Present), g.Count(x => x.Status == WorkerAttendanceStatus.HalfDay),
                g.Count(x => x.Status == WorkerAttendanceStatus.Absent), g.Count(x => x.Status == WorkerAttendanceStatus.OnLeave),
                g.Count(x => x.LateMinutes > 0), g.Sum(x => x.LateMinutes), g.Sum(x => x.OvertimeMinutes)))
            .OrderBy(x => x.WorkerName, StringComparer.Ordinal).AsEnumerable();
        var rows = query.ToList();
        if (centreId.HasValue)
        {
            var workerIds = await Db.WorkerWorksiteAssignments.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.Kind == WorkerAssignmentKind.Centre && x.CentreId == centreId && x.EffectiveFrom <= endDate
                && (x.EffectiveTo == null || x.EffectiveTo >= startDate)).Select(x => x.WorkerId).Distinct().ToListAsync(ct);
            rows = rows.Where(x => workerIds.Contains(x.WorkerId)).ToList();
        }
        var centres = await (from a in Db.WorkerWorksiteAssignments.AsNoTracking()
            join c in Db.ChillingCentres.AsNoTracking() on new { Id = a.CentreId, a.TenantId } equals new { Id = (Guid?)c.Id, c.TenantId }
            where a.TenantId == tenantId && a.Kind == WorkerAssignmentKind.Centre && a.EffectiveFrom <= endDate && (a.EffectiveTo == null || a.EffectiveTo >= startDate)
            select new { a.WorkerId, Code = c.CentreCode }).ToListAsync(ct);
        var routes = await (from a in Db.WorkerWorksiteAssignments.AsNoTracking()
            join r in Db.CollectionRoutes.AsNoTracking() on new { Id = a.RouteId, a.TenantId } equals new { Id = (Guid?)r.Id, r.TenantId }
            where a.TenantId == tenantId && a.Kind == WorkerAssignmentKind.Route && a.EffectiveFrom <= endDate && (a.EffectiveTo == null || a.EffectiveTo >= startDate)
            select new { a.WorkerId, Code = r.RouteCode }).ToListAsync(ct);
        return rows.Select(x => x with { CentreCode = centres.FirstOrDefault(y => y.WorkerId == x.WorkerId)?.Code,
            RouteCode = routes.FirstOrDefault(y => y.WorkerId == x.WorkerId)?.Code })
            .OrderBy(x => x.WorkerName, StringComparer.Ordinal).Skip((page - 1) * pageSize).Take(pageSize).ToList();
    }

    public async Task<IReadOnlyList<WorkerPerformanceReportRow>> GetPerformanceReportAsync(DateOnly startDate, DateOnly endDate,
        Guid? centreId, int page, int pageSize, CancellationToken ct)
    {
        ValidateReportRange(startDate, endDate, page, pageSize);
        await RequireWorkforceReadAsync(ct);
        var tenantId = RequireTenantId();
        var workers = await ScopeWorkers(Db.Workers.AsNoTracking().Where(x => x.TenantId == tenantId && x.CollectorId != null), tenantId)
            .Select(x => new { x.Id, x.WorkerCode, x.FullName, CollectorId = x.CollectorId!.Value }).ToListAsync(ct);
        var collections = await Db.MilkCollections.AsNoTracking().Where(x => x.TenantId == tenantId && x.CollectionDate >= startDate && x.CollectionDate <= endDate
            && x.SyncStatus == MilkCollectionSyncStatus.ServerRecorded && x.CollectionStatus != MilkCollectionStatus.RequiresReview)
            .ToListAsync(ct);
        var collectionIds = collections.Select(x => x.Id).ToArray();
        var decisions = collectionIds.Length == 0 ? [] : await Db.MilkQualityDecisions.AsNoTracking()
            .Where(x => x.TenantId == tenantId && collectionIds.Contains(x.MilkCollectionId)).OrderBy(x => x.SequenceNumber).ToListAsync(ct);
        var latest = decisions.GroupBy(x => x.MilkCollectionId).ToDictionary(x => x.Key, x => x.OrderByDescending(y => y.SequenceNumber).First());
        var corrections = collectionIds.Length == 0 ? new HashSet<Guid>() : (await Db.MilkCollectionCorrections.AsNoTracking()
            .Where(x => x.TenantId == tenantId && collectionIds.Contains(x.MilkCollectionId) && x.Status == MilkCollectionCorrectionStatus.Applied)
            .Select(x => x.MilkCollectionId).Distinct().ToListAsync(ct)).ToHashSet();
        var centerWorkerIds = centreId.HasValue ? await Db.WorkerWorksiteAssignments.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.Kind == WorkerAssignmentKind.Centre && x.CentreId == centreId && x.EffectiveFrom <= endDate && (x.EffectiveTo == null || x.EffectiveTo >= startDate))
            .Select(x => x.WorkerId).Distinct().ToListAsync(ct) : null;
        var centreCodes = await (from a in Db.WorkerWorksiteAssignments.AsNoTracking()
            join c in Db.ChillingCentres.AsNoTracking() on new { Id = a.CentreId, a.TenantId } equals new { Id = (Guid?)c.Id, c.TenantId }
            where a.TenantId == tenantId && a.Kind == WorkerAssignmentKind.Centre && a.EffectiveFrom <= endDate && (a.EffectiveTo == null || a.EffectiveTo >= startDate)
            select new { a.WorkerId, c.CentreCode }).ToListAsync(ct);
        var routeCodes = await (from a in Db.WorkerWorksiteAssignments.AsNoTracking()
            join r in Db.CollectionRoutes.AsNoTracking() on new { Id = a.RouteId, a.TenantId } equals new { Id = (Guid?)r.Id, r.TenantId }
            where a.TenantId == tenantId && a.Kind == WorkerAssignmentKind.Route && a.EffectiveFrom <= endDate && (a.EffectiveTo == null || a.EffectiveTo >= startDate)
            select new { a.WorkerId, r.RouteCode }).ToListAsync(ct);
        var result = new List<WorkerPerformanceReportRow>();
        foreach (var worker in workers)
        {
            if (centerWorkerIds is not null && !centerWorkerIds.Contains(worker.Id)) continue;
            var entries = collections.Where(x => x.CollectorId == worker.CollectorId).ToList();
            var eligibleLitres = entries.Sum(c => latest.TryGetValue(c.Id, out var decision)
                && decision.Status is MilkQualityDecisionStatus.Accepted or MilkQualityDecisionStatus.PartiallyAccepted
                    ? Math.Min(c.QuantityLitres, decision.AcceptedQuantityLitres) : 0m);
            result.Add(new WorkerPerformanceReportRow(worker.Id, worker.WorkerCode, worker.FullName,
                routeCodes.FirstOrDefault(x => x.WorkerId == worker.Id)?.RouteCode,
                centreCodes.FirstOrDefault(x => x.WorkerId == worker.Id)?.CentreCode,
                entries.Count, entries.Select(x => x.FarmerId).Distinct().Count(), entries.Sum(x => x.QuantityLitres),
                eligibleLitres, entries.Count(x => corrections.Contains(x.Id))));
        }
        return result.OrderByDescending(x => x.QualityAcceptedLitres).ThenBy(x => x.WorkerName, StringComparer.Ordinal)
            .Skip((page - 1) * pageSize).Take(pageSize).ToList();
    }

    private static void ValidateReportRange(DateOnly from, DateOnly to, int page, int pageSize)
    {
        ValidatePage(page, pageSize);
        if (from > to || to.DayNumber - from.DayNumber > 366) throw new OperationalOperationException("Choose a valid report range of no more than one year.");
    }

    public async Task<ReportFile> ExportReportAsync(string report, DateOnly startDate, DateOnly endDate, Guid? centreId,
        string format, CancellationToken ct)
    {
        await RequirePermissionAsync(TenantMilkCollectionPermission.ReportsExport, ct);
        report = report.Trim().ToLowerInvariant(); format = format.Trim().ToLowerInvariant();
        if (format is not ("csv" or "xlsx" or "pdf")) throw new OperationalOperationException("Choose CSV, XLSX, or PDF format.");
        if (report is "payroll" or "incentives") await RequireManagerPermissionAsync(report == "payroll"
            ? TenantMilkCollectionPermission.PayrollExport : TenantMilkCollectionPermission.IncentiveApprove, ct);
        var generated = DateTimeOffset.UtcNow; var fileRows = new List<object?[]>(); string[] headers; string title;
        switch (report)
        {
            case "attendance":
            {
                var rows = new List<WorkerAttendanceReportRow>();
                for (var page = 1; ; page++) { var batch = await GetAttendanceReportAsync(startDate, endDate, centreId, page, 200, ct); rows.AddRange(batch); if (batch.Count < 200) break; }
                headers = ["Worker code", "Worker", "Centre", "Route", "Present shifts", "Half shifts", "Absent shifts", "Leave shifts", "Late count", "Late minutes", "Overtime minutes"];
                fileRows.AddRange(rows.Select(x => new object?[] { x.WorkerCode, x.WorkerName, x.CentreCode, x.RouteCode, x.PresentDays, x.HalfDays, x.AbsentDays, x.LeaveDays, x.LateCount, x.TotalLateMinutes, x.OvertimeMinutes }));
                title = "Worker attendance report"; break;
            }
            case "performance":
            {
                var rows = new List<WorkerPerformanceReportRow>();
                for (var page = 1; ; page++) { var batch = await GetPerformanceReportAsync(startDate, endDate, centreId, page, 200, ct); rows.AddRange(batch); if (batch.Count < 200) break; }
                headers = ["Worker code", "Worker", "Route", "Centre", "Entries", "Unique farmers", "Collected litres", "Quality accepted litres", "Corrections"];
                fileRows.AddRange(rows.Select(x => new object?[] { x.WorkerCode, x.WorkerName, x.RouteCode, x.CentreCode, x.CollectionCount, x.UniqueFarmers, x.CollectedLitres, x.QualityAcceptedLitres, x.CorrectionCount }));
                title = "Worker performance report"; break;
            }
            case "incentives":
            {
                var tenantId = RequireTenantId();
                var rows = await (from x in Db.WorkerIncentiveCalculations.AsNoTracking()
                    join w in Db.Workers.AsNoTracking() on new { x.WorkerId, x.TenantId } equals new { WorkerId = w.Id, w.TenantId }
                    where x.TenantId == tenantId && x.PeriodStart <= endDate && x.PeriodEnd >= startDate
                    orderby x.PeriodStart, w.WorkerCode select new { x.PeriodStart, x.PeriodEnd, w.WorkerCode, w.FullName, x.Status, x.AcceptedLitres, x.Amount }).Take(20_000).ToListAsync(ct);
                headers = ["Period start", "Period end", "Worker code", "Worker", "Status", "Quality accepted litres", "Amount INR"];
                fileRows.AddRange(rows.Select(x => new object?[] { x.PeriodStart, x.PeriodEnd, x.WorkerCode, x.FullName, x.Status, x.AcceptedLitres, x.Amount }));
                title = "Worker incentive report"; break;
            }
            case "payroll":
            {
                var tenantId = RequireTenantId();
                var rows = await (from line in Db.WorkerPayrollLines.AsNoTracking()
                    join period in Db.WorkerPayrollPeriods.AsNoTracking() on new { line.PayrollPeriodId, line.TenantId } equals new { PayrollPeriodId = period.Id, period.TenantId }
                    join worker in Db.Workers.AsNoTracking() on new { line.WorkerId, line.TenantId } equals new { WorkerId = worker.Id, worker.TenantId }
                    where line.TenantId == tenantId && period.PeriodStart <= endDate && period.PeriodEnd >= startDate
                    orderby period.Year, period.Month, worker.WorkerCode
                    select new { period.Year, period.Month, worker.WorkerCode, worker.FullName, line.CompensationType,
                        line.PayableDays, line.GrossAmount, line.Deductions, line.NetAmount }).Take(20_000).ToListAsync(ct);
                headers = ["Year", "Month", "Worker code", "Worker", "Compensation", "Payable days", "Gross INR", "Deductions INR", "Net INR"];
                fileRows.AddRange(rows.Select(x => new object?[] { x.Year, x.Month, x.WorkerCode, x.FullName, x.CompensationType, x.PayableDays, x.GrossAmount, x.Deductions, x.NetAmount }));
                title = "Worker payroll summary"; break;
            }
            default: throw new OperationalOperationException("Report must be attendance, performance, incentives, or payroll.");
        }
        var content = format switch
        {
            "csv" => MakeCsv(title, headers, fileRows),
            "xlsx" => MakeXlsx(title, headers, fileRows),
            _ => SimplePdf(title, fileRows.Take(25).Select(row => string.Join(" | ", row.Select(CellText))).ToArray())
        };
        var tenant = RequireTenantId();
        AddAudit(tenant, "Report", Guid.NewGuid(), "WorkforceReportExported", RequireUserId(),
            $"report={report}; format={format}; rows={fileRows.Count}; from={startDate}; to={endDate}; centre={centreId}.");
        await Db.SaveChangesAsync(ct);
        var mime = format switch { "csv" => "text/csv", "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", _ => "application/pdf" };
        return new ReportFile(content, mime, $"workforce-{report}-{generated:yyyyMMdd-HHmmss}.{(format == "xlsx" ? "xlsx" : format)}", fileRows.Count);
    }

    private static string CellText(object? value) => value switch
    {
        null => "", DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture), _ => value.ToString() ?? ""
    };

    private static byte[] MakeCsv(string title, IReadOnlyList<string> headers, IReadOnlyList<object?[]> rows)
    {
        static string Escape(string value)
        {
            if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@') value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        var text = new StringBuilder(Escape(title)).AppendLine().AppendLine(string.Join(",", headers.Select(Escape)));
        foreach (var row in rows) text.AppendLine(string.Join(",", row.Select(x => Escape(CellText(x)))));
        return Encoding.UTF8.GetBytes(text.ToString());
    }

    private static byte[] MakeXlsx(string title, IReadOnlyList<string> headers, IReadOnlyList<object?[]> rows)
    {
        using var workbook = new XLWorkbook(); var sheet = workbook.Worksheets.Add("Workforce");
        sheet.Cell(1, 1).Value = title; sheet.Range(1, 1, 1, headers.Count).Merge();
        for (var c = 0; c < headers.Count; c++) { sheet.Cell(3, c + 1).Value = headers[c]; sheet.Cell(3, c + 1).Style.Font.Bold = true; }
        for (var r = 0; r < rows.Count; r++)
            for (var c = 0; c < headers.Count; c++) sheet.Cell(r + 4, c + 1).Value = XLCellValue.FromObject(rows[r][c]);
        sheet.SheetView.FreezeRows(3); sheet.Columns().AdjustToContents(0, 60);
        using var stream = new MemoryStream(); workbook.SaveAs(stream); return stream.ToArray();
    }
}
