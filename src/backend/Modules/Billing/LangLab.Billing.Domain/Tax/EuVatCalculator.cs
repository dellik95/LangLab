namespace LangLab.Billing.Domain.Tax;

public sealed record VatBreakdown(
    string CountryCode,
    decimal VatRatePercent,
    int SubtotalCents,
    int VatAmountCents,
    int TotalCents,
    bool ReverseChargeApplied);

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

    public static VatBreakdown CalculateFromGrossCents(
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
            return new VatBreakdown(cc, 0m, grossPriceCents, 0, grossPriceCents, ReverseChargeApplied: true);
        }

        var rate = StandardRates.TryGetValue(cc, out var r) ? r : 0m;
        if (rate <= 0m)
        {
            return new VatBreakdown(cc, 0m, grossPriceCents, 0, grossPriceCents, ReverseChargeApplied: false);
        }

        var subtotal = (int)Math.Round(grossPriceCents / (1m + (rate / 100m)), 0, MidpointRounding.AwayFromZero);
        var vatAmount = grossPriceCents - subtotal;
        return new VatBreakdown(cc, rate, subtotal, vatAmount, grossPriceCents, ReverseChargeApplied: false);
    }
}
