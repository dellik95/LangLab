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
        Guid? teamId,
        CancellationToken ct)
    {
        var lang = LanguageCode.FromTrusted(targetLanguage);
        var opted = db.LeaderboardOptIns.AsNoTracking().Where(p => p.TargetLanguage == targetLanguage && p.IsOptedIn);
        var eligible = opted.Select(p => new { p.UserId, p.PublicAlias, p.UpdatedAtUtc, Start = fromUtc });
        if (teamId.HasValue)
        {
            eligible = from p in opted
                       join member in db.TeamMembers on p.UserId equals member.UserId
                       where member.TeamId == teamId && member.RemovedAtUtc == null
                       select new { p.UserId, p.PublicAlias, p.UpdatedAtUtc, Start = member.JoinedAtUtc > fromUtc ? member.JoinedAtUtc : fromUtc };
        }

        return await eligible.Select(u => new UserPeriodXpRow(u.UserId, u.PublicAlias,
            db.XpTransactions.Where(x => x.UserId == u.UserId && x.TargetLanguage == lang &&
                x.OccurredAtUtc >= u.Start && x.OccurredAtUtc < toUtc).Sum(x => (int?)x.Delta) ?? 0,
            db.XpTransactions.Where(x => x.UserId == u.UserId && x.TargetLanguage == lang &&
                x.OccurredAtUtc >= u.Start && x.OccurredAtUtc < toUtc).Min(x => (DateTimeOffset?)x.OccurredAtUtc) ?? u.UpdatedAtUtc))
            .ToArrayAsync(ct);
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
        var members = db.TeamMembers.Where(m => m.TeamId == teamId && m.RemovedAtUtc == null);
        var lang = LanguageCode.FromTrusted(targetLanguage);
        if (string.Equals(metric, "lessons", StringComparison.OrdinalIgnoreCase))
        {
            return await (from p in db.LessonProgresses
                          join member in members on p.UserId equals member.UserId
                          join lesson in db.Lessons on p.LessonId equals lesson.Id
                          join module in db.Modules on lesson.ModuleId equals module.Id
                          join course in db.Courses on module.CourseId equals course.Id
                          where course.TargetLanguage == lang && p.IsCompleted && p.CompletedAtUtc >= fromUtc &&
                              p.CompletedAtUtc >= member.JoinedAtUtc && p.CompletedAtUtc <= toUtc
                          select p.Id).CountAsync(ct);
        }

        return await (from x in db.XpTransactions
                      join member in members on x.UserId equals member.UserId
                      where x.TargetLanguage == lang && x.OccurredAtUtc >= fromUtc &&
                          x.OccurredAtUtc >= member.JoinedAtUtc && x.OccurredAtUtc <= toUtc
                      select (int?)x.Delta).SumAsync(ct) ?? 0;
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
