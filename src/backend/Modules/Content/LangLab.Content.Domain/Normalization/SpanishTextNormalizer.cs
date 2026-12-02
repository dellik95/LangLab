using System.Globalization;
using System.Text;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Normalization;

/// <summary>
/// Spanish-aware text normalizer (#112 [ML03]):
/// - Unicode NFC, typographic quotes/apostrophes, whitespace collapsing, es-ES case folding
/// - Optional inverted punctuation (¿, ¡) and trailing sentence punctuation tolerance
/// - Strict vs Lenient vowel accents (á/é/í/ó/ú/ü -> AccentWarning=true in Lenient)
/// - CRITICAL: ñ is a distinct letter and NEVER matches n even in Lenient mode!
/// </summary>
public sealed class SpanishTextNormalizer : DefaultTextNormalizer
{
    private static readonly CultureInfo SpanishCulture = CultureInfo.GetCultureInfo("es-ES");

    public override string LanguageCode => SpanishLanguageSeed.Code;

    public override string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var nfc = input.Normalize(NormalizationForm.FormC);
        var unified = UnifyTypography(nfc);
        var collapsed = WhitespaceRegex().Replace(unified.Trim(), " ");
        return collapsed.ToLower(SpanishCulture);
    }

    public override TextComparisonResult Compare(string submitted, string expected, AccentPolicy policy)
    {
        var normSubmitted = Normalize(submitted);
        var normExpected = Normalize(expected);

        if (normSubmitted.Length == 0 || normExpected.Length == 0)
        {
            return new TextComparisonResult(false, false);
        }

        // Exact normalized match
        if (string.Equals(normSubmitted, normExpected, StringComparison.Ordinal))
        {
            return new TextComparisonResult(true, false);
        }

        // Compare ignoring optional inverted Spanish punctuation (¿, ¡) & outer terminal marks
        var cleanSubmitted = StripOptionalSpanishPunctuation(normSubmitted);
        var cleanExpected = StripOptionalSpanishPunctuation(normExpected);

        if (string.Equals(cleanSubmitted, cleanExpected, StringComparison.Ordinal))
        {
            return new TextComparisonResult(true, false);
        }

        if (policy == AccentPolicy.Lenient)
        {
            var vowelSoftSubmitted = SoftenSpanishVowelAccentsPreservingEnye(cleanSubmitted);
            var vowelSoftExpected = SoftenSpanishVowelAccentsPreservingEnye(cleanExpected);

            if (string.Equals(vowelSoftSubmitted, vowelSoftExpected, StringComparison.Ordinal))
            {
                return new TextComparisonResult(true, AccentWarning: true);
            }
        }

        return new TextComparisonResult(false, false);
    }

    private static string StripOptionalSpanishPunctuation(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch is '¿' or '¡')
            {
                continue;
            }

            sb.Append(ch);
        }

        var trimmed = sb.ToString().Trim().TrimEnd('.', '!', '?').Trim();
        return WhitespaceRegex().Replace(trimmed, " ");
    }

    private static string SoftenSpanishVowelAccentsPreservingEnye(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            sb.Append(ch switch
            {
                'á' => 'a',
                'é' => 'e',
                'í' => 'i',
                'ó' => 'o',
                'ú' or 'ü' => 'u',
                _ => ch // ñ stays ñ!
            });
        }

        return sb.ToString();
    }
}
