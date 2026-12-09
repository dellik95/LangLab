namespace LangLab.Ai.Contracts;

public sealed record GenerateStudyPlanRequest(
    string? TargetLanguage = "es",
    string? InstructionLocale = "uk",
    string? LevelCode = "A2",
    int? DailyMinutesOverride = null,
    string? FocusGoal = null);

public sealed record StudyPlanItemDto(
    Guid Id,
    DateOnly ScheduledDate,
    int DayIndex,
    int Position,
    string ActivityType,
    string Title,
    Guid? ContentId,
    string RoutePath,
    int Minutes,
    string Reason,
    bool IsCompleted,
    DateTimeOffset? CompletedAtUtc);

public sealed record StudyPlanDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    int Version,
    int DailyMinutesBudget,
    DateOnly FromDate,
    DateOnly ToDate,
    string State,
    string Rationale,
    string PromptVersion,
    string Model,
    string TraceId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? AcceptedAtUtc,
    IReadOnlyList<StudyPlanItemDto> Items);

public sealed record StudyPlansOverviewDto(
    StudyPlanDto? ActivePlan,
    StudyPlanDto? DraftPlan);
