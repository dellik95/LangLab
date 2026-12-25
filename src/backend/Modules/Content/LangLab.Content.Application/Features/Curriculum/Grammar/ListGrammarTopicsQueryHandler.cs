using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.Grammar.GrammarRules;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class ListGrammarTopicsQueryHandler(IGrammarRepository grammarRepository)
{
    public async Task<IReadOnlyList<GrammarTopicSummaryDto>> HandleAsync(
        string? targetLanguage,
        string? levelCode,
        string? category,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var topics = await grammarRepository.ListPublishedAsync(lang, levelCode, category, search, cancellationToken);
        return topics.Select(MapSummary).ToArray();
    }

    private static GrammarTopicSummaryDto MapSummary(GrammarTopic t) =>
        new(
            t.Id,
            t.TargetLanguage.Value,
            t.Slug,
            t.TitleUk,
            t.TitleEn,
            t.Category,
            t.LevelCode,
            t.SummaryUk,
            t.SummaryEn,
            t.Formula,
            t.Examples.Count,
            t.ExerciseLinks.Count,
            t.Status);
}
