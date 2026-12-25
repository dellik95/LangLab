using LangLab.Community.Domain.Leaderboards;

namespace LangLab.Community.Application.Features.Leaderboards;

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
