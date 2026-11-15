using System.Globalization;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DairyManagement.Data.Operations;

public sealed class FarmerPortalSlipStorage : IFarmerPortalSlipStorage
{
    private readonly string _root;
    private readonly IDataProtector _protector;
    private readonly ISaasUsageMeter _meter;
    public FarmerPortalSlipStorage(IConfiguration configuration, IDataProtectionProvider protectionProvider, ISaasUsageMeter meter)
    {
        _root = Path.GetFullPath(configuration["FarmerPortal:SlipStoragePath"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DairyManagement", "farmer-slips"));
        Directory.CreateDirectory(_root);
        _protector = protectionProvider.CreateProtector("DairyManagement.FarmerPortal.SettlementSlip.v1");
        _meter = meter;
    }

    public async Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken ct)
    {
        var key = $"{tenantId:N}/{artifactId:N}.bin";
        var encrypted = _protector.Protect(content);
        await SaasMeteredArtifactWriter.StoreAsync(_root, key, "FARMER_PORTAL", tenantId, encrypted, _meter, ct);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(key)) return null;
        string path;
        try { path = SaasMeteredArtifactWriter.Resolve(_root, key); }
        catch (InvalidOperationException) { return null; }
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
        var encrypted = await File.ReadAllBytesAsync(path, ct);
        try { return _protector.Unprotect(encrypted); }
        catch (CryptographicException) { return null; }
    }
}

public sealed class FarmerPortalSlipRenderer : IFarmerPortalSlipRenderer
{
    static FarmerPortalSlipRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var assembly = typeof(FarmerPortalSlipRenderer).Assembly;
        FontManager.RegisterFontFromEmbeddedResource(assembly, "DairyManagement.Data.Resources.Fonts.NotoSansDevanagari.ttf");
        FontManager.RegisterFontFromEmbeddedResource(assembly, "DairyManagement.Data.Resources.Fonts.NotoSansGujarati.ttf");
    }

    public byte[] Render(FarmerSettlementDetails settlement, string dairyName, string farmerCode,
        decimal confirmedPaid, decimal pendingBank, decimal outstanding, DateTimeOffset generatedAtUtc, string culture)
    {
        var labels = Labels.For(culture);
        var cultureInfo = CultureInfo.GetCultureInfo(culture);
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontFamily("Lato", "Noto Sans Devanagari", "Noto Sans Gujarati").FontSize(10));
            page.Header().Column(column =>
            {
                column.Item().Text(dairyName).FontSize(20).Bold().FontColor(Colors.Green.Darken2);
                column.Item().Text(labels.SettlementSlip).FontSize(13).SemiBold();
                column.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
            });
            page.Content().PaddingVertical(14).Column(column =>
            {
                column.Spacing(8);
                column.Item().Text($"{labels.Farmer}: {settlement.FarmerName} ({farmerCode})");
                column.Item().Text($"{labels.Period}: {settlement.CycleStartDate.ToString("d", cultureInfo)} – {settlement.CycleEndDate.ToString("d", cultureInfo)}");
                column.Item().Text($"{labels.Status}: {labels.StatusText(settlement.Status.ToString())}");
                column.Item().Text($"{labels.Generated}: {generatedAtUtc.ToLocalTime().ToString("g", cultureInfo)}");
                column.Item().PaddingTop(8).Text(labels.CollectionSummary).FontSize(12).Bold();
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns => { columns.RelativeColumn(1.1f); columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(1); });
                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(labels.Date).SemiBold();
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(labels.Milk).SemiBold();
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(labels.Litres).SemiBold();
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(labels.Amount).SemiBold();
                    });
                    foreach (var line in settlement.Lines)
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.CollectionDate.ToString("d", cultureInfo));
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.MilkType.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.QuantityLitres.ToString("N2", cultureInfo));
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(FormatMoney(line.Amount, cultureInfo));
                    }
                });
                column.Item().PaddingTop(8).Text(labels.PaymentSummary).FontSize(12).Bold();
                SummaryRow(column, labels.GrossMilk, FormatMoney(settlement.TotalMilkAmount, cultureInfo));
                SummaryRow(column, labels.AdvanceDeduction, FormatMoney(settlement.AdvanceRecoveryAmount, cultureInfo));
                SummaryRow(column, labels.FeedCreditDeduction, FormatMoney(settlement.FarmerCreditRecoveryAmount, cultureInfo));
                SummaryRow(column, labels.Adjustments, FormatMoney(settlement.ApprovedAddendumAmount, cultureInfo));
                SummaryRow(column, labels.NetPayable, FormatMoney(settlement.PayableAmount, cultureInfo), true);
                SummaryRow(column, labels.ConfirmedPaid, FormatMoney(confirmedPaid, cultureInfo));
                SummaryRow(column, labels.PendingBank, FormatMoney(pendingBank, cultureInfo));
                SummaryRow(column, labels.Outstanding, FormatMoney(outstanding, cultureInfo), true);
                column.Item().PaddingTop(12).Text(labels.Disclaimer).FontSize(8).FontColor(Colors.Grey.Darken1);
            });
            page.Footer().AlignCenter().Text(labels.GeneratedFromSystem).FontSize(8).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf();
    }

    private static string FormatMoney(decimal value, CultureInfo culture) => $"INR {value.ToString("N2", culture)}";
    private static void SummaryRow(ColumnDescriptor column, string label, string value, bool bold = false)
    {
        column.Item().Row(row =>
        {
            var labelText = row.RelativeItem().Text(label);
            var valueText = row.ConstantItem(150).AlignRight().Text(value);
            if (bold) { labelText.SemiBold(); valueText.SemiBold(); }
        });
    }

    private sealed record SlipLabels(string SettlementSlip, string Farmer, string Period, string Status, string Generated,
        string CollectionSummary, string Date, string Milk, string Litres, string Amount, string PaymentSummary,
        string GrossMilk, string AdvanceDeduction, string FeedCreditDeduction, string Adjustments, string NetPayable,
        string ConfirmedPaid, string PendingBank, string Outstanding, string Disclaimer, string GeneratedFromSystem)
    {
        public string StatusText(string status) => status switch
        {
            "Finalized" => _statusFinalized,
            "Reversed" => _statusReversed,
            _ => status
        };
        private string _statusFinalized => Labels.StatusFinalized;
        private string _statusReversed => Labels.StatusReversed;
    }

    private static class Labels
    {
        public static string StatusFinalized = "Finalized";
        public static string StatusReversed = "Reversed";
        public static SlipLabels For(string culture) => culture switch
        {
            "hi-IN" => Hindi,
            "gu-IN" => Gujarati,
            _ => English
        };
        private static readonly SlipLabels English = new("Settlement payment slip", "Farmer", "Settlement period", "Status", "Generated",
            "Collection summary", "Date", "Milk", "Litres", "Amount", "Payment summary", "Gross milk amount", "Advance deduction",
            "Feed and medicine deduction", "Approved adjustments", "Net payable", "Confirmed paid", "Pending bank payment", "Outstanding",
            "This slip reflects the finalized settlement snapshot.", "Generated by DairyFlow");
        private static readonly SlipLabels Hindi = new("भुगतान पर्ची", "किसान", "निपटान अवधि", "स्थिति", "बनाया गया",
            "दूध संग्रह सारांश", "तारीख", "दूध", "लीटर", "राशि", "भुगतान सारांश", "कुल दूध राशि", "अग्रिम कटौती",
            "चारा और दवा कटौती", "स्वीकृत समायोजन", "कुल देय", "पुष्ट भुगतान", "बैंक भुगतान लंबित", "बकाया",
            "यह पर्ची अंतिम निपटान रिकॉर्ड पर आधारित है।", "DairyFlow द्वारा बनाया गया");
        private static readonly SlipLabels Gujarati = new("ચુકવણી પત્રક", "ખેડૂત", "પતાવટ સમયગાળો", "સ્થિતિ", "બનાવ્યું",
            "દૂધ સંગ્રહ સારાંશ", "તારીખ", "દૂધ", "લિટર", "રકમ", "ચુકવણી સારાંશ", "કુલ દૂધ રકમ", "એડવાન્સ કપાત",
            "ચારો અને દવા કપાત", "મંજૂર સમાયોજન", "ચૂકવવાપાત્ર", "પુષ્ટિ થયેલ ચુકવણી", "બેંક ચુકવણી બાકી", "બાકી",
            "આ પત્રક અંતિમ પતાવટના રેકોર્ડ પર આધારિત છે.", "DairyFlow દ્વારા બનાવ્યું");
    }
}
