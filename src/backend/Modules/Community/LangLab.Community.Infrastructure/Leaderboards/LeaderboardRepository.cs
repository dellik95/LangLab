using LangLab.Community.Application.Features.Leaderboards;
using LangLab.Community.Domain.Leaderboards;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Contracts;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Community.Infrastructure.Leaderboards;

public sealed class LeaderboardRepository(
    CommunityDbContext db,
    ILearningMetricsReader learningMetrics) : ILeaderboardRepository
{
    public Task<LeaderboardOptIn?> FindPreferenceAsync(Guid userId, string targetLanguage, CancellationToken ct) =>
        db.LeaderboardOptIns.FirstOrDefaultAsync(x => x.UserId == userId && x.TargetLanguage == targetLanguage, ct);

    public Task AddPreferenceAsync(LeaderboardOptIn preference, CancellationToken ct) =>
        db.LeaderboardOptIns.AddAsync(preference, ct).AsTask();

    public async Task<IReadOnlyList<UserPeriodXpRow>> QueryOptedInPeriodXpAsync(
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        Guid? teamId,
        CancellationToken ct)
    {
        var opted = db.LeaderboardOptIns.AsNoTracking().Where(p => p.TargetLanguage == targetLanguage && p.IsOptedIn);
        var eligible = opted.Select(p => new { p.UserId, p.PublicAlias, p.UpdatedAtUtc, Start = fromUtc });
        if (teamId.HasValue)
        {
            eligible = from p in opted
                       join member in db.TeamMembers on p.UserId equals member.UserId
                       where member.TeamId == teamId && member.RemovedAtUtc == null
                       select new { p.UserId, p.PublicAlias, p.UpdatedAtUtc, Start = member.JoinedAtUtc > fromUtc ? member.JoinedAtUtc : fromUtc };
        }

        var users = await eligible.ToArrayAsync(ct);
        if (users.Length == 0) return [];

        var xpByUser = await learningMetrics.GetUsersPeriodXpAsync(
            users.Select(u => (u.UserId, u.Start)).ToArray(),
            targetLanguage,
            toUtc,
            ct);

        return users.Select(u =>
        {
            var stats = xpByUser.TryGetValue(u.UserId, out var s) ? s : new UserXpPeriodSummary(0, null);
            return new UserPeriodXpRow(u.UserId, u.PublicAlias, stats.TotalXp, stats.FirstEarnedAtUtc ?? u.UpdatedAtUtc);
        }).ToArray();
    }

    public Task<int> GetUserPeriodXpAsync(
        Guid userId,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct) =>
        learningMetrics.GetUserPeriodXpAsync(userId, targetLanguage, fromUtc, toUtc, ct);

    public async Task<IReadOnlyList<GroupChallenge>> ListTeamChallengesAsync(Guid teamId, CancellationToken ct) =>
        await db.GroupChallenges
            .AsNoTracking()
            .Where(c => c.TeamId == teamId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync(ct);

    public Task AddChallengeAsync(GroupChallenge challenge, CancellationToken ct) =>
        db.GroupChallenges.AddAsync(challenge, ct).AsTask();

    public async Task<int> ComputeTeamChallengeProgressAsync(
        Guid teamId,
        string metric,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct)
    {
        var members = await db.TeamMembers
            .AsNoTracking()
            .Where(m => m.TeamId == teamId && m.RemovedAtUtc == null)
            .Select(m => new { m.UserId, m.JoinedAtUtc })
            .ToListAsync(ct);

        if (members.Count == 0) return 0;

        return await learningMetrics.ComputeMembersChallengeProgressAsync(
            members.Select(m => (m.UserId, m.JoinedAtUtc)).ToArray(),
            metric,
            targetLanguage,
            fromUtc,
            toUtc,
            ct);
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
