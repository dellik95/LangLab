using System.Text.Json;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Exercises;

// --- Public / Student DTOs (NEVER include AnswerKeyJson!) ---

public sealed record PublicExercisePromptDto(
    Guid ExerciseId,
    int Version,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    ExerciseType Type,
    ExerciseDifficulty Difficulty,
    AccentPolicy AccentPolicy,
    TranslationDirection? Direction,
    string Topic,
    string Prompt,
    bool HasHint,
    string? Hint,
    JsonElement Payload);

public sealed record CheckExerciseRequest(
    int ExerciseVersion,
    JsonElement Answer,
    bool UsedHint = false);

public sealed record GradeItemFeedbackDto(
    int Index,
    bool IsCorrect,
    bool AccentWarning,
    string Submitted,
    string Expected);

public sealed record GradeRubricCriterionDto(
    string Name,
    double Score,
    double MaxScore,
    string Comment);

public sealed record GradeResultDto(
    bool IsCorrect,
    double Score,
    double MaxScore,
    bool AccentWarning,
    bool UsedHint,
    string CanonicalAnswer,
    IReadOnlyList<string> AcceptableAnswers,
    string Explanation,
    IReadOnlyList<GradeItemFeedbackDto> ItemFeedback,
    string GradeStatus = "Graded",
    string? RubricSummary = null,
    IReadOnlyList<string>? Suggestions = null,
    IReadOnlyList<GradeRubricCriterionDto>? RubricFeedback = null,
    string? Transcript = null);

// --- Practice Session DTOs (#24 [L05]) ---

public sealed record StartExerciseSessionRequest(
    Guid? LessonId = null,
    string? CourseSlug = null,
    string? Mode = null,
    ExerciseType? ExerciseType = null,
    string? LevelCode = null,
    int? Count = null);

public sealed record SubmitSessionAnswerRequest(
    Guid SessionItemId,
    string RequestId,
    JsonElement Answer,
    bool UsedHint = false);

public sealed record ExerciseSessionItemDto(
    Guid SessionItemId,
    Guid ExerciseId,
    int ExerciseVersion,
    int Position,
    PublicExercisePromptDto Prompt,
    bool IsAnswered,
    bool IsCorrect,
    double Score,
    bool UsedHint,
    bool AccentWarning,
    GradeResultDto? LastFeedback,
    bool IsSkipped = false,
    string GradeStatus = "Graded",
    string? DraftAnswerJson = null,
    string? AudioUrl = null,
    bool HasTranscript = false);

public sealed record SkipSessionItemRequest(
    Guid SessionItemId,
    string? Reason = null);

public sealed record SkipSessionItemResponse(
    Guid SessionId,
    Guid SessionItemId,
    int AnsweredItems,
    int TotalItems,
    int NextItemIndex,
    bool AllItemsAnswered);

public sealed record DictationTranscriptDto(
    Guid SessionItemId,
    string Transcript,
    string TargetLanguage);

public sealed record ExerciseSessionDto(
    Guid SessionId,
    string TargetLanguage,
    Guid? LessonId,
    string? CourseSlug,
    string Mode,
    ExerciseSessionStatus Status,
    Guid? SourceSessionId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    int TotalItems,
    int AnsweredItems,
    int CorrectItems,
    int CurrentItemIndex,
    int ScorePercent,
    int XpAwarded,
    int ErrorCount,
    IReadOnlyList<ExerciseSessionItemDto> Items);

public sealed record SubmitSessionAnswerResponse(
    Guid SessionId,
    Guid SessionItemId,
    GradeResultDto Grade,
    int AnsweredItems,
    int TotalItems,
    int NextItemIndex,
    bool AllItemsAnswered,
    bool DuplicateRequest);

public sealed record CompleteSessionResponse(
    Guid SessionId,
    ExerciseSessionStatus Status,
    int TotalItems,
    int CorrectItems,
    int ScorePercent,
    int ErrorCount,
    int XpAwarded,
    int DailyGoalBonusXp,
    int TotalXp,
    int CurrentStreak,
    int DurationSeconds,
    DateTimeOffset CompletedAtUtc);

public sealed record PracticeModeSummaryDto(
    string ModeKey,
    ExerciseType? ExerciseType,
    int AvailableCount,
    IReadOnlyList<string> Levels);

public sealed record RecentPracticeSessionDto(
    Guid SessionId,
    string Mode,
    ExerciseSessionStatus Status,
    int TotalItems,
    int CorrectItems,
    int ScorePercent,
    int XpAwarded,
    int ErrorCount,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record PracticeOverviewDto(
    string TargetLanguage,
    int TotalExercisesAvailable,
    int CompletedSessionsThisWeek,
    int WeeklyGoalSessions,
    int WeeklyGoalPercent,
    Guid? ActiveSessionId,
    int ActiveSessionAnswered,
    int ActiveSessionTotal,
    IReadOnlyList<PracticeModeSummaryDto> Modes,
    IReadOnlyList<RecentPracticeSessionDto> RecentSessions);

// --- Admin Exercise Bank DTOs (#22 [L03]) ---

public sealed record AdminExerciseDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    ExerciseType Type,
    ExerciseDifficulty Difficulty,
    AccentPolicy AccentPolicy,
    TranslationDirection? Direction,
    string Topic,
    string Prompt,
    string? Hint,
    string Explanation,
    string PayloadJson,
    string AnswerKeyJson,
    PublicationStatus Status,
    int Version,
    IReadOnlyList<string> Options,
    IReadOnlyList<Guid> LinkedLessonIds,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record AdminExerciseSearchQuery(
    string? Search = null,
    string? TargetLanguage = null,
    string? LevelCode = null,
    ExerciseType? Type = null,
    PublicationStatus? Status = null,
    int Page = 1,
    int PageSize = 20);

public sealed record PagedAdminExercisesResponse(
    IReadOnlyList<AdminExerciseDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record CreateAdminExerciseRequest(
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    ExerciseType Type,
    ExerciseDifficulty Difficulty,
    AccentPolicy AccentPolicy,
    string Topic,
    string Prompt,
    string? Hint,
    string Explanation,
    string PayloadJson,
    string AnswerKeyJson,
    PublicationStatus Status = PublicationStatus.Published,
    TranslationDirection? Direction = null,
    IReadOnlyList<string>? Options = null,
    IReadOnlyList<Guid>? LessonIds = null);

public sealed record UpdateAdminExerciseRequest(
    int ExpectedVersion,
    string LevelCode,
    ExerciseType Type,
    ExerciseDifficulty Difficulty,
    AccentPolicy AccentPolicy,
    string Topic,
    string Prompt,
    string? Hint,
    string Explanation,
    string PayloadJson,
    string AnswerKeyJson,
    PublicationStatus Status,
    TranslationDirection? Direction = null,
    IReadOnlyList<string>? Options = null);

public sealed record ReplaceLessonExercisesRequest(
    IReadOnlyList<Guid> ExerciseIds);
