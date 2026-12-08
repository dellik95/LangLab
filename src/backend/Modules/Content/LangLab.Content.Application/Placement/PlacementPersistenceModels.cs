using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Placement;

public sealed record AdaptivePlacementQuestionDto(
    string Id,
    string LevelBand,
    string Skill,
    string Prompt,
    string? Context,
    IReadOnlyList<string> Options, string Kind = "choice", bool CanSkip = false);

public sealed record AdaptivePlacementBandScoreDto(
    string LevelCode,
    int Correct,
    int Total);

public sealed record StartPlacementAttemptRequest(
    string? TargetLanguage = null,
    string? InstructionLocale = null,
    bool ForceRestart = false);

public sealed record SubmitPlacementAnswerRequest(
    string QuestionId,
    int? SelectedOptionIndex = null, string? ResponseText = null, bool Skipped = false)
{
    public bool IsValidFor(int options, bool allowSkip)
    {
        var index = SelectedOptionIndex ?? -1;
        var text = ResponseText?.Trim();
        if (Skipped) return allowSkip && index == -1 && string.IsNullOrEmpty(text);
        if (options > 0) return index >= 0 && index < options && string.IsNullOrEmpty(text);
        return index == -1 && text is { Length: > 0 and <= 1200 };
    }
}

public sealed record FinishPlacementAttemptRequest(
    string? SelfNote = null)
{
    public bool HasValidNote() => SelfNote is null or { Length: <= 500 };
}

public sealed record PlacementAttemptDto(
    Guid AttemptId,
    string TargetLanguage,
    string InstructionLocale,
    PlacementAttemptStatus Status,
    string CurrentBand,
    int AnsweredCount,
    int TotalPlannedQuestions,
    AdaptivePlacementQuestionDto? NextQuestion,
    bool ReadyToFinish,
    string? RecommendedLevel,
    int ScorePercent,
    int CorrectCount,
    string? Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> FocusAreas,
    IReadOnlyList<AdaptivePlacementBandScoreDto> Breakdown,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc, bool UsedAiEvaluation);

public interface IPlacementRepository
{
    Task<PlacementAttempt?> FindByIdWithAnswersAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PlacementAttempt?> FindLatestActiveAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<PlacementAttempt?> FindLatestAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task AddAsync(PlacementAttempt attempt, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
