using LangLab.BuildingBlocks.Domain.ValueObjects;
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
