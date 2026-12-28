using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary;

internal static class VocabularyLanguage
{
    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
