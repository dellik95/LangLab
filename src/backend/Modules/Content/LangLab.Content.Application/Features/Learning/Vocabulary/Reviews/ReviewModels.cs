using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;

public sealed record SrsIntervalPreviewDto(
    double AgainMinutes,
    double HardDays,
    double GoodDays,
    double EasyDays);

public sealed record DueReviewCardDto(
    Guid UserWordId,
    string TargetLanguage,
    string Lemma,
    string Translation,
    string Example,
    string ClozeSentence,
    string Topic,
    string LevelCode,
    string PartOfSpeech,
    string? PronunciationIpa,
    bool IsFavorite,
    SrsCardState State,
    int Repetitions,
    int Lapses,
    DateTimeOffset DueAtUtc,
    SrsIntervalPreviewDto Intervals,
    int Version = 0);

public sealed record DueReviewsQueueDto(
    string TargetLanguage,
    string AlgorithmVersion,
    int TotalDueCount,
    int TotalWordsCount,
    IReadOnlyList<DueReviewCardDto> Cards);

public sealed record RateReviewCardRequest(
    string RequestId,
    SrsRating Rating,
    int? ExpectedVersion = null);

public sealed record RateReviewCardResponse(
    Guid UserWordId,
    SrsRating Rating,
    string AlgorithmVersion,
    SrsCardState NextState,
    DateTimeOffset PreviousDueAtUtc,
    DateTimeOffset NextDueAtUtc,
    double NewIntervalDays,
    bool DuplicateRequest,
    int? Version = null);

public sealed record CompleteSrsSessionRequest(
    string SessionKey,
    int ReviewedCount,
    int DurationSeconds = 60);

public sealed record CompleteSrsSessionResponse(
    int ReviewedCount,
    int XpAwarded,
    int DailyGoalBonusXp,
    int TotalXp,
    int CurrentStreak);
