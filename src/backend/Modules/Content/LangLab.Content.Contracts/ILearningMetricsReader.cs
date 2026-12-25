namespace LangLab.Content.Contracts;

public sealed record PublishedCourseSummary(Guid Id, string Title, string LevelCode);
public sealed record MemberWindow(Guid UserId, DateTimeOffset JoinedAtUtc, DateTimeOffset? RemovedAtUtc);
public sealed record CourseAssignmentWindow(Guid CourseId, DateTimeOffset CreatedAtUtc);
public sealed record MemberActivitySummary(Guid UserId, int Xp, int CompletedLessons);
public sealed record UserXpPeriodSummary(int TotalXp, DateTimeOffset? FirstEarnedAtUtc);

/// <summary>
/// Read-only learning metrics contract exposed by Content for Community (Teams, Leaderboards, Group Challenges).
/// </summary>
public interface ILearningMetricsReader
{
    Task<IReadOnlyDictionary<Guid, PublishedCourseSummary>> GetPublishedCoursesAsync(
        IReadOnlyCollection<Guid> courseIds,
        string targetLanguage,
        CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, MemberActivitySummary>> ComputeMemberActivityAsync(
        IReadOnlyList<MemberWindow> members,
        string targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsAsync(
        IReadOnlyList<CourseAssignmentWindow> assignments,
        IReadOnlyList<MemberWindow> members,
        DateTimeOffset nowUtc,
        CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, UserXpPeriodSummary>> GetUsersPeriodXpAsync(
        IReadOnlyList<(Guid UserId, DateTimeOffset FromUtc)> users,
        string targetLanguage,
        DateTimeOffset toUtc,
        CancellationToken ct);

    Task<int> GetUserPeriodXpAsync(
        Guid userId,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct);

    Task<int> ComputeMembersChallengeProgressAsync(
        IReadOnlyList<(Guid UserId, DateTimeOffset JoinedAtUtc)> members,
        string metric,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct);
}
