using System.Globalization;
using System.Text;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.Controllers;

/// <summary>Creates a private, self-contained PDF without a third-party runtime or a public file URL.</summary>
internal static class FarmerSettlementPdfDocument
{
    public static byte[] GenerateAdvanceStatement(FarmerAdvanceDetails advance)
    {
        var rows = new List<(DateOnly Date, string Text)>();
        rows.AddRange(advance.Disbursements.Select(x => (x.DisbursementDate,
            $"{x.DisbursementDate:dd MMM yyyy}  |  Disbursement  |  {x.PaymentMethod}  |  {x.Amount.ToString("0.00", CultureInfo.InvariantCulture)}  |  {x.TransactionReference ?? "—"}")));
        rows.AddRange(advance.Recoveries.Select(x => (x.RecoveryDate,
            $"{x.RecoveryDate:dd MMM yyyy}  |  {x.Source}  |  {x.PaymentMethod?.ToString() ?? "—"}  |  {(x.Source == FarmerAdvanceRecoverySource.Reversal ? "-" : "")}{x.Amount.ToString("0.00", CultureInfo.InvariantCulture)}  |  {x.TransactionReference ?? x.Remarks ?? "—"}")));
        rows = rows.OrderBy(x => x.Date).ThenBy(x => x.Text, StringComparer.Ordinal).ToList();
        const int firstPageRows = 23;
        const int otherPageRows = 35;
        var pageRows = new List<IReadOnlyList<string>>();
        var offset = 0;
        var limit = firstPageRows;
        do
        {
            pageRows.Add(rows.Skip(offset).Take(limit).Select(x => x.Text).ToArray());
            offset += limit;
            limit = otherPageRows;
        } while (offset < rows.Count);
        var pages = pageRows.Select((items, index) =>
        {
            var content = new StringBuilder();
            content.AppendLine("q 0.05 0.38 0.36 rg 0 785 595 57 re f Q");
            Text(content, 40, 815, 18, "DAIRYFLOW  |  ADVANCE STATEMENT", true, "1 1 1");
            Text(content, 40, 794, 9, $"Farmer: {advance.FarmerName} ({advance.FarmerCode})", false, "0.88 0.96 0.95");
            Text(content, 40, 752, 14, $"Advance {advance.AdvanceNumber}", true);
            Text(content, 40, 730, 9, $"Status: {advance.Status}   Type: {advance.AdvanceTypeCode}   Request date: {advance.RequestDate:dd MMM yyyy}");
            if (index == 0)
            {
                content.AppendLine("q 0.94 0.97 0.97 rg 36 621 523 77 re f Q");
                Text(content, 48, 677, 7, "REQUESTED", true, "0.22 0.34 0.34");
                Text(content, 48, 657, 10, advance.RequestedAmount.ToString("0.00", CultureInfo.InvariantCulture), true);
                Text(content, 170, 677, 7, "APPROVED", true, "0.22 0.34 0.34");
                Text(content, 170, 657, 10, advance.ApprovedAmount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—", true);
                Text(content, 285, 677, 7, "DISBURSED", true, "0.22 0.34 0.34");
                Text(content, 285, 657, 10, advance.TotalDisbursed.ToString("0.00", CultureInfo.InvariantCulture), true);
                Text(content, 395, 677, 7, "RECOVERED NET", true, "0.22 0.34 0.34");
                Text(content, 395, 657, 10, advance.TotalRecovered.ToString("0.00", CultureInfo.InvariantCulture), true);
                Text(content, 48, 635, 8, $"Outstanding principal: {advance.OutstandingAmount.ToString("0.00", CultureInfo.InvariantCulture)}  |  Purpose: {advance.Purpose}");
            }
            else Text(content, 40, 750, 11, "Financial activity (continued)", true);
            var headerY = index == 0 ? 596 : 710;
            content.AppendLine($"q 0.05 0.38 0.36 rg 36 {headerY - 6} 523 20 re f Q");
            Text(content, 43, headerY, 8, "Date  |  Transaction  |  Method  |  Amount INR  |  Reference / note", true, "1 1 1");
            var y = headerY - 20;
            foreach (var row in items) { Text(content, 43, y, 7, row); y -= 17; }
            if (items.Count == 0) Text(content, 43, y, 8, "No disbursements or recovery transactions have been posted.");
            content.AppendLine("0.82 0.87 0.87 RG 36 48 m 559 48 l S");
            Text(content, 40, 31, 7, "Private financial statement · no interest or penalty is applied.");
            return content.ToString();
        }).ToArray();
        return BuildPdf(pages);
    }

    public static byte[] GenerateAddendum(FarmerSettlementDetails settlement, FarmerSettlementAddendumDetails addendum)
    {
        var content = new StringBuilder();
        content.AppendLine("q 0.05 0.38 0.36 rg 0 785 595 57 re f Q");
        Text(content, 40, 815, 18, "DAIRYFLOW  |  APPROVED SETTLEMENT ADDENDUM", true, "1 1 1");
        Text(content, 40, 794, 9, Clean(settlement.TenantName), false, "0.88 0.96 0.95");
        Text(content, 40, 748, 15, "Late collection payable addendum", true);
        Text(content, 40, 722, 10, $"Farmer: {settlement.FarmerName}  ({settlement.FarmerCode})");
        Text(content, 40, 702, 9, $"Original settlement cycle: {settlement.CycleStartDate:dd MMM yyyy} - {settlement.CycleEndDate:dd MMM yyyy}");
        Text(content, 40, 682, 8, $"Settlement reference: {settlement.Id}");
        Text(content, 40, 665, 8, $"Addendum reference: {addendum.Id}");
        content.AppendLine("q 0.94 0.97 0.97 rg 36 530 523 105 re f Q");
        Text(content, 50, 611, 8, "LATE COLLECTION", true, "0.22 0.34 0.34");
        Text(content, 50, 589, 10, $"{addendum.CollectionDate:dd MMM yyyy}  |  {addendum.MilkType}  |  {addendum.QuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)} L");
        Text(content, 50, 568, 9, $"Fat {addendum.FatPercentage.ToString("0.00", CultureInfo.InvariantCulture)}%  |  SNF {addendum.SNFPercentage.ToString("0.00", CultureInfo.InvariantCulture)}%  |  Rate {addendum.RatePerLitre.ToString("0.00", CultureInfo.InvariantCulture)} / L");
        Text(content, 50, 543, 13, $"Approved payable amount: {addendum.Amount.ToString("0.00", CultureInfo.InvariantCulture)}", true);
        Text(content, 40, 493, 8, "Reason", true, "0.22 0.34 0.34");
        Text(content, 40, 476, 10, addendum.Reason);
        Text(content, 40, 442, 8, $"Approved by: {addendum.ReviewedBy ?? "Owner"}  |  {addendum.ReviewedAtUtc?.ToString("dd MMM yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture) ?? ""}");
        Text(content, 40, 407, 8, "This is a separate approved payable. It does not modify the finalized settlement or its original PDF.");
        content.AppendLine("0.82 0.87 0.87 RG 36 48 m 559 48 l S");
        Text(content, 40, 31, 7, "Private financial addendum. Payment records do not confirm external bank transfer completion.");
        return BuildPdf([content.ToString()]);
    }

    public static byte[] Generate(FarmerSettlementDetails settlement)
    {
        const int firstPageRows = 21;
        const int otherPageRows = 34;
        var chunks = new List<IReadOnlyList<FarmerSettlementLineDetails>>();
        var offset = 0;
        var limit = firstPageRows;
        do
        {
            chunks.Add(settlement.Lines.Skip(offset).Take(limit).ToArray());
            offset += limit;
            limit = otherPageRows;
        } while (offset < settlement.Lines.Count);

        return BuildPdf(chunks.Select((chunk, index) => BuildPage(settlement, chunk, index + 1, chunks.Count, index == 0)).ToArray());
    }

    private static byte[] BuildPdf(IReadOnlyList<string> pageContent)
    {
        var objects = new List<byte[]>();
        objects.Add(Ascii("")); // object numbers start at one
        objects.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        var pageIds = Enumerable.Range(0, pageContent.Count).Select(i => 4 + 2 * i).ToArray();
        objects.Add(Ascii($"<< /Type /Pages /Count {pageIds.Length} /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        for (var index = 0; index < pageContent.Count; index++)
        {
            var pageId = 4 + index * 2;
            var contentId = pageId + 1;
            var content = Ascii(pageContent[index]);
            objects.Add(Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentId} 0 R >>"));
            using var stream = new MemoryStream();
            stream.Write(Ascii($"<< /Length {content.Length} >>\nstream\n"));
            stream.Write(content);
            stream.Write(Ascii("\nendstream"));
            objects.Add(stream.ToArray());
        }

        using var pdf = new MemoryStream();
        pdf.Write(Ascii("%PDF-1.4\n% DairyFlow settlement\n"));
        var offsets = new List<long> { 0 };
        for (var i = 1; i < objects.Count; i++)
        {
            offsets.Add(pdf.Position);
            pdf.Write(Ascii($"{i} 0 obj\n"));
            pdf.Write(objects[i]);
            pdf.Write(Ascii("\nendobj\n"));
        }
        var xrefOffset = pdf.Position;
        pdf.Write(Ascii($"xref\n0 {objects.Count}\n0000000000 65535 f \n"));
        for (var i = 1; i < offsets.Count; i++) pdf.Write(Ascii($"{offsets[i]:D10} 00000 n \n"));
        pdf.Write(Ascii($"trailer\n<< /Size {objects.Count} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF"));
        return pdf.ToArray();
    }

    private static string BuildPage(FarmerSettlementDetails settlement,
        IReadOnlyList<FarmerSettlementLineDetails> lines, int pageNumber, int pageCount, bool firstPage)
    {
        var s = new StringBuilder();
        s.AppendLine("q 0.05 0.38 0.36 rg 0 785 595 57 re f Q");
        Text(s, 40, 815, 19, "DAIRYFLOW  |  FARMER SETTLEMENT", true, "1 1 1");
        Text(s, 40, 794, 9, Clean(settlement.TenantName), false, "0.88 0.96 0.95");
        if (firstPage)
        {
            Text(s, 40, 755, 15, "Settlement statement", true);
            Text(s, 40, 731, 10, $"Farmer: {settlement.FarmerName}  ({settlement.FarmerCode})");
            Text(s, 40, 713, 9, $"Cycle: {settlement.CycleStartDate:dd MMM yyyy} - {settlement.CycleEndDate:dd MMM yyyy}    Status: {settlement.Status}");
            Text(s, 40, 695, 9, $"Settlement reference: {settlement.Id}");
            s.AppendLine("q 0.94 0.97 0.97 rg 36 585 523 92 re f Q");
            Text(s, 45, 658, 7, "MILK EARNINGS", true, "0.22 0.34 0.34");
            Text(s, 45, 638, 10, settlement.TotalMilkAmount.ToString("0.00", CultureInfo.InvariantCulture), true);
            Text(s, 148, 658, 7, "ADDENDA", true, "0.22 0.34 0.34");
            Text(s, 148, 638, 10, settlement.ApprovedAddendumAmount.ToString("0.00", CultureInfo.InvariantCulture), true);
            Text(s, 246, 658, 7, "ADVANCE", true, "0.22 0.34 0.34");
            Text(s, 246, 638, 10, $"-{settlement.AdvanceRecoveryAmount.ToString("0.00", CultureInfo.InvariantCulture)}", true);
            Text(s, 345, 658, 7, "FEED / MEDICINE CREDIT", true, "0.22 0.34 0.34");
            Text(s, 345, 638, 10, $"-{settlement.FarmerCreditRecoveryAmount.ToString("0.00", CultureInfo.InvariantCulture)}", true);
            Text(s, 475, 658, 7, "NET PAYABLE", true, "0.22 0.34 0.34");
            Text(s, 475, 638, 10, settlement.PayableAmount.ToString("0.00", CultureInfo.InvariantCulture), true);
            Text(s, 45, 605, 8, "Feed/medicine recovery uses oldest unpaid invoices. A/R litres show quality-accepted / rejected milk.");
            Text(s, 40, 566, 8, "Settlement lines", true, "0.22 0.34 0.34");
        }
        else Text(s, 40, 755, 12, $"Settlement lines (continued) - {settlement.FarmerCode}", true);

        var headerY = firstPage ? 545 : 718;
        s.AppendLine($"q 0.05 0.38 0.36 rg 36 {headerY - 6} 523 20 re f Q");
        var colX = new[] { 42, 115, 160, 203, 247, 291, 335, 390, 455, 510 };
        var headers = new[] { "Date", "Shift", "Milk", "A/R L", "Fat", "SNF", "Rate", "Amount" };
        for (var i = 0; i < headers.Length; i++) Text(s, colX[i], headerY, 8, headers[i], true, "1 1 1");
        var y = headerY - 19;
        foreach (var line in lines)
        {
            if ((headerY - 19 - y) % 2 == 0) s.AppendLine($"q 0.96 0.98 0.98 rg 36 {y - 5} 523 18 re f Q");
            Text(s, colX[0], y, 7, line.CollectionDate.ToString("dd MMM", CultureInfo.InvariantCulture));
            Text(s, colX[1], y, 7, line.ShiftType.ToString());
            Text(s, colX[2], y, 7, line.MilkType.ToString());
            var quantityText = line.RejectedQuantityLitres > 0
                ? $"{line.QuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)}/{line.RejectedQuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)}"
                : line.QuantityLitres.ToString("0.000", CultureInfo.InvariantCulture);
            Text(s, colX[3], y, 7, quantityText);
            Text(s, colX[4], y, 7, line.FatPercentage.ToString("0.00", CultureInfo.InvariantCulture));
            Text(s, colX[5], y, 7, line.SNFPercentage.ToString("0.00", CultureInfo.InvariantCulture));
            Text(s, colX[6], y, 7, line.RatePerLitre.ToString("0.00", CultureInfo.InvariantCulture));
            Text(s, colX[7], y, 7, line.Amount.ToString("0.00", CultureInfo.InvariantCulture));
            y -= 18;
        }
        if (lines.Count == 0) Text(s, 42, y, 9, "No priced milk collections were included in this settlement.");
        s.AppendLine("0.82 0.87 0.87 RG 36 48 m 559 48 l S");
        Text(s, 40, 31, 7, "Private settlement statement. Payment records do not confirm external bank transfer completion.");
        Text(s, 500, 31, 7, $"Page {pageNumber} of {pageCount}");
        return s.ToString();
    }

    private static void Text(StringBuilder output, int x, int y, int size, string value, bool bold = false, string? color = null)
    {
        if (color is not null) output.AppendLine($"{color} rg");
        output.AppendLine($"BT /F1 {size} Tf 1 0 0 1 {x} {y} Tm ({PdfString(value)}) Tj ET");
    }

    private static string PdfString(string value) => Clean(value).Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    private static string Clean(string? value) => new((value ?? "").Select(ch => ch is >= ' ' and <= '~' ? ch : '?').ToArray());
    private static byte[] Ascii(string value) => Encoding.ASCII.GetBytes(value);
}
