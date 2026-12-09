using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Grammar;

internal static class GrammarRules
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static GrammarTopicDetailDto MapDetail(GrammarTopic t)
    {
        var rules = DeserializeOrEmpty<GrammarRuleItemDto>(t.RulesJson);
        var mistakes = DeserializeOrEmpty<GrammarCommonMistakeDto>(t.CommonMistakesJson);
        var examples = t.Examples
            .OrderBy(e => e.Position)
            .Select(e => new GrammarExampleDto(e.Id, e.TargetText, e.TranslationUk, e.TranslationEn, e.NoteUk, e.NoteEn))
            .ToArray();

        return new GrammarTopicDetailDto(
            t.Id,
            t.TargetLanguage.Value,
            t.Slug,
            t.TitleUk,
            t.TitleEn,
            t.Category,
            t.LevelCode,
            t.SummaryUk,
            t.SummaryEn,
            t.ExplanationUk,
            t.ExplanationEn,
            t.Formula,
            rules,
            mistakes,
            examples,
            t.ExerciseLinks.Count,
            t.Status);
    }

    internal static IReadOnlyList<T> DeserializeOrEmpty<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
