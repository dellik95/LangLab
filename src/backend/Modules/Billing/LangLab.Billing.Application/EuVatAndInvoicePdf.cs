using System.Globalization;
using System.Text;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;

namespace LangLab.Billing.Application;

public static class EuVatCalculator
{
    private static readonly Dictionary<string, decimal> StandardRates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AT"] = 20m, ["BE"] = 21m, ["BG"] = 20m, ["HR"] = 25m, ["CY"] = 19m,
        ["CZ"] = 21m, ["DK"] = 25m, ["EE"] = 22m, ["FI"] = 25.5m, ["FR"] = 20m,
        ["DE"] = 19m, ["GR"] = 24m, ["HU"] = 27m, ["IE"] = 23m, ["IT"] = 22m,
        ["LV"] = 21m, ["LT"] = 21m, ["LU"] = 17m, ["MT"] = 18m, ["NL"] = 21m,
        ["PL"] = 23m, ["PT"] = 23m, ["RO"] = 19m, ["SK"] = 23m, ["SI"] = 22m,
        ["ES"] = 21m, ["SE"] = 25m, ["UA"] = 20m, ["GB"] = 20m
    };

    public static VatBreakdownDto CalculateFromGrossCents(
        int grossPriceCents,
        string? countryCode,
        string? vatNumber)
    {
        var cc = string.IsNullOrWhiteSpace(countryCode) ? "UA" : countryCode.Trim().ToUpperInvariant();
        var cleanVat = string.IsNullOrWhiteSpace(vatNumber) ? null : vatNumber.Trim().ToUpperInvariant();

        // EU B2B reverse charge when customer supplies a valid EU VAT number outside supplier country (IE)
        var reverseCharge = cleanVat is not null
            && cleanVat.Length >= 8
            && StandardRates.ContainsKey(cc)
            && !string.Equals(cc, "IE", StringComparison.OrdinalIgnoreCase);

        if (reverseCharge)
        {
            return new VatBreakdownDto(cc, 0m, grossPriceCents, 0, grossPriceCents, ReverseChargeApplied: true);
        }

        var rate = StandardRates.TryGetValue(cc, out var r) ? r : 0m;
        if (rate <= 0m)
        {
            return new VatBreakdownDto(cc, 0m, grossPriceCents, 0, grossPriceCents, ReverseChargeApplied: false);
        }

        var subtotal = (int)Math.Round(grossPriceCents / (1m + (rate / 100m)), 0, MidpointRounding.AwayFromZero);
        var vatAmount = grossPriceCents - subtotal;
        return new VatBreakdownDto(cc, rate, subtotal, vatAmount, grossPriceCents, ReverseChargeApplied: false);
    }
}

public static class InvoicePdfGenerator
{
    public static byte[] Generate(Invoice invoice)
    {
        var isCreditNote = invoice.Kind == InvoiceKind.CreditNote;
        var title = isCreditNote ? "CREDIT NOTE / REFUND" : "TAX INVOICE (EU VAT)";
        var invDate = invoice.IssuedAtUtc.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var subtotal = FormatEur(invoice.SubtotalCents);
        var vat = FormatEur(invoice.VatAmountCents);
        var total = FormatEur(invoice.TotalCents);

        var lines = new[]
        {
            $"LANGLAB EDUCATION OÜ  |  {title}",
            "------------------------------------------------------------------------",
            $"Document Number : {invoice.InvoiceNumber}",
            $"Issued Date UTC : {invDate}",
            $"Status          : {invoice.Status}",
            $"Supplier VAT ID : EU372099114 (LangLab EU Digital Services)",
            "------------------------------------------------------------------------",
            $"Customer Name   : {SanitizePdfText(invoice.CustomerName)}",
            $"Customer Email  : {SanitizePdfText(invoice.CustomerEmail)}",
            $"Customer Country: {invoice.CountryCode}",
            $"Customer VAT ID : {SanitizePdfText(invoice.CustomerVatNumber ?? "N/A (Consumer B2C)")}",
            "------------------------------------------------------------------------",
            $"Plan            : LangLab {invoice.PlanCode.ToUpperInvariant()} Subscription",
            $"Subtotal (Net)  : {subtotal}",
            $"EU VAT ({invoice.VatRatePercent.ToString("0.#", CultureInfo.InvariantCulture)}%)   : {vat}",
            $"TOTAL ({invoice.Currency})     : {total}",
            "------------------------------------------------------------------------",
            isCreditNote
                ? "This Credit Note reverses the referenced tax invoice upon refund."
                : "EU Consumer Rights Directive Art. 16(m): Digital access waiver recorded.",
            "Retained for 10 years under EU VAT invoicing regulations."
        };

        var streamBuilder = new StringBuilder();
        streamBuilder.AppendLine("BT");
        streamBuilder.AppendLine("/F1 11 Tf");
        streamBuilder.AppendLine("50 760 Td");
        streamBuilder.AppendLine("16 TL");
        foreach (var line in lines)
        {
            streamBuilder.Append('(').Append(EscapePdfString(line)).AppendLine(") Tj T*");
        }
        streamBuilder.AppendLine("ET");

        var contentBytes = Encoding.ASCII.GetBytes(streamBuilder.ToString());

        using var ms = new MemoryStream();
        using var writer = new StreamWriter(ms, Encoding.ASCII, leaveOpen: true);

        var offsets = new List<long>();
        void WriteObj(string body)
        {
            writer.Flush();
            offsets.Add(ms.Position);
            writer.Write(body);
        }

        writer.Write("%PDF-1.4\n");
        WriteObj("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        WriteObj("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
        WriteObj("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>\nendobj\n");
        WriteObj("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n");
        WriteObj($"5 0 obj\n<< /Length {contentBytes.Length} >>\nstream\n");
        writer.Flush();
        ms.Write(contentBytes, 0, contentBytes.Length);
        writer.Write("\nendstream\nendobj\n");

        writer.Flush();
        var xrefPos = ms.Position;
        writer.Write($"xref\n0 {offsets.Count + 1}\n");
        writer.Write("0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            writer.Write($"{offset:D10} 00000 n \n");
        }

        writer.Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        writer.Flush();
        return ms.ToArray();
    }

    private static string FormatEur(int cents) =>
        $"EUR {(cents / 100m).ToString("0.00", CultureInfo.InvariantCulture)}";

    private static string SanitizePdfText(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            sb.Append(ch >= 32 && ch <= 126 ? ch : '?');
        }
        return sb.ToString();
    }

    private static string EscapePdfString(string value) =>
        SanitizePdfText(value).Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
}
