using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Analytics;

/// <summary>Exports the same tenant-scoped collection report rows used by preview.</summary>
public sealed class ReportExportService : TenantOperationsServiceBase, IReportExportService
{
    private const int MaxTabularRows = 20_000;
    private const int MaxPdfRows = 500;
    private readonly IAnalyticsReportService reports;
    private readonly IDashboardService dashboard;
    private readonly ITenantMilkCollectionPermissionService permissions;
    private readonly IFarmerAdvanceService advances;
    private readonly IChillingOperationsService? chilling;

    public ReportExportService(ApplicationDbContext db, ITenantContext tenantContext,
        IAnalyticsReportService reports, IDashboardService dashboard, ITenantMilkCollectionPermissionService permissions,
        IFarmerAdvanceService advances, IChillingOperationsService? chilling = null)
        : base(db, tenantContext)
    {
        this.reports = reports;
        this.dashboard = dashboard;
        this.permissions = permissions;
        this.advances = advances;
        this.chilling = chilling;
    }

    public Task<ReportFile> ExportCollectionsAsync(DashboardFilter filter, string format, CancellationToken cancellationToken)
        => ExportAsync("collections", filter, format, cancellationToken);

    public async Task<ReportFile> ExportChillingAsync(DateOnly from, DateOnly to, Guid? centreId, string format,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        await RequireExportPermissionAsync(cancellationToken);
        format = format?.Trim().ToLowerInvariant() ?? "";
        ValidateFormat(format);
        if (from > to) throw new OperationalOperationException("Report start date must be on or before its end date.");
        var rows = await (chilling ?? throw new InvalidOperationException("Chilling operations service is unavailable."))
            .GetReportAsync(from, to, centreId, cancellationToken);
        var maximum = format == "pdf" ? MaxPdfRows : MaxTabularRows;
        if (rows.Count > maximum)
            throw new OperationalOperationException($"This {format.ToUpperInvariant()} export is limited to {maximum:N0} rows. Narrow the date or centre filters.");
        var grid = new ReportGrid("Chilling centre operations report",
            ["Business date", "Centre code", "Centre", "Received L", "Usable stock L", "Quarantined L", "Dispatched L", "In-transit L", "Wastage L", "Transfer loss L"],
            rows.Select(x => new object?[] { x.BusinessDate, x.CentreCode, x.CentreName, x.ReceivedLitres,
                x.UsableLitres, x.QuarantinedLitres, x.DispatchedLitres, x.InTransitLitres, x.WastageLitres, x.TransferLossLitres }).ToList(),
            ["Stock is movement-ledger balance at the end of each tenant-local business date. Internal transfers are not counted as received milk or dispatch."]);
        var generatedAt = DateTimeOffset.UtcNow;
        var tenantName = await GetTenantNameAsync(tenantId, cancellationToken);
        var content = format switch
        {
            "csv" => CreateGridCsv(grid, tenantName, from, to, generatedAt),
            "xlsx" => CreateGridWorkbook(grid, tenantName, from, to, generatedAt),
            _ => CreateGridPdf(grid, tenantName, from, to, generatedAt)
        };
        AddAudit(tenantId, "Report", Guid.NewGuid(), "ChillingReportExported", RequireUserId(),
            $"Chilling operations; format={format}; rows={rows.Count}; from={from:yyyy-MM-dd}; to={to:yyyy-MM-dd}; centre={centreId}.");
        await Db.SaveChangesAsync(cancellationToken);
        return new ReportFile(content, ContentType(format), FileName("chilling-operations", format, generatedAt), rows.Count);
    }

    public async Task<ReportFile> ExportAsync(string report, DashboardFilter filter, string format,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        report = report?.Trim().ToLowerInvariant() ?? "";
        format = format?.Trim().ToLowerInvariant() ?? "";
        if (report is "collections" or "daily" or "pending-pricing" or "sync-exceptions")
            return await ExportCollectionsCoreAsync(filter, format, cancellationToken,
                report == "pending-pricing" ? "pending-pricing" : report == "sync-exceptions" ? "sync-exceptions" : "collections");
        var tenantId = RequireTenantId();
        await RequireExportPermissionAsync(cancellationToken);
        ValidateFormat(format);
        var range = await ResolveRangeAsync(tenantId, filter, cancellationToken);
        var grid = await CreateGridAsync(report, filter, format, cancellationToken);
        var maxRows = format == "pdf" ? MaxPdfRows : MaxTabularRows;
        if (grid.Rows.Count > maxRows)
            throw new OperationalOperationException($"This {format.ToUpperInvariant()} export is limited to {maxRows:N0} rows. Narrow the filters and retry.");
        var tenantName = await GetTenantNameAsync(tenantId, cancellationToken);
        var generatedAt = DateTimeOffset.UtcNow;
        var content = format switch
        {
            "csv" => CreateGridCsv(grid, tenantName, range.From, range.To, generatedAt),
            "xlsx" => CreateGridWorkbook(grid, tenantName, range.From, range.To, generatedAt),
            _ => CreateGridPdf(grid, tenantName, range.From, range.To, generatedAt)
        };
        AddAudit(tenantId, "Report", Guid.NewGuid(), "ReportExported", RequireUserId(),
            $"{grid.Title}; format={format}; rows={grid.Rows.Count}; from={range.From:yyyy-MM-dd}; to={range.To:yyyy-MM-dd}.");
        await Db.SaveChangesAsync(cancellationToken);
        return new ReportFile(content, ContentType(format), FileName(report, format, generatedAt), grid.Rows.Count);
    }

    private async Task<ReportFile> ExportCollectionsCoreAsync(
        DashboardFilter filter, string format, CancellationToken cancellationToken, string reportKind)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var tenantId = RequireTenantId();
        await RequireExportPermissionAsync(cancellationToken);
        format = format?.Trim().ToLowerInvariant() ?? "";
        ValidateFormat(format);

        var range = await ResolveRangeAsync(tenantId, filter, cancellationToken);
        var maximumRows = format == "pdf" ? MaxPdfRows : MaxTabularRows;
        var getPage = reportKind switch
        {
            _ => (Func<int, Task<DashboardPage<MilkCollectionReportRow>>>)(page =>
                reports.GetCollectionsForExportAsync(filter, page, 100, reportKind, cancellationToken))
        };
        var first = await getPage(1);
        if (first.TotalCount > maximumRows)
            throw new OperationalOperationException(format == "pdf"
                ? $"PDF export is limited to {MaxPdfRows:N0} rows. Narrow the date or other filters and retry."
                : $"This direct export is limited to {MaxTabularRows:N0} rows. Narrow the filters and retry; background exports are not configured yet.");
        var rows = new List<MilkCollectionReportRow>(Math.Min(first.TotalCount, maximumRows));
        rows.AddRange(first.Items);
        for (var page = 2; rows.Count < first.TotalCount; page++)
        {
            var next = await getPage(page);
            if (next.Items.Count == 0) break;
            rows.AddRange(next.Items);
        }
        if (rows.Count != first.TotalCount)
            throw new OperationalOperationException("The report changed while it was being exported. Refresh the preview and retry.");

        var tenantName = await GetTenantNameAsync(tenantId, cancellationToken);
        var generatedAt = DateTimeOffset.UtcNow;
        var reportTitle = ReportTitle(reportKind);
        var file = format switch
        {
            "csv" => CreateCsv(rows, tenantName, range.From, range.To, generatedAt, reportTitle),
            "xlsx" => CreateWorkbook(rows, tenantName, range.From, range.To, generatedAt, reportTitle),
            _ => CreatePdf(rows, tenantName, range.From, range.To, generatedAt, reportTitle)
        };
        var exportAuditId = Guid.NewGuid();
        AddAudit(tenantId, "Report", exportAuditId, "ReportExported", RequireUserId(),
            $"MilkCollections; format={format}; rows={rows.Count}; from={range.From:yyyy-MM-dd}; to={range.To:yyyy-MM-dd}.");
        await Db.SaveChangesAsync(cancellationToken);
        return file with { FileName = FileName(reportKind, format, generatedAt) };
    }

    private async Task<ReportGrid> CreateGridAsync(string report, DashboardFilter filter, string format,
        CancellationToken cancellationToken)
    {
        var maxRows = format == "pdf" ? MaxPdfRows : MaxTabularRows;
        switch (report)
        {
            case "farmers":
            {
                var rows = await ReadAllPagesAsync(page => reports.GetFarmersAsync(filter, page, 100, "quantity", true, cancellationToken), maxRows, cancellationToken);
                return new("Farmer-wise collection report",
                    ["Farmer code", "Farmer name", "Village", "Active", "Entries", "Collection days", "Litres", "Cow litres", "Buffalo litres", "Weighted Fat %", "Weighted SNF %", "Priced value INR", "Pending pricing"],
                    rows.Select(x => new object?[] { x.FarmerCode, x.FarmerName, x.Village, x.IsActive, x.CollectionCount,
                        x.UniqueCollectionDays, x.TotalMilkLitres, x.CowMilkLitres, x.BuffaloMilkLitres,
                        x.WeightedAverageFat, x.WeightedAverageSNF, x.PricedPurchaseValue, x.PendingPricingCount }).ToList());
            }
            case "collectors":
            {
                var rows = await ReadAllPagesAsync(page => dashboard.GetCollectorPerformanceAsync(filter, page, 100, cancellationToken), maxRows, cancellationToken);
                return new("Collector performance report",
                    ["Collector code", "Collector name", "Entries", "Farmers", "Litres", "Cow litres", "Buffalo litres", "Weighted Fat %", "Weighted SNF %", "Review count", "Sync conflicts", "Pending sync"],
                    rows.Select(x => new object?[] { x.CollectorCode, x.CollectorName, x.CollectionCount, x.UniqueFarmerCount,
                        x.TotalMilkLitres, x.CowMilkLitres, x.BuffaloMilkLitres, x.WeightedAverageFat, x.WeightedAverageSNF,
                        x.RequiresReviewCount, x.SyncConflictCount, x.PendingSyncCount }).ToList());
            }
            case "routes":
            {
                var rows = await ReadAllPagesAsync(page => dashboard.GetRoutePerformanceAsync(filter, page, 100, cancellationToken), maxRows, cancellationToken);
                return new("Route performance report",
                    ["Route", "Entries", "Farmers", "Litres", "Cow litres", "Buffalo litres", "Weighted Fat %", "Weighted SNF %", "Review count", "Sync conflicts", "Pending sync"],
                    rows.Select(x => new object?[] { x.RouteName, x.CollectionCount, x.UniqueFarmerCount, x.TotalMilkLitres,
                        x.CowMilkLitres, x.BuffaloMilkLitres, x.WeightedAverageFat, x.WeightedAverageSNF,
                        x.RequiresReviewCount, x.SyncConflictCount, x.PendingSyncCount }).ToList());
            }
            case "villages":
            {
                var rows = await ReadAllPagesAsync(page => reports.GetVillagesAsync(filter, page, 100, cancellationToken), maxRows, cancellationToken);
                return new("Village collection report (current farmer profile village)",
                    ["Village", "Entries", "Farmers", "Litres", "Cow litres", "Buffalo litres", "Weighted Fat %", "Weighted SNF %", "Priced value INR"],
                    rows.Select(x => new object?[] { x.Village, x.CollectionCount, x.UniqueFarmerCount, x.TotalMilkLitres,
                        x.CowMilkLitres, x.BuffaloMilkLitres, x.WeightedAverageFat, x.WeightedAverageSNF, x.PricedPurchaseValue }).ToList());
            }
            case "quality":
            {
                var summary = await dashboard.GetQualitySummaryAsync(filter, cancellationToken);
                var rows = summary.ByMilkType.Select(x => new object?[] { x.MilkType.ToString(), x.CollectionCount,
                    x.QuantityLitres, x.WeightedAverageFat, x.WeightedAverageSNF }).ToList();
                return new("Milk quality report",
                    ["Milk type", "Collection entries", "Original litres", "Collection-input weighted Fat %", "Collection-input weighted SNF %"], rows,
                    [$"Overall weighted Fat: {summary.WeightedAverageFat?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—"}%",
                     $"Overall weighted SNF: {summary.WeightedAverageSNF?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—"}%",
                     $"Quality samples: {summary.SampleCount}; immutable test attempts: {summary.TestAttemptCount}",
                     $"Tested collections: {summary.TestedCollectionCount}; tested milk quantity (counted once per collection): {summary.TestedMilkQuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)} L",
                     $"Positive adulteration assay results requiring a manual decision: {summary.PositiveAdulterationTestCount}",
                     $"Retest attempts: {summary.RetestAttemptCount}; retest requests: {summary.RetestRequestCount}; pending quality reviews: {summary.PendingQualityReviewCount}",
                     $"Quality acceptance rate: {summary.QualityAcceptanceRatePercent?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—"}% (accepted / (accepted + rejected); held quantity excluded)",
                     $"Latest decisions — accepted {summary.AcceptedQuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)} L; rejected {summary.RejectedQuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)} L; held {summary.HeldQuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)} L",
                     $"Accepted test-result weighted Fat: {summary.AcceptedTestWeightedFat?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—"}%; SNF: {summary.AcceptedTestWeightedSNF?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—"}%",
                     $"Adulteration assay outcomes: {string.Join(", ", (summary.AdulterationOutcomes ?? []).Where(x => x.AssayCount > 0).Select(x => $"{x.TestType} {x.Result} {x.AssayCount}"))}",
                     $"Records requiring review: {summary.RequiresReviewCount}"]);
            }
            case "quality-farmers":
            {
                var summary = await dashboard.GetQualitySummaryAsync(filter, cancellationToken);
                var rows = summary.ByFarmer ?? [];
                return new("Farmer quality history",
                    ["Farmer code", "Farmer", "Decided collections", "Accepted L", "Rejected L", "Held L", "Retest attempts"],
                    rows.Select(x => new object?[] { x.FarmerCode, x.FarmerName, x.DecidedCollectionCount,
                        x.AcceptedQuantityLitres, x.RejectedQuantityLitres, x.HeldQuantityLitres, x.RetestAttemptCount }).ToList());
            }
            case "quality-collectors":
            {
                var rows = await dashboard.GetQualityTrendAsync(filter, cancellationToken);
                return new("Collector quality trends",
                    ["Date", "Collector code", "Collector", "Collections", "Original L", "Samples", "Test attempts",
                        "Retest attempts", "Accepted L", "Rejected L", "Held L", "Accepted test weighted Fat %", "Accepted test weighted SNF %"],
                    rows.Select(x => new object?[] { x.Date, x.CollectorCode, x.CollectorName, x.CollectionCount,
                        x.QuantityLitres, x.SampleCount, x.TestAttemptCount, x.RetestAttemptCount,
                        x.AcceptedQuantityLitres, x.RejectedQuantityLitres, x.HeldQuantityLitres,
                        x.AcceptedTestWeightedFat, x.AcceptedTestWeightedSNF }).ToList());
            }
            case "payments":
            {
                var summary = await dashboard.GetPaymentSummaryAsync(filter, cancellationToken);
                var rows = summary.ByMethod.Select(x => new object?[] { x.PaymentMethod.ToString(), x.PaymentCount, x.NetRecordedAmount }).ToList();
                return new("Payment method report",
                    ["Method", "Recorded payments", "Net recorded INR"], rows,
                    [$"Net recorded payments: {summary.NetRecordedPayments.ToString("0.00", CultureInfo.InvariantCulture)} INR",
                     $"Current payable to farmers: {summary.CurrentPosition.PayableToFarmers.ToString("0.00", CultureInfo.InvariantCulture)} INR"]);
            }
            case "outstanding":
            {
                var rows = await ReadAllPagesAsync(page => reports.GetOutstandingAsync(filter, page, 100, "payable", true, cancellationToken), maxRows, cancellationToken);
                return new("Farmer outstanding balance report",
                    ["Farmer code", "Farmer name", "Active", "Ledger balance INR", "Payable INR"],
                    rows.Select(x => new object?[] { x.FarmerCode, x.FarmerName, x.IsActive, x.LedgerBalance, x.PayableAmount }).ToList(),
                    [$"Total payable shown: {rows.Sum(x => x.PayableAmount).ToString("0.00", CultureInfo.InvariantCulture)} INR"]);
            }
            case "settlements":
            {
                var rows = await ReadAllPagesAsync(page => reports.GetSettlementCyclesAsync(filter, page, 100, cancellationToken), maxRows, cancellationToken);
                return new("Settlement cycle report",
                    ["Farmer code", "Farmer name", "Cycle start", "Cycle end", "Status", "Gross milk earnings INR", "Approved addenda INR", "Net payable INR", "Net recorded payments INR", "Outstanding INR"],
                    rows.Select(x => new object?[] { x.FarmerCode, x.FarmerName, x.CycleStartDate, x.CycleEndDate, x.Status.ToString(),
                        x.GrossMilkEarnings, x.ApprovedAddenda, x.NetPayable, x.NetRecordedPayments, x.OutstandingAmount }).ToList(),
                    [$"Gross milk earnings shown: {rows.Sum(x => x.GrossMilkEarnings).ToString("0.00", CultureInfo.InvariantCulture)} INR",
                     $"Net payable shown: {rows.Sum(x => x.NetPayable).ToString("0.00", CultureInfo.InvariantCulture)} INR",
                     $"Net recorded payments shown: {rows.Sum(x => x.NetRecordedPayments).ToString("0.00", CultureInfo.InvariantCulture)} INR"]);
            }
            case "advance-outstanding":
            {
                var rows = await ReadAllPagesAsync(page => advances.GetOutstandingReportAsync(page, 100, cancellationToken), maxRows, cancellationToken);
                return new("Farmer advance outstanding principal report",
                    ["Advance number", "Farmer code", "Farmer name", "Type", "Status", "Requested INR", "Approved INR", "Disbursed INR", "Recovered INR", "Outstanding principal INR"],
                    rows.Select(x => new object?[] { x.AdvanceNumber, x.FarmerCode, x.FarmerName, x.AdvanceTypeCode,
                        x.Status.ToString(), x.RequestedAmount, x.ApprovedAmount, x.TotalDisbursed, x.TotalRecovered, x.OutstandingAmount }).ToList(),
                    [$"Outstanding principal total: {rows.Sum(x => x.OutstandingAmount).ToString("0.00", CultureInfo.InvariantCulture)} INR"]);
            }
            case "advance-recovery":
            {
                var rows = await ReadAllPagesAsync(page => advances.GetRecoveryReportAsync(filter.From, filter.To, page, 100, cancellationToken), maxRows, cancellationToken);
                return new("Farmer advance recovery transaction report",
                    ["Date", "Advance number", "Farmer code", "Farmer name", "Settlement ID", "Source", "Signed amount INR"],
                    rows.Select(x => new object?[] { x.RecoveryDate, x.AdvanceNumber, x.FarmerCode, x.FarmerName,
                        x.FarmerSettlementId, x.Source.ToString(), x.Amount }).ToList(),
                    [$"Net recovery activity: {rows.Sum(x => x.Amount).ToString("0.00", CultureInfo.InvariantCulture)} INR"]);
            }
            default:
                throw new OperationalOperationException("Choose one of the available report types for export.");
        }
    }

    private static async Task<IReadOnlyList<T>> ReadAllPagesAsync<T>(
        Func<int, Task<DashboardPage<T>>> getPage, int maximumRows, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var first = await getPage(1);
        if (first.TotalCount > maximumRows)
            throw new OperationalOperationException($"This export is limited to {maximumRows:N0} rows. Narrow the filters and retry.");
        var rows = new List<T>(first.TotalCount);
        rows.AddRange(first.Items);
        for (var page = 2; rows.Count < first.TotalCount; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = await getPage(page);
            if (next.Items.Count == 0) break;
            rows.AddRange(next.Items);
        }
        if (rows.Count != first.TotalCount)
            throw new OperationalOperationException("The report changed while it was being exported. Refresh the preview and retry.");
        return rows;
    }

    private async Task RequireExportPermissionAsync(CancellationToken cancellationToken)
    {
        if (!TenantContext.IsOwner && (!TenantContext.IsManager
            || !await permissions.HasAsync(TenantMilkCollectionPermission.ReportsExport, cancellationToken)))
            throw new UnauthorizedAccessException("The Owner must grant you Reports.Export permission.");
    }

    private async Task<string> GetTenantNameAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await Db.Tenants.AsNoTracking().Where(x => x.Id == tenantId).Select(x => x.DairyName)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new UnauthorizedAccessException("The current dairy workspace is unavailable.");

    private static void ValidateFormat(string format)
    {
        if (format is not ("csv" or "xlsx" or "pdf"))
            throw new OperationalOperationException("Choose CSV, Excel, or PDF for this export.");
    }

    private static string ContentType(string format) => format switch
    {
        "csv" => "text/csv; charset=utf-8",
        "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => "application/pdf"
    };

    private static string ReportTitle(string reportKind) => reportKind switch
    {
        "pending-pricing" => "Pending pricing report",
        "sync-exceptions" => "Offline synchronization exception report",
        _ => "Milk collection report"
    };

    private async Task<(DateOnly From, DateOnly To)> ResolveRangeAsync(
        Guid tenantId, DashboardFilter filter, CancellationToken cancellationToken)
    {
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new OperationalOperationException("Configure the dairy time zone before exporting reports.");
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The dairy time zone is not recognized by this server."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The dairy time zone is invalid."); }
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var to = filter.To ?? today;
        var from = filter.From ?? to.AddDays(-6);
        if (from > to) throw new OperationalOperationException("Report start date must be on or before its end date.");
        return (from, to);
    }

    private static ReportFile CreateCsv(IReadOnlyList<MilkCollectionReportRow> rows, string tenant,
        DateOnly from, DateOnly to, DateTimeOffset generatedAt, string reportTitle)
    {
        var output = new StringBuilder();
        output.AppendLine(CsvRow([reportTitle]));
        output.AppendLine(CsvRow(["Tenant", tenant]));
        output.AppendLine(CsvRow(["Date range", $"{from:yyyy-MM-dd} to {to:yyyy-MM-dd}"]));
        output.AppendLine(CsvRow(["Generated (UTC)", generatedAt.ToString("O", CultureInfo.InvariantCulture)]));
        output.AppendLine(CsvRow(["Total entries", rows.Count.ToString(CultureInfo.InvariantCulture)]));
        output.AppendLine(CsvRow(["Total litres", rows.Sum(x => x.QuantityLitres).ToString("0.000", CultureInfo.InvariantCulture)]));
        output.AppendLine(CsvRow(["Priced purchase value (INR)", rows.Where(x => x.PricingStatus == MilkPricingStatus.Priced)
            .Sum(x => x.TotalAmount ?? 0m).ToString("0.00", CultureInfo.InvariantCulture)]));
        output.AppendLine();
        output.AppendLine(CsvRow(Headers));
        foreach (var row in rows) output.AppendLine(CsvRow(Values(row)));
        var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(output.ToString())).ToArray();
        return new ReportFile(content, ContentType("csv"), FileName("collections", "csv", generatedAt), rows.Count);
    }

    private static ReportFile CreateWorkbook(IReadOnlyList<MilkCollectionReportRow> rows, string tenant,
        DateOnly from, DateOnly to, DateTimeOffset generatedAt, string reportTitle)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Milk collections");
        sheet.Cell(1, 1).Value = reportTitle;
        sheet.Cell(2, 1).Value = "Tenant"; sheet.Cell(2, 2).Value = SafeText(tenant);
        sheet.Cell(3, 1).Value = "Date range"; sheet.Cell(3, 2).Value = $"{from:yyyy-MM-dd} to {to:yyyy-MM-dd}";
        sheet.Cell(4, 1).Value = "Generated (UTC)"; sheet.Cell(4, 2).Value = generatedAt.ToString("O", CultureInfo.InvariantCulture);
        sheet.Cell(5, 1).Value = "Total entries"; sheet.Cell(5, 2).Value = rows.Count;
        sheet.Cell(6, 1).Value = "Total litres"; sheet.Cell(6, 2).Value = rows.Sum(x => x.QuantityLitres);
        sheet.Cell(7, 1).Value = "Priced purchase value (INR)";
        sheet.Cell(7, 2).Value = rows.Where(x => x.PricingStatus == MilkPricingStatus.Priced).Sum(x => x.TotalAmount ?? 0m);
        for (var column = 0; column < Headers.Length; column++) sheet.Cell(9, column + 1).Value = Headers[column];
        var header = sheet.Range(9, 1, 9, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#0D7049");
        header.Style.Font.FontColor = XLColor.White;
        for (var i = 0; i < rows.Count; i++)
        {
            var values = Values(rows[i]);
            for (var column = 0; column < values.Length; column++)
            {
                var cell = sheet.Cell(i + 10, column + 1);
                if (column is 6 or 7 or 8 or 9 or 10) cell.Value = values[column];
                else cell.Value = SafeText(values[column]);
            }
        }
        sheet.SheetView.FreezeRows(9);
        sheet.Columns().AdjustToContents(8, 42);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new ReportFile(stream.ToArray(), ContentType("xlsx"),
            FileName("collections", "xlsx", generatedAt), rows.Count);
    }

    private static ReportFile CreatePdf(IReadOnlyList<MilkCollectionReportRow> rows, string tenant,
        DateOnly from, DateOnly to, DateTimeOffset generatedAt, string reportTitle)
    {
        var lines = new List<string>
        {
            reportTitle.ToUpperInvariant(),
            $"Tenant: {tenant}",
            $"Date range: {from:dd MMM yyyy} to {to:dd MMM yyyy}",
            $"Generated UTC: {generatedAt:yyyy-MM-dd HH:mm}",
            $"Entries: {rows.Count}    Total litres: {rows.Sum(x => x.QuantityLitres):0.000}    Priced value INR: {rows.Where(x => x.PricingStatus == MilkPricingStatus.Priced).Sum(x => x.TotalAmount ?? 0m):0.00}",
            "Date       Farmer       Milk     Shift     Qty L     Fat    SNF    Amount INR"
        };
        lines.AddRange(rows.Select(x => $"{x.CollectionDate:yyyy-MM-dd}  {x.FarmerCode} {x.FarmerName}  {x.MilkType}  {x.ShiftType}  {x.QuantityLitres:0.000}  {x.FatPercentage:0.00}  {x.SNFPercentage:0.00}  {x.TotalAmount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "Pending"}"));
        var content = SimplePdf.Create(lines);
        return new ReportFile(content, ContentType("pdf"), FileName("collections", "pdf", generatedAt), rows.Count);
    }

    private static byte[] CreateGridCsv(ReportGrid grid, string tenant, DateOnly from, DateOnly to, DateTimeOffset generatedAt)
    {
        var output = new StringBuilder();
        output.AppendLine(CsvRow([grid.Title]));
        output.AppendLine(CsvRow(["Tenant", tenant]));
        output.AppendLine(CsvRow(["Date range", $"{from:yyyy-MM-dd} to {to:yyyy-MM-dd}"]));
        output.AppendLine(CsvRow(["Generated (UTC)", generatedAt.ToString("O", CultureInfo.InvariantCulture)]));
        output.AppendLine(CsvRow(["Total rows", grid.Rows.Count.ToString(CultureInfo.InvariantCulture)]));
        foreach (var summary in grid.SummaryLines) output.AppendLine(CsvRow([summary]));
        output.AppendLine();
        output.AppendLine(CsvRow(grid.Headers));
        foreach (var row in grid.Rows)
            output.AppendLine(CsvRow(row.Select((value, index) => FormatGridValue(value, grid.Headers[index]))));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(output.ToString())).ToArray();
    }

    private static byte[] CreateGridWorkbook(ReportGrid grid, string tenant, DateOnly from, DateOnly to, DateTimeOffset generatedAt)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Report");
        sheet.Cell(1, 1).Value = SafeText(grid.Title);
        sheet.Cell(2, 1).Value = "Tenant"; sheet.Cell(2, 2).Value = SafeText(tenant);
        sheet.Cell(3, 1).Value = "Date range"; sheet.Cell(3, 2).Value = $"{from:yyyy-MM-dd} to {to:yyyy-MM-dd}";
        sheet.Cell(4, 1).Value = "Generated (UTC)"; sheet.Cell(4, 2).Value = generatedAt.ToString("O", CultureInfo.InvariantCulture);
        sheet.Cell(5, 1).Value = "Total rows"; sheet.Cell(5, 2).Value = grid.Rows.Count;
        var row = 6;
        foreach (var summary in grid.SummaryLines) sheet.Cell(row++, 1).Value = SafeText(summary);
        var headerRow = row + 1;
        for (var column = 0; column < grid.Headers.Length; column++) sheet.Cell(headerRow, column + 1).Value = grid.Headers[column];
        var header = sheet.Range(headerRow, 1, headerRow, grid.Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#0D7049");
        header.Style.Font.FontColor = XLColor.White;
        for (var i = 0; i < grid.Rows.Count; i++)
        for (var column = 0; column < grid.Headers.Length; column++)
        {
            var cell = sheet.Cell(headerRow + i + 1, column + 1);
            switch (grid.Rows[i][column])
            {
                case null: cell.Clear(XLClearOptions.Contents); break;
                case decimal value: cell.Value = value; break;
                case int value: cell.Value = value; break;
                case long value: cell.Value = value; break;
                case bool value: cell.Value = value; break;
                case DateOnly value: cell.Value = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); break;
                default: cell.Value = SafeText(FormatGridValue(grid.Rows[i][column], grid.Headers[column])); break;
            }
        }
        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns().AdjustToContents(8, 44);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static byte[] CreateGridPdf(ReportGrid grid, string tenant, DateOnly from, DateOnly to, DateTimeOffset generatedAt)
    {
        var lines = new List<string>
        {
            grid.Title.ToUpperInvariant(), $"Tenant: {tenant}",
            $"Date range: {from:dd MMM yyyy} to {to:dd MMM yyyy}",
            $"Generated UTC: {generatedAt:yyyy-MM-dd HH:mm}", $"Rows: {grid.Rows.Count}"
        };
        lines.AddRange(grid.SummaryLines);
        lines.Add(string.Join(" | ", grid.Headers));
        lines.AddRange(grid.Rows.Select(row => string.Join(" | ", row.Select((value, index) =>
            FormatGridValue(value, grid.Headers[index])))));
        return SimplePdf.Create(lines);
    }

    private static string FormatGridValue(object? value, string header) => value switch
    {
        null => "",
        string text => SafeText(text),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset timestamp => timestamp.ToString("O", CultureInfo.InvariantCulture),
        decimal amount => amount.ToString(header.Contains("litre", StringComparison.OrdinalIgnoreCase)
            ? "0.000" : "0.00", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? "",
        _ => SafeText(value.ToString())
    };

    private static readonly string[] Headers =
    ["Date", "Shift", "Milk type", "Farmer code", "Farmer name", "Village", "Quantity litres", "Fat %", "SNF %", "Rate per litre", "Total amount", "Pricing status", "Collection status", "Sync status", "Collector code", "Collector name", "Route code", "Route name"];

    private static string[] Values(MilkCollectionReportRow x) =>
    [x.CollectionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), x.ShiftType.ToString(), x.MilkType.ToString(),
     x.FarmerCode, x.FarmerName, x.Village, x.QuantityLitres.ToString("0.000", CultureInfo.InvariantCulture),
     x.FatPercentage.ToString("0.00", CultureInfo.InvariantCulture), x.SNFPercentage.ToString("0.00", CultureInfo.InvariantCulture),
     x.RatePerLitre?.ToString("0.00", CultureInfo.InvariantCulture) ?? "", x.TotalAmount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "",
     x.PricingStatus.ToString(), x.CollectionStatus.ToString(), x.SyncStatus.ToString(), x.CollectorCode ?? "",
     x.CollectorName ?? "", x.RouteCode ?? "", x.RouteName ?? ""];

    private static string CsvRow(IEnumerable<string> cells) => string.Join(',', cells.Select(value => $"\"{SafeText(value).Replace("\"", "\"\"", StringComparison.Ordinal)}\""));

    private static string SafeText(string? value)
    {
        var text = value ?? "";
        var first = text.TrimStart(' ', '\t', '\r', '\n', '\uFEFF');
        if (first.StartsWith('=') || first.StartsWith('+') || first.StartsWith('-') || first.StartsWith('@'))
            return "'" + text;
        return text;
    }

    private static string FileName(string report, string extension, DateTimeOffset generatedAt)
    {
        var safeReport = new string(report.ToLowerInvariant().Select(ch => char.IsAsciiLetterOrDigit(ch) ? ch : '-').ToArray())
            .Trim('-');
        return $"{safeReport}-{generatedAt:yyyyMMdd-HHmmss}.{extension}";
    }

    private sealed record ReportGrid(string Title, string[] Headers, List<object?[]> Rows,
        IReadOnlyList<string>? AdditionalSummary = null)
    {
        public IReadOnlyList<string> SummaryLines => AdditionalSummary ?? [];
    }

    private sealed class SimplePdf
    {
        public static byte[] Create(IReadOnlyList<string> lines)
        {
            const int linesPerPage = 49;
            var pages = lines.Chunk(linesPerPage).ToArray();
            if (pages.Length == 0) pages = [[]];
            var font = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>";
            var rebuilt = new List<string> { "", "<< /Type /Catalog /Pages 2 0 R >>", "", font };
            var pageIds = new List<int>();
            foreach (var pageLines in pages)
            {
                var pageId = rebuilt.Count;
                var contentId = pageId + 1;
                pageIds.Add(pageId);
                rebuilt.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentId} 0 R >>");
                var drawing = new StringBuilder("BT /F1 8 Tf 28 570 Td 10 TL\n");
                foreach (var line in pageLines)
                    drawing.Append('(').Append(PdfEscape(line)).Append(") Tj T*\n");
                drawing.Append("ET\n");
                rebuilt.Add($"<< /Length {Encoding.ASCII.GetByteCount(drawing.ToString())} >>\nstream\n{drawing}endstream");
            }
            rebuilt[2] = $"<< /Type /Pages /Kids [{string.Join(' ', pageIds.Select(id => $"{id} 0 R"))}] /Count {pageIds.Count} >>";
            var pdf = new StringBuilder("%PDF-1.4\n");
            var offsets = new List<int> { 0 };
            for (var i = 1; i < rebuilt.Count; i++)
            {
                offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
                pdf.Append(i).Append(" 0 obj\n").Append(rebuilt[i]).Append("\nendobj\n");
            }
            var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append("xref\n0 ").Append(rebuilt.Count).Append("\n0000000000 65535 f \n");
            foreach (var offset in offsets.Skip(1)) pdf.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
            pdf.Append("trailer\n<< /Size ").Append(rebuilt.Count).Append(" /Root 1 0 R >>\nstartxref\n")
                .Append(xrefOffset).Append("\n%%EOF");
            return Encoding.ASCII.GetBytes(pdf.ToString());
        }

        private static string PdfEscape(string? text) => new string((text ?? "").Select(c => c is >= ' ' and <= '~' ? c : '?').ToArray())
            .Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);
    }
}
