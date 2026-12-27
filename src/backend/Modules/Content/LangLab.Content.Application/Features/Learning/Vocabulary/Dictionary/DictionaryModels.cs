using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public sealed record UserWordDto(
    Guid Id,
    string TargetLanguage,
    Guid? LexemeId,
    string Lemma,
    string Translation,
    string Example,
    string Topic,
    string LevelCode,
    string PartOfSpeech,
    string? PronunciationIpa,
    WordSourceType SourceType,
    string? SourceId,
    bool IsFavorite,
    SrsCardState SrsState,
    DateTimeOffset DueAtUtc,
    double IntervalDays,
    int Repetitions,
    bool IsDue,
    bool IsMastered,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<Guid>? DeckIds = null);

public sealed record DictionarySummaryDto(
    int TotalWords,
    int DueCount,
    int MasteredCount,
    int AddedThisWeek);

public sealed record DictionaryResponseDto(
    string TargetLanguage,
    DictionarySummaryDto Summary,
    IReadOnlyList<string> Topics,
    IReadOnlyList<UserWordDto> Items);

public sealed record SaveUserWordRequest(
    Guid? LexemeId = null,
    string? TargetLanguage = null,
    string? Lemma = null,
    string? Translation = null,
    string? Example = null,
    string? Topic = null,
    string? LevelCode = null,
    string? PartOfSpeech = null,
    string? PronunciationIpa = null,
    WordSourceType SourceType = WordSourceType.Manual,
    string? SourceId = null,
    Guid? DeckId = null);

public sealed record PatchUserWordRequest(
    string? Translation = null,
    string? Example = null,
    string? Topic = null,
    string? LevelCode = null,
    bool? IsFavorite = null);
