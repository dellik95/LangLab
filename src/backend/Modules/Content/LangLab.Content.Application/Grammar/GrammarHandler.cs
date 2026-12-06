using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Grammar;

public sealed record GrammarExampleDto(
    Guid Id,
    string TargetText,
    string TranslationUk,
    string TranslationEn,
    string? NoteUk,
    string? NoteEn);

public sealed record GrammarRuleItemDto(
    string LabelUk,
    string LabelEn,
    string ValueUk,
    string ValueEn,
    string? Example);

public sealed record GrammarCommonMistakeDto(
    string Wrong,
    string Right,
    string NoteUk,
    string NoteEn);

public sealed record GrammarTopicSummaryDto(
    Guid Id,
    string TargetLanguage,
    string Slug,
    string TitleUk,
    string TitleEn,
    string Category,
    string LevelCode,
    string SummaryUk,
    string SummaryEn,
    string? Formula,
    int ExampleCount,
    int ExerciseCount,
    PublicationStatus Status);

public sealed record GrammarTopicDetailDto(
    Guid Id,
    string TargetLanguage,
    string Slug,
    string TitleUk,
    string TitleEn,
    string Category,
    string LevelCode,
    string SummaryUk,
    string SummaryEn,
    string ExplanationUk,
    string ExplanationEn,
    string? Formula,
    IReadOnlyList<GrammarRuleItemDto> Rules,
    IReadOnlyList<GrammarCommonMistakeDto> CommonMistakes,
    IReadOnlyList<GrammarExampleDto> Examples,
    int LinkedExerciseCount,
    PublicationStatus Status);

public sealed record UpsertGrammarExampleRequest(
    string TargetText,
    string TranslationUk,
    string TranslationEn,
    string? NoteUk = null,
    string? NoteEn = null);

public sealed record CreateGrammarTopicRequest(
    string TargetLanguage,
    string Slug,
    string TitleUk,
    string TitleEn,
    string Category,
    string LevelCode,
    string SummaryUk,
    string SummaryEn,
    string ExplanationUk,
    string ExplanationEn,
    string? Formula = null,
    string? RulesJson = null,
    string? CommonMistakesJson = null,
    int Position = 1,
    PublicationStatus Status = PublicationStatus.Published,
    IReadOnlyList<UpsertGrammarExampleRequest>? Examples = null);

public sealed record UpdateGrammarTopicRequest(
    string TitleUk,
    string TitleEn,
    string Category,
    string LevelCode,
    string SummaryUk,
    string SummaryEn,
    string ExplanationUk,
    string ExplanationEn,
    string? Formula = null,
    string? RulesJson = null,
    string? CommonMistakesJson = null,
    int Position = 1,
    PublicationStatus Status = PublicationStatus.Published,
    IReadOnlyList<UpsertGrammarExampleRequest>? Examples = null);

public interface IGrammarRepository
{
    Task<IReadOnlyList<GrammarTopic>> ListPublishedAsync(
        LanguageCode targetLanguage,
        string? levelCode = null,
        string? category = null,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<GrammarTopic?> FindBySlugAsync(
        LanguageCode targetLanguage,
        string slug,
        bool includeDrafts = false,
        CancellationToken cancellationToken = default);

    Task<GrammarTopic?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> SlugExistsAsync(LanguageCode targetLanguage, string slug, CancellationToken cancellationToken = default);
    Task AddAsync(GrammarTopic topic, CancellationToken cancellationToken = default);
    Task DeleteAsync(GrammarTopic topic, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class GrammarHandler(
    IGrammarRepository grammarRepository,
    IExerciseRepository exerciseRepository,
    PracticeSessionHandler practiceSessionHandler,
    TimeProvider? timeProvider = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<IReadOnlyList<GrammarTopicSummaryDto>> ListTopicsAsync(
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

    public async Task<Outcome<GrammarTopicDetailDto>> GetTopicAsync(
        string? targetLanguage,
        string slug,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var topic = await grammarRepository.FindBySlugAsync(lang, slug.Trim().ToLowerInvariant(), includeDrafts: false, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        return MapDetail(topic);
    }

    public async Task<Outcome<ExerciseSessionDto>> StartTopicPracticeAsync(
        Guid userId,
        string? targetLanguage,
        string slug,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var topic = await grammarRepository.FindBySlugAsync(lang, slug.Trim().ToLowerInvariant(), includeDrafts: false, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        var linkedIds = topic.ExerciseLinks.OrderBy(l => l.Position).Select(l => l.ExerciseId).ToArray();
        IReadOnlyList<Exercise> selected = [];
        if (linkedIds.Length > 0)
        {
            selected = (await exerciseRepository.GetByIdsWithDetailsAsync(linkedIds, cancellationToken))
                .Where(e => e.Status == PublicationStatus.Published)
                .ToArray();
        }

        if (selected.Count == 0)
        {
            var pool = await exerciseRepository.GetPublishedExercisesAsync(lang, levelCode: topic.LevelCode, cancellationToken: cancellationToken);
            if (pool.Count == 0)
            {
                pool = await exerciseRepository.GetPublishedExercisesAsync(lang, cancellationToken: cancellationToken);
            }

            selected = pool.Take(6).ToArray();
        }

        if (selected.Count == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.SessionNoExercisesAvailable,
                "No practice exercises are available for this grammar topic yet.");
        }

        return await practiceSessionHandler.CreateCustomSessionFromExercisesAsync(
            userId,
            lang,
            selected,
            mode: $"grammar:{topic.Slug}",
            _timeProvider.GetUtcNow(),
            cancellationToken);
    }

    public async Task<Outcome<GrammarTopicDetailDto>> CreateTopicAsync(
        CreateGrammarTopicRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = LanguageCode.Create(request.TargetLanguage);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        var lang = (LanguageCode)langOutcome.Value;
        var slug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug))
        {
            return (DomainFailure)ValidationFailure.ForField("slug", "Slug is required.");
        }

        if (await grammarRepository.SlugExistsAsync(lang, slug, cancellationToken))
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.GrammarTopicDuplicateSlug, $"Grammar topic slug '{slug}' already exists.");
        }

        var topic = GrammarTopic.Create(
            lang,
            slug,
            request.TitleUk,
            request.TitleEn,
            request.Category,
            request.LevelCode,
            request.SummaryUk,
            request.SummaryEn,
            request.ExplanationUk,
            request.ExplanationEn,
            request.Formula,
            request.RulesJson ?? "[]",
            request.CommonMistakesJson ?? "[]",
            request.Position,
            request.Status);

        if (request.Examples is { Count: > 0 })
        {
            for (var i = 0; i < request.Examples.Count; i++)
            {
                var ex = request.Examples[i];
                topic.AddExample(ex.TargetText, ex.TranslationUk, ex.TranslationEn, ex.NoteUk, ex.NoteEn, i + 1);
            }
        }

        await grammarRepository.AddAsync(topic, cancellationToken);
        await grammarRepository.SaveChangesAsync(cancellationToken);
        return MapDetail(topic);
    }

    public async Task<Outcome<GrammarTopicDetailDto>> UpdateTopicAsync(
        Guid id,
        UpdateGrammarTopicRequest request,
        CancellationToken cancellationToken = default)
    {
        var topic = await grammarRepository.FindByIdAsync(id, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        topic.Update(
            request.TitleUk,
            request.TitleEn,
            request.Category,
            request.LevelCode,
            request.SummaryUk,
            request.SummaryEn,
            request.ExplanationUk,
            request.ExplanationEn,
            request.Formula,
            request.RulesJson ?? "[]",
            request.CommonMistakesJson ?? "[]",
            request.Position,
            request.Status);

        if (request.Examples is not null)
        {
            topic.ClearExamples();
            for (var i = 0; i < request.Examples.Count; i++)
            {
                var ex = request.Examples[i];
                topic.AddExample(ex.TargetText, ex.TranslationUk, ex.TranslationEn, ex.NoteUk, ex.NoteEn, i + 1);
            }
        }

        await grammarRepository.SaveChangesAsync(cancellationToken);
        return MapDetail(topic);
    }

    public async Task<CommandOutcome> DeleteTopicAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var topic = await grammarRepository.FindByIdAsync(id, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        await grammarRepository.DeleteAsync(topic, cancellationToken);
        await grammarRepository.SaveChangesAsync(cancellationToken);
        return Success.Value;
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

    private static GrammarTopicDetailDto MapDetail(GrammarTopic t)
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

    private static IReadOnlyList<T> DeserializeOrEmpty<T>(string json)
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

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
