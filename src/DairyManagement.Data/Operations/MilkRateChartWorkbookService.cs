using System.Globalization;
using ClosedXML.Excel;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Data.Operations;

public sealed class MilkRateChartWorkbookService(IRateChartService charts) : IMilkRateChartWorkbookService
{
    private static readonly string[] Headers =
    [
        "ChartCode", "ChartName", "MilkType", "PricingMethod", "EffectiveFromUtc", "EffectiveToUtc",
        "SortOrder", "FatValue", "FatFrom", "FatTo", "FatUpperInclusive", "SNFFrom", "SNFTo",
        "SNFUpperInclusive", "RatePerLitre"
    ];

    public Task<SaveMilkRateChartRequest> ImportAsync(Stream workbook, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var book = new XLWorkbook(workbook);
        var sheet = book.Worksheets.FirstOrDefault() ?? throw new InvalidDataException("The workbook has no worksheet.");
        var used = sheet.RangeUsed() ?? throw new InvalidDataException("The worksheet is empty.");
        var lastRow = used.RangeAddress.LastAddress.RowNumber;
        if (lastRow < 2 || lastRow > 10002)
            throw new InvalidDataException("The workbook must contain between 1 and 10,000 rate rows.");
        for (var column = 0; column < Headers.Length; column++)
            if (!string.Equals(sheet.Cell(1, column + 1).GetString().Trim(), Headers[column], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Column {column + 1} must be named {Headers[column]}.");

        var chartCode = Text(sheet.Cell(2, 1));
        var chartName = Text(sheet.Cell(2, 2));
        if (!Enum.TryParse<MilkType>(Text(sheet.Cell(2, 3)), true, out var milkType)
            || !Enum.TryParse<MilkPricingMethod>(Text(sheet.Cell(2, 4)), true, out var method))
            throw new InvalidDataException("MilkType and PricingMethod must use their names (Cow/Buffalo; FixedRate/FatBased/FatSnfMatrix).");
        var effectiveFrom = Timestamp(sheet.Cell(2, 5), required: true)!.Value;
        var effectiveTo = Timestamp(sheet.Cell(2, 6), required: false);

        var details = new List<MilkRateChartDetailRequest>();
        for (var row = 2; row <= lastRow; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Enumerable.Range(1, Headers.Length).All(column => sheet.Cell(row, column).IsEmpty())) continue;
            details.Add(new MilkRateChartDetailRequest(
                Integer(sheet.Cell(row, 7), row - 2),
                NullableDecimal(sheet.Cell(row, 8)), NullableDecimal(sheet.Cell(row, 9)), NullableDecimal(sheet.Cell(row, 10)),
                Boolean(sheet.Cell(row, 11)), NullableDecimal(sheet.Cell(row, 12)), NullableDecimal(sheet.Cell(row, 13)),
                Boolean(sheet.Cell(row, 14)), RequiredDecimal(sheet.Cell(row, 15), "RatePerLitre")));
        }
        return Task.FromResult(new SaveMilkRateChartRequest(chartCode, chartName, milkType, method,
            effectiveFrom, effectiveTo, details));
    }

    public async Task<byte[]> ExportAsync(Guid chartId, CancellationToken cancellationToken)
    {
        var chart = await charts.GetAsync(chartId, cancellationToken)
            ?? throw new InvalidDataException("Rate chart not found.");
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Rate Chart");
        for (var column = 0; column < Headers.Length; column++) sheet.Cell(1, column + 1).Value = Headers[column];
        var ordered = chart.Details.OrderBy(x => x.SortOrder).ToList();
        for (var index = 0; index < ordered.Count; index++)
        {
            var row = index + 2;
            var detail = ordered[index];
            sheet.Cell(row, 1).Value = chart.ChartCode;
            sheet.Cell(row, 2).Value = chart.ChartName;
            sheet.Cell(row, 3).Value = chart.MilkType.ToString();
            sheet.Cell(row, 4).Value = chart.PricingMethod.ToString();
            sheet.Cell(row, 5).Value = chart.EffectiveFromUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
            sheet.Cell(row, 6).Value = chart.EffectiveToUtc?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) ?? "";
            sheet.Cell(row, 7).Value = detail.SortOrder;
            SetOptional(sheet.Cell(row, 8), detail.FatValue);
            SetOptional(sheet.Cell(row, 9), detail.FatFrom);
            SetOptional(sheet.Cell(row, 10), detail.FatTo);
            sheet.Cell(row, 11).Value = detail.FatUpperInclusive;
            SetOptional(sheet.Cell(row, 12), detail.SNFFrom);
            SetOptional(sheet.Cell(row, 13), detail.SNFTo);
            sheet.Cell(row, 14).Value = detail.SNFUpperInclusive;
            sheet.Cell(row, 15).Value = detail.RatePerLitre;
        }
        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightBlue;
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
        await using var output = new MemoryStream();
        book.SaveAs(output);
        return output.ToArray();
    }

    private static string Text(IXLCell cell)
    {
        RejectFormula(cell);
        return cell.GetString().Trim();
    }

    private static decimal RequiredDecimal(IXLCell cell, string column)
    {
        RejectFormula(cell);
        if (!cell.TryGetValue<decimal>(out var value))
            throw new InvalidDataException($"Enter a numeric value in {column}.");
        return value;
    }

    private static decimal? NullableDecimal(IXLCell cell) => cell.IsEmpty() ? null : RequiredDecimal(cell, cell.Address.ToString() ?? "cell");

    private static int Integer(IXLCell cell, int fallback)
    {
        if (cell.IsEmpty()) return fallback;
        RejectFormula(cell);
        if (!cell.TryGetValue<int>(out var value)) throw new InvalidDataException($"Enter a whole number in {cell.Address}.");
        return value;
    }

    private static bool Boolean(IXLCell cell)
    {
        if (cell.IsEmpty()) return false;
        RejectFormula(cell);
        if (cell.TryGetValue<bool>(out var value)) return value;
        var text = cell.GetString().Trim();
        if (bool.TryParse(text, out value)) return value;
        throw new InvalidDataException($"Enter TRUE or FALSE in {cell.Address}.");
    }

    private static DateTimeOffset? Timestamp(IXLCell cell, bool required)
    {
        if (cell.IsEmpty())
        {
            if (required) throw new InvalidDataException("EffectiveFromUtc is required.");
            return null;
        }
        RejectFormula(cell);
        var text = cell.GetString().Trim();
        if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            return parsed;
        if (cell.TryGetValue<DateTime>(out var dateTime))
            return new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc));
        throw new InvalidDataException($"Enter an ISO 8601 UTC timestamp in {cell.Address}, for example 2026-11-11T06:00:00Z.");
    }

    private static void RejectFormula(IXLCell cell)
    {
        if (cell.HasFormula) throw new InvalidDataException($"Formula cells are not accepted: {cell.Address}.");
    }

    private static void SetOptional(IXLCell cell, decimal? value)
    {
        if (value.HasValue) cell.Value = value.Value;
    }
}
