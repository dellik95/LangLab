using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

internal static class SmartMistakesRules
{
    internal static string NormalizeLanguage(string? code) =>
        string.IsNullOrWhiteSpace(code) ? SpanishLanguageSeed.Code : code.Trim().ToLowerInvariant();
}
