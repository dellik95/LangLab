using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Catalog;

public sealed class LearningMetricsReader(ContentDbContext db) : ILearningMetricsReader
{
    public async Task<IReadOnlyDictionary<Guid, PublishedCourseSummary>> GetPublishedCoursesAsync(
        IReadOnlyCollection<Guid> courseIds,
        string targetLanguage,
        CancellationToken ct)
    {
        if (courseIds.Count == 0) return new Dictionary<Guid, PublishedCourseSummary>();
        var language = LanguageCode.FromTrusted(targetLanguage);
        return await db.Courses
            .AsNoTracking()
            .Where(c => courseIds.Contains(c.Id) && c.TargetLanguage == language && c.Status == PublicationStatus.Published &&
                c.Modules.Any(m => m.Status == PublicationStatus.Published &&
                    m.Lessons.Any(l => l.Status == PublicationStatus.Published)))
            .Select(c => new PublishedCourseSummary(c.Id, c.Title, c.LevelCode))
            .ToDictionaryAsync(c => c.Id, ct);
    }

    public async Task<IReadOnlyDictionary<Guid, MemberActivitySummary>> ComputeMemberActivityAsync(
        IReadOnlyList<MemberWindow> members,
        string targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        if (members.Count == 0) return new Dictionary<Guid, MemberActivitySummary>();
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var lang = LanguageCode.FromTrusted(targetLanguage);
        var minJoin = members.Min(m => m.JoinedAtUtc);

        var xpRows = await db.XpTransactions
            .AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.TargetLanguage == lang && x.OccurredAtUtc >= minJoin && x.OccurredAtUtc <= nowUtc)
            .Select(x => new { x.UserId, x.Delta, x.OccurredAtUtc })
            .ToListAsync(ct);

        var progressRows = await db.LessonProgresses
            .AsNoTracking()
            .Where(p => db.Lessons.Any(l => l.Id == p.LessonId && db.Modules.Any(m => m.Id == l.ModuleId
                && db.Courses.Any(c => c.Id == m.CourseId && c.TargetLanguage == lang))))
            .Where(p => userIds.Contains(p.UserId) && p.IsCompleted && p.CompletedAtUtc != null && p.CompletedAtUtc >= minJoin && p.CompletedAtUtc <= nowUtc)
            .Select(p => new { p.UserId, CompletedAtUtc = p.CompletedAtUtc!.Value })
            .ToListAsync(ct);

        var xpByMember = xpRows.ToLookup(x => x.UserId);
        var lessonsByMember = progressRows.ToLookup(x => x.UserId);
        var result = new Dictionary<Guid, MemberActivitySummary>(members.Count);
        foreach (var member in members)
        {
            var upperBound = member.RemovedAtUtc ?? nowUtc;
            var xp = xpByMember[member.UserId]
                .Where(x => x.OccurredAtUtc >= member.JoinedAtUtc && x.OccurredAtUtc <= upperBound)
                .Sum(x => x.Delta);
            var lessons = lessonsByMember[member.UserId]
                .Count(p => p.CompletedAtUtc >= member.JoinedAtUtc && p.CompletedAtUtc <= upperBound);
            result[member.UserId] = new MemberActivitySummary(member.UserId, xp, lessons);
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsAsync(
        IReadOnlyList<CourseAssignmentWindow> assignments,
        IReadOnlyList<MemberWindow> members,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        if (assignments.Count == 0 || members.Count == 0) return new Dictionary<Guid, int>();
        var courseIds = assignments.Select(a => a.CourseId).Distinct().ToArray();
        var userIds = members.Select(m => m.UserId).Distinct().ToList();

        var courseLessonMap = await db.Modules
            .AsNoTracking()
            .Where(m => courseIds.Contains(m.CourseId) && m.Status == PublicationStatus.Published
                && db.Courses.Any(c => c.Id == m.CourseId && c.Status == PublicationStatus.Published))
            .SelectMany(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published)
                .Select(l => new { m.CourseId, LessonId = l.Id }))
            .ToListAsync(ct);

        var allLessonIds = courseLessonMap.Select(x => x.LessonId).Distinct().ToList();
        if (allLessonIds.Count == 0) return new Dictionary<Guid, int>();

        var completed = await db.LessonProgresses
            .AsNoTracking()
            .Where(p => userIds.Contains(p.UserId) && allLessonIds.Contains(p.LessonId) && p.IsCompleted && p.CompletedAtUtc <= nowUtc)
            .Select(p => new { p.UserId, p.LessonId, p.CompletedAtUtc })
            .ToListAsync(ct);

        var completedByUser = completed
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.LessonId, x => x.CompletedAtUtc));

        var counts = new Dictionary<Guid, int>();
        var lessonsByCourse = courseLessonMap.ToLookup(x => x.CourseId, x => x.LessonId);
        foreach (var assignment in assignments)
        {
            var lessonsForCourse = lessonsByCourse[assignment.CourseId].ToArray();
            if (lessonsForCourse.Length == 0)
            {
                counts[assignment.CourseId] = 0;
                continue;
            }

            var completedMembers = members.Count(m =>
                completedByUser.TryGetValue(m.UserId, out var set) && lessonsForCourse.All(id =>
                    set.TryGetValue(id, out var date) && date >= assignment.CreatedAtUtc
                    && date >= m.JoinedAtUtc && date <= (m.RemovedAtUtc ?? nowUtc)));
            counts[assignment.CourseId] = completedMembers;
        }

        return counts;
    }

    public async Task<IReadOnlyDictionary<Guid, UserXpPeriodSummary>> GetUsersPeriodXpAsync(
        IReadOnlyList<(Guid UserId, DateTimeOffset FromUtc)> users,
        string targetLanguage,
        DateTimeOffset toUtc,
        CancellationToken ct)
    {
        if (users.Count == 0) return new Dictionary<Guid, UserXpPeriodSummary>();
        var lang = LanguageCode.FromTrusted(targetLanguage);
        var userIds = users.Select(u => u.UserId).Distinct().ToList();
        var minStart = users.Min(u => u.FromUtc);

        var rows = await db.XpTransactions
            .AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.TargetLanguage == lang && x.OccurredAtUtc >= minStart && x.OccurredAtUtc < toUtc)
            .Select(x => new { x.UserId, x.Delta, x.OccurredAtUtc })
            .ToListAsync(ct);

        var lookup = rows.ToLookup(x => x.UserId);
        var result = new Dictionary<Guid, UserXpPeriodSummary>(users.Count);
        foreach (var (userId, fromUtc) in users)
        {
            var relevant = lookup[userId].Where(x => x.OccurredAtUtc >= fromUtc).ToList();
            var total = relevant.Sum(x => x.Delta);
            DateTimeOffset? first = relevant.Count > 0 ? relevant.Min(x => x.OccurredAtUtc) : null;
            result[userId] = new UserXpPeriodSummary(total, first);
        }

        return result;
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

    public async Task<int> ComputeMembersChallengeProgressAsync(
        IReadOnlyList<(Guid UserId, DateTimeOffset JoinedAtUtc)> members,
        string metric,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct)
    {
        if (members.Count == 0) return 0;
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var joinMap = members.GroupBy(m => m.UserId).ToDictionary(g => g.Key, g => g.Max(x => x.JoinedAtUtc));
        var lang = LanguageCode.FromTrusted(targetLanguage);

        if (string.Equals(metric, "lessons", StringComparison.OrdinalIgnoreCase))
        {
            var rows = await (from p in db.LessonProgresses.AsNoTracking()
                              join lesson in db.Lessons.AsNoTracking() on p.LessonId equals lesson.Id
                              join module in db.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
                              join course in db.Courses.AsNoTracking() on module.CourseId equals course.Id
                              where userIds.Contains(p.UserId) && course.TargetLanguage == lang && p.IsCompleted
                                  && p.CompletedAtUtc != null && p.CompletedAtUtc >= fromUtc && p.CompletedAtUtc <= toUtc
                              select new { p.UserId, CompletedAtUtc = p.CompletedAtUtc!.Value }).ToListAsync(ct);

            return rows.Count(r => joinMap.TryGetValue(r.UserId, out var joined) && r.CompletedAtUtc >= joined);
        }

        var xpRows = await db.XpTransactions
            .AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.TargetLanguage == lang && x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc <= toUtc)
            .Select(x => new { x.UserId, x.Delta, x.OccurredAtUtc })
            .ToListAsync(ct);

        return xpRows
            .Where(x => joinMap.TryGetValue(x.UserId, out var joined) && x.OccurredAtUtc >= joined)
            .Sum(x => x.Delta);
    }
}
