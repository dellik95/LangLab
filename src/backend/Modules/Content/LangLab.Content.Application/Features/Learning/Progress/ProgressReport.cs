namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed record ProgressLesson(
    PublishedLessonMeta Lesson,
    bool IsCompleted,
    int ProgressPercent,
    string? LastSectionId,
    DateTimeOffset? UpdatedAtUtc);

public sealed record ProgressDay(
    DateOnly Date,
    int StudySeconds,
    int LessonsCompleted,
    bool Active,
    DailyXp Xp);

internal sealed record ProgressReport(
    RewardsSummaryDto Rewards,
    IReadOnlyList<ProgressLesson> Lessons,
    IReadOnlyList<CourseProgressItemDto> Courses,
    NextLessonRecommendationDto? NextLesson,
    IReadOnlyList<WeeklyActivityDayDto> Activity,
    IReadOnlyList<RecentActivityItemDto> Recent,
    int StudyMinutes);
