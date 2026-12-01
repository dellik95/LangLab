using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Normalization;

public partial class DefaultTextNormalizer : ITextNormalizer
{
    public virtual string LanguageCode => "*";

    public virtual string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var nfc = input.Normalize(NormalizationForm.FormC);
        var unifiedQuotes = UnifyTypography(nfc);
        var collapsed = WhitespaceRegex().Replace(unifiedQuotes.Trim(), " ");
        return collapsed.ToLower(CultureInfo.InvariantCulture);
    }

    public virtual TextComparisonResult Compare(string submitted, string expected, AccentPolicy policy)
    {
        var normSubmitted = Normalize(submitted);
        var normExpected = Normalize(expected);

        if (normSubmitted.Length == 0 || normExpected.Length == 0)
        {
            return new TextComparisonResult(false, false);
        }

        if (string.Equals(normSubmitted, normExpected, StringComparison.Ordinal))
        {
            return new TextComparisonResult(true, false);
        }

        if (policy == AccentPolicy.Lenient)
        {
            var strippedSubmitted = StripDiacritics(normSubmitted);
            var strippedExpected = StripDiacritics(normExpected);
            if (string.Equals(strippedSubmitted, strippedExpected, StringComparison.Ordinal))
            {
                return new TextComparisonResult(true, AccentWarning: true);
            }
        }

        return new TextComparisonResult(false, false);
    }

    protected static string UnifyTypography(string text) =>
        text
            .Replace('\u2018', '\'')
            .Replace('\u2019', '\'')
            .Replace('\u2032', '\'')
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Replace('\u00AB', '"')
            .Replace('\u00BB', '"')
            .Replace('\u2013', '-')
            .Replace('\u2014', '-');

    protected static string StripDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")]
    protected static partial Regex WhitespaceRegex();
}
