using LangLab.Content.Domain.Leaderboards;

namespace LangLab.Content.Application.Leaderboards;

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
