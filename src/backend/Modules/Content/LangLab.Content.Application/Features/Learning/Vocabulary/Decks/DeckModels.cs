namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed record VocabularyDeckDto(
    Guid Id,
    string TargetLanguage,
    string Title,
    string Description,
    string Icon,
    string Color,
    bool IsPinned,
    int WordCount,
    int DueCount,
    int MasteredCount,
    int MasteryPercent,
    IReadOnlyList<string> PreviewWords,
    DateTimeOffset UpdatedAtUtc);

public sealed record VocabularyDecksResponseDto(
    string TargetLanguage,
    int TotalWordsCount,
    int UnassignedWordsCount,
    IReadOnlyList<VocabularyDeckDto> Decks);

public sealed record CreateVocabularyDeckRequest(
    string Title,
    string? Description = null,
    string? Icon = null,
    string? Color = null,
    string? TargetLanguage = null,
    IReadOnlyList<Guid>? WordIds = null,
    string? FromTopic = null);

public sealed record UpdateVocabularyDeckRequest(
    string? Title = null,
    string? Description = null,
    string? Icon = null,
    string? Color = null,
    bool? IsPinned = null);

public sealed record ManageDeckWordsRequest(IReadOnlyList<Guid> WordIds);

public sealed record AutoOrganizeDecksResponseDto(
    int CreatedDecksCount,
    int AssignedWordsCount,
    IReadOnlyList<VocabularyDeckDto> Decks);
