using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Farmers;

public sealed class FarmerWorkbookException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>Tenant-scoped Excel import/export for the farmer directory.</summary>
public sealed class FarmerWorkbookService(
    ApplicationDbContext db,
    ITenantContext tenantContext,
    IFarmerManagementService farmers)
    : TenantOperationsServiceBase(db, tenantContext), IFarmerWorkbookService
{
    private const int MaximumDataRows = 2_000;
    private const int MaximumUploadBytes = 10_000_000;
    private const int MaximumExportRows = 50_000;
    private const int MaximumReportedErrors = 200;

    private static readonly string[] ImportHeaders =
    [
        "FullName", "FatherName", "MobileNumber", "AlternateMobileNumber", "Address",
        "Village", "District", "State", "Pincode", "RegistrationDate", "Remarks"
    ];

    private static readonly string[] ExportHeaders =
    [
        "FarmerCode", "FullName", "FatherName", "MobileNumber", "AlternateMobileNumber", "Address",
        "Village", "District", "State", "Pincode", "RegistrationDate", "IsActive", "Remarks", "CreatedAtUtc"
    ];

    public async Task<FarmerImportSummary> ImportAsync(Stream workbook, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if (!workbook.CanRead) throw new FarmerWorkbookException("The selected workbook cannot be read.");
        if (workbook.CanSeek && workbook.Length > MaximumUploadBytes)
            throw new FarmerWorkbookException("The Excel workbook must be smaller than 10 MB.");

        using var book = OpenWorkbook(workbook);
        var sheet = book.Worksheets.FirstOrDefault()
            ?? throw new FarmerWorkbookException("The workbook does not contain a worksheet.");
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        if (lastRow < 1) throw new FarmerWorkbookException("The worksheet is empty.");
        ValidateHeaders(sheet);
        var dataRows = Math.Max(0, lastRow - 1);
        if (dataRows > MaximumDataRows)
            throw new FarmerWorkbookException($"The import supports up to {MaximumDataRows:N0} data rows per workbook.");

        var imported = 0;
        var duplicates = 0;
        var failed = 0;
        var skipped = 0;
        var reportedErrors = new List<FarmerImportRowError>();
        var hasMoreErrors = false;

        void RecordError(int rowNumber, string message)
        {
            if (reportedErrors.Count < MaximumReportedErrors)
                reportedErrors.Add(new FarmerImportRowError(rowNumber, message));
            else
                hasMoreErrors = true;
        }

        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = sheet.Row(rowNumber);
            if (Enumerable.Range(1, ImportHeaders.Length).All(column => row.Cell(column).IsEmpty()))
            {
                skipped++;
                continue;
            }

            try
            {
                var request = ParseRow(row);
                var validationResults = new List<ValidationResult>();
                if (!Validator.TryValidateObject(request, new ValidationContext(request), validationResults, validateAllProperties: true))
                    throw new FarmerWorkbookException(string.Join(" ", validationResults.Select(result => result.ErrorMessage)));
                ValidateRequiredFields(request);

                await farmers.CreateAsync(request, cancellationToken);
                imported++;
            }
            catch (FarmerOperationException exception) when (exception.IsConflict)
            {
                duplicates++;
                RecordError(rowNumber, exception.Message);
            }
            catch (FarmerOperationException exception)
            {
                failed++;
                RecordError(rowNumber, exception.Message);
            }
            catch (FarmerWorkbookException exception)
            {
                failed++;
                RecordError(rowNumber, exception.Message);
            }
        }

        var batchId = Guid.NewGuid();
        AddAudit(tenantId, "FarmerImportBatch", batchId, "Imported",
            actor, JsonSerializer.Serialize(new { imported, duplicates, failed, skipped, dataRows }));
        await Db.SaveChangesAsync(cancellationToken);

        return new FarmerImportSummary(imported, duplicates, failed, skipped, dataRows,
            reportedErrors, hasMoreErrors);
    }

    public async Task<byte[]> ExportAsync(string? search, string? village, bool? isActive,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        if ((search?.Length ?? 0) > 100 || (village?.Length ?? 0) > 120)
            throw new FarmerWorkbookException("Search must be 100 characters or fewer and village must be 120 characters or fewer.");
        var query = Db.Farmers.AsNoTracking().Where(farmer => farmer.TenantId == tenantId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var normalizedMobile = IndianMobileNumber.TryNormalize(term, out var normalized) ? normalized : null;
            query = query.Where(farmer => farmer.FarmerCode.Contains(term)
                || farmer.FullName.Contains(term)
                || farmer.MobileNumber.Contains(term)
                || (normalizedMobile != null && farmer.MobileNumber.Contains(normalizedMobile)));
        }
        if (!string.IsNullOrWhiteSpace(village))
        {
            var villageName = village.Trim();
            query = query.Where(farmer => farmer.Village == villageName);
        }
        if (isActive.HasValue) query = query.Where(farmer => farmer.IsActive == isActive.Value);

        var rows = await query.OrderBy(farmer => farmer.FarmerCode)
            .Take(MaximumExportRows + 1).ToListAsync(cancellationToken);
        if (rows.Count > MaximumExportRows)
            throw new FarmerWorkbookException($"This Excel export is limited to {MaximumExportRows:N0} farmers. Apply a search, village, or status filter and retry.");

        var bytes = BuildWorkbook(rows);
        AddAudit(tenantId, "FarmerDirectory", Guid.NewGuid(), "Exported",
            actor, JsonSerializer.Serialize(new { count = rows.Count, search, village, isActive }));
        await Db.SaveChangesAsync(cancellationToken);
        return bytes;
    }

    public byte[] CreateTemplate() => BuildTemplate();

    private static XLWorkbook OpenWorkbook(Stream workbook)
    {
        try
        {
            if (workbook.CanSeek) workbook.Position = 0;
            return new XLWorkbook(workbook);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new FarmerWorkbookException("The selected file is not a valid Excel workbook.", exception);
        }
    }

    private static void ValidateHeaders(IXLWorksheet sheet)
    {
        for (var column = 0; column < ImportHeaders.Length; column++)
        {
            var cell = sheet.Cell(1, column + 1);
            if (cell.HasFormula || !string.Equals(cell.GetString().Trim(), ImportHeaders[column], StringComparison.OrdinalIgnoreCase))
                throw new FarmerWorkbookException($"Column {column + 1} must be named {ImportHeaders[column]}. Download the template to see the required format.");
        }
        if (!sheet.Cell(1, ImportHeaders.Length + 1).IsEmpty())
            throw new FarmerWorkbookException($"The import worksheet must contain exactly {ImportHeaders.Length} columns.");
    }

    private static CreateFarmerRequest ParseRow(IXLRow row)
    {
        for (var column = 1; column <= ImportHeaders.Length; column++)
            if (row.Cell(column).HasFormula)
                throw new FarmerWorkbookException($"Formula cells are not accepted ({row.Cell(column).Address}).");

        return new CreateFarmerRequest(
            Text(row.Cell(1)), OptionalText(row.Cell(2)), Text(row.Cell(3)), OptionalText(row.Cell(4)),
            OptionalText(row.Cell(5)), Text(row.Cell(6)), Text(row.Cell(7)), Text(row.Cell(8)),
            Text(row.Cell(9)), ReadDate(row.Cell(10)), OptionalText(row.Cell(11)));
    }

    private static string Text(IXLCell cell) => cell.GetFormattedString().Trim();
    private static string? OptionalText(IXLCell cell) => string.IsNullOrWhiteSpace(cell.GetFormattedString()) ? null : cell.GetFormattedString().Trim();

    private static void ValidateRequiredFields(CreateFarmerRequest request)
    {
        if (request.FullName.Length is < 2 or > 160) throw new FarmerWorkbookException("FullName must contain 2 to 160 characters.");
        if (request.MobileNumber.Length is < 1 or > 20) throw new FarmerWorkbookException("MobileNumber is required and must be 20 characters or fewer.");
        if (string.IsNullOrWhiteSpace(request.Village) || request.Village.Length > 120) throw new FarmerWorkbookException("Village is required and must be 120 characters or fewer.");
        if (string.IsNullOrWhiteSpace(request.District) || request.District.Length > 120) throw new FarmerWorkbookException("District is required and must be 120 characters or fewer.");
        if (string.IsNullOrWhiteSpace(request.State) || request.State.Length > 100) throw new FarmerWorkbookException("State is required and must be 100 characters or fewer.");
        if (request.Pincode.Length != 6 || request.Pincode.Any(character => character is < '0' or > '9'))
            throw new FarmerWorkbookException("Pincode must contain exactly 6 digits.");
        if (request.FatherName?.Length > 160 || request.AlternateMobileNumber?.Length > 20
            || request.Address?.Length > 500 || request.Remarks?.Length > 1000)
            throw new FarmerWorkbookException("One or more optional fields exceed their allowed length.");
    }

    private static DateOnly ReadDate(IXLCell cell)
    {
        if (cell.IsEmpty()) throw new FarmerWorkbookException("RegistrationDate is required.");
        if (cell.TryGetValue<DateTime>(out var excelDate)) return DateOnly.FromDateTime(excelDate);
        var value = cell.GetString().Trim();
        string[] formats = ["yyyy-MM-dd", "dd/MM/yyyy", "dd-MM-yyyy", "d/M/yyyy", "d-M-yyyy"];
        if (DateOnly.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed;
        throw new FarmerWorkbookException("RegistrationDate must be an Excel date or use yyyy-MM-dd format.");
    }

    private static byte[] BuildTemplate()
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Farmers");
        for (var index = 0; index < ImportHeaders.Length; index++)
            sheet.Cell(1, index + 1).Value = ImportHeaders[index];
        FormatHeader(sheet, ImportHeaders.Length);
        sheet.Column(10).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, 2, ImportHeaders.Length).SetAutoFilter();
        sheet.Columns(1, ImportHeaders.Length).AdjustToContents();
        return Save(book);
    }

    private static byte[] BuildWorkbook(IReadOnlyList<Farmer> farmers)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Farmers");
        for (var column = 0; column < ExportHeaders.Length; column++) sheet.Cell(1, column + 1).Value = ExportHeaders[column];
        for (var index = 0; index < farmers.Count; index++)
        {
            var farmer = farmers[index];
            var row = index + 2;
            var values = new string?[]
            {
                farmer.FarmerCode, farmer.FullName, farmer.FatherName, farmer.MobileNumber, farmer.AlternateMobileNumber,
                farmer.Address, farmer.Village, farmer.District, farmer.State, farmer.Pincode,
                farmer.RegistrationDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                farmer.IsActive ? "Yes" : "No", farmer.Remarks, farmer.CreatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
            };
            for (var column = 0; column < values.Length; column++)
                sheet.Cell(row, column + 1).Value = values[column] ?? string.Empty;
        }
        FormatHeader(sheet, ExportHeaders.Length);
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, Math.Max(1, farmers.Count + 1), ExportHeaders.Length).SetAutoFilter();
        sheet.Columns(1, ExportHeaders.Length).AdjustToContents();
        return Save(book);
    }

    private static void FormatHeader(IXLWorksheet sheet, int columnCount)
    {
        var header = sheet.Range(1, 1, 1, columnCount);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightBlue;
    }

    private static byte[] Save(XLWorkbook book)
    {
        using var output = new MemoryStream();
        book.SaveAs(output);
        return output.ToArray();
    }
}
