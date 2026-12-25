namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed record StudentLearningPreferences(
    string Timezone,
    string ActiveTargetLanguage,
    int DailyGoalPoints);

public sealed record RecordLessonPositionRequest(
    string? LastSectionId,
    int ActiveDurationSec,
    int? ProgressPercent = null,
    string? EventId = null,
    DateTimeOffset? OccurredAtUtc = null,
    Guid? ExpectedGeneration = null,
    int? ExpectedLessonVersion = null);

public sealed record CompleteLessonRequest(
    int ActiveDurationSec = 0,
    string? LastSectionId = null,
    string? StateJson = null,
    string? EventId = null,
    DateTimeOffset? OccurredAtUtc = null,
    Guid? ExpectedGeneration = null,
    int? ExpectedLessonVersion = null);

public sealed record LessonPositionResultDto(
    Guid LessonId,
    int ProgressPercent,
    bool IsCompleted,
    string? LastSectionId,
    int ActiveDurationSec,
    int TodayPoints,
    int DailyGoalPoints,
    bool DailyGoalMetToday,
    int DailyGoalBonusXp,
    DateTimeOffset UpdatedAtUtc);

public sealed record LessonCompletionResultDto(
    Guid LessonId,
    int ProgressPercent,
    bool IsCompleted,
    bool NewlyCompleted,
    int XpAwarded,
    int DailyGoalBonusXp,
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int StreakFreezes,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record RewardsSummaryDto(
    string TargetLanguage,
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int StreakFreezes,
    int MaxStreakFreezes,
    int WeeklyActiveDays,
    int WeeklyDaysForFreeze,
    int TodayPoints,
    int DailyGoalPoints,
    bool DailyGoalMetToday,
    int CompletedLessonsCount,
    int TotalStudyMinutes);

public sealed record NextLessonRecommendationDto(
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string CourseLevelCode,
    Guid ModuleId,
    string ModuleTitle,
    Guid LessonId,
    string LessonTitle,
    string? LastSectionId,
    int LessonProgressPercent,
    int CourseProgressPercent,
    int CourseCompletedLessons,
    int CourseTotalLessons);

public sealed record WeeklyActivityDayDto(
    DateOnly Date,
    string DayKey,
    int StudyMinutes,
    int LessonsCompleted,
    int XpEarned,
    bool GoalMet);

public sealed record CourseProgressItemDto(
    Guid CourseId,
    string Slug,
    string Title,
    string LevelCode,
    string? CoverUrl,
    int TotalLessons,
    int CompletedLessons,
    int ProgressPercent,
    DateTimeOffset? LastActivityAtUtc,
    Guid? NextLessonId);

public sealed record RecentActivityItemDto(
    Guid Id,
    Guid? LessonId,
    string LessonTitle,
    string CourseTitle,
    string Kind,
    int DurationMinutes,
    int XpDelta,
    DateTimeOffset OccurredAtUtc);

public sealed record SkillProgressDto(
    string SkillKey,
    int Percent,
    int CompletedCount,
    int TargetCount);

public sealed record DashboardDto(
    string TargetLanguage,
    RewardsSummaryDto Rewards,
    NextLessonRecommendationDto? ContinueLearning,
    IReadOnlyList<WeeklyActivityDayDto> WeeklyActivity,
    IReadOnlyList<CourseProgressItemDto> ActiveCourses,
    IReadOnlyList<RecentActivityItemDto> RecentActivity);

public sealed record StudentProgressOverviewDto(
    string TargetLanguage,
    int PeriodDays,
    RewardsSummaryDto Rewards,
    int OverallProgressPercent,
    int TotalPublishedLessons,
    int CompletedLessonsInPeriod,
    int StudyMinutesInPeriod,
    int XpInPeriod,
    IReadOnlyList<WeeklyActivityDayDto> ActivitySeries,
    IReadOnlyList<SkillProgressDto> Skills,
    IReadOnlyList<CourseProgressItemDto> Courses,
    IReadOnlyList<RecentActivityItemDto> RecentActivity,
    NextLessonRecommendationDto? NextGoal);
