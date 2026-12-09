using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Normalization;

public sealed record TextComparisonResult(bool IsMatch, bool AccentWarning);

public interface ITextNormalizer
{
    string LanguageCode { get; }
    string Normalize(string input);
    TextComparisonResult Compare(string submitted, string expected, AccentPolicy policy);
}
