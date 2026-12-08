using LangLab.Content.Domain.Leaderboards;

namespace LangLab.Content.Application.Leaderboards;

public sealed record LeaderboardPreferenceDto(
    string TargetLanguage,
    bool IsOptedIn,
    string PublicAlias,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateLeaderboardPreferenceRequest(
    string TargetLanguage,
    bool IsOptedIn,
    string PublicAlias);

public sealed record LeaderboardRowDto(
    int Rank,
    Guid UserId,
    string PublicAlias,
    int PeriodXp,
    string League,
    bool IsCurrentUser,
    DateTimeOffset FirstEarnedAtUtc);

public sealed record LeaderboardResponseDto(
    string Period,
    string Scope,
    string TargetLanguage,
    DateTimeOffset PeriodStartUtc,
    DateTimeOffset PeriodEndUtc,
    bool IsCurrentUserOptedIn,
    string CurrentUserLeague,
    int? CurrentUserRank,
    IReadOnlyList<LeaderboardRowDto> Entries);

public sealed record CreateGroupChallengeRequest(
    string Title,
    string Metric,
    int TargetValue,
    int DurationDays = 7);

public sealed record GroupChallengeDto(
    Guid Id,
    Guid TeamId,
    string Title,
    string Metric,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int TargetValue,
    int CurrentValue,
    int ProgressPercent,
    bool IsActive);

public sealed record UserPeriodXpRow(
    Guid UserId,
    string PublicAlias,
    int PeriodXp,
    DateTimeOffset FirstEarnedAtUtc);

public interface ILeaderboardRepository
{
    Task<LeaderboardOptIn?> FindPreferenceAsync(Guid userId, string targetLanguage, CancellationToken ct);
    Task AddPreferenceAsync(LeaderboardOptIn preference, CancellationToken ct);
    Task<IReadOnlyList<UserPeriodXpRow>> QueryOptedInPeriodXpAsync(
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        IReadOnlyCollection<Guid>? restrictToUserIds,
        CancellationToken ct);
    Task<int> GetUserPeriodXpAsync(Guid userId, string targetLanguage, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
    Task<IReadOnlyList<GroupChallenge>> ListTeamChallengesAsync(Guid teamId, CancellationToken ct);
    Task AddChallengeAsync(GroupChallenge challenge, CancellationToken ct);
    Task<int> ComputeTeamChallengeProgressAsync(
        Guid teamId,
        string metric,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
