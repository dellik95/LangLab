using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Leaderboards;
using LangLab.Content.Domain.Leaderboards;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Leaderboards;

public sealed class EfLeaderboardRepository(ContentDbContext db) : ILeaderboardRepository
{
    public Task<LeaderboardOptIn?> FindPreferenceAsync(Guid userId, string targetLanguage, CancellationToken ct) =>
        db.LeaderboardOptIns.FirstOrDefaultAsync(x => x.UserId == userId && x.TargetLanguage == targetLanguage, ct);

    public Task AddPreferenceAsync(LeaderboardOptIn preference, CancellationToken ct) =>
        db.LeaderboardOptIns.AddAsync(preference, ct).AsTask();

    public async Task<IReadOnlyList<UserPeriodXpRow>> QueryOptedInPeriodXpAsync(
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        IReadOnlyCollection<Guid>? restrictToUserIds,
        CancellationToken ct)
    {
        var optedInQuery = db.LeaderboardOptIns
            .AsNoTracking()
            .Where(x => x.TargetLanguage == targetLanguage && x.IsOptedIn);

        if (restrictToUserIds is not null)
        {
            optedInQuery = optedInQuery.Where(x => restrictToUserIds.Contains(x.UserId));
        }

        var optedInUsers = await optedInQuery
            .Select(x => new { x.UserId, x.PublicAlias, x.UpdatedAtUtc })
            .ToListAsync(ct);

        if (optedInUsers.Count == 0)
        {
            return [];
        }

        var optedIds = optedInUsers.Select(u => u.UserId).ToList();
        var lang = LanguageCode.FromTrusted(targetLanguage);

        var xpAggregates = await db.XpTransactions
            .AsNoTracking()
            .Where(x => optedIds.Contains(x.UserId) && x.TargetLanguage == lang && x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < toUtc)
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                PeriodXp = g.Sum(x => x.Delta),
                FirstEarnedAtUtc = g.Min(x => x.OccurredAtUtc)
            })
            .ToDictionaryAsync(x => x.UserId, ct);

        return optedInUsers
            .Select(u =>
            {
                if (xpAggregates.TryGetValue(u.UserId, out var agg))
                {
                    return new UserPeriodXpRow(u.UserId, u.PublicAlias, agg.PeriodXp, agg.FirstEarnedAtUtc);
                }

                return new UserPeriodXpRow(u.UserId, u.PublicAlias, 0, u.UpdatedAtUtc);
            })
            .ToList();
    }

    public async Task<int> GetUserPeriodXpAsync(
        Guid userId,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct)
    {
        var lang = LanguageCode.FromTrusted(targetLanguage);
        return await db.XpTransactions
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.TargetLanguage == lang && x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < toUtc)
            .SumAsync(x => (int?)x.Delta, ct) ?? 0;
    }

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
        var activeMembers = await db.TeamMembers
            .AsNoTracking()
            .Where(m => m.TeamId == teamId && m.RemovedAtUtc == null)
            .Select(m => new { m.UserId, m.JoinedAtUtc })
            .ToListAsync(ct);

        if (activeMembers.Count == 0) return 0;

        var memberIds = activeMembers.Select(m => m.UserId).ToList();
        var joinMap = activeMembers.ToDictionary(m => m.UserId, m => m.JoinedAtUtc);

        if (string.Equals(metric, "lessons", StringComparison.OrdinalIgnoreCase))
        {
            var completions = await db.LessonProgresses
                .AsNoTracking()
                .Where(p => memberIds.Contains(p.UserId) && p.IsCompleted && p.CompletedAtUtc != null && p.CompletedAtUtc >= fromUtc && p.CompletedAtUtc <= toUtc)
                .Select(p => new { p.UserId, CompletedAtUtc = p.CompletedAtUtc!.Value })
                .ToListAsync(ct);

            return completions.Count(c => c.CompletedAtUtc >= joinMap[c.UserId]);
        }

        var lang = LanguageCode.FromTrusted(targetLanguage);
        var xpRows = await db.XpTransactions
            .AsNoTracking()
            .Where(x => memberIds.Contains(x.UserId) && x.TargetLanguage == lang && x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc <= toUtc)
            .Select(x => new { x.UserId, x.Delta, x.OccurredAtUtc })
            .ToListAsync(ct);

        return xpRows.Where(x => x.OccurredAtUtc >= joinMap[x.UserId]).Sum(x => x.Delta);
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
