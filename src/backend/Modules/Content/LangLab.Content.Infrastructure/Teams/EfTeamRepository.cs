using System.Data;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Teams;
using LangLab.Content.Domain.Teams;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Teams;

public sealed class EfTeamRepository(ContentDbContext db) : ITeamRepository
{
    public async Task<IReadOnlyList<(Team Team, string Role, int ActiveMemberCount)>> ListTeamsForUserAsync(
        Guid userId,
        CancellationToken ct)
    {
        var myMemberships = await db.TeamMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.RemovedAtUtc == null)
            .ToListAsync(ct);

        if (myMemberships.Count == 0)
        {
            return [];
        }

        var teamIds = myMemberships.Select(m => m.TeamId).Distinct().ToList();
        var teams = await db.Teams
            .AsNoTracking()
            .Where(t => teamIds.Contains(t.Id))
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        var counts = await db.TeamMembers
            .AsNoTracking()
            .Where(m => teamIds.Contains(m.TeamId) && m.RemovedAtUtc == null)
            .GroupBy(m => m.TeamId)
            .Select(g => new { TeamId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TeamId, x => x.Count, ct);

        var roleMap = myMemberships.ToDictionary(m => m.TeamId, m => m.Role);

        return teams
            .Select(t => (t, roleMap.GetValueOrDefault(t.Id, "Member"), counts.GetValueOrDefault(t.Id, 0)))
            .ToList();
    }

    public Task<Team?> FindTeamAsync(Guid teamId, CancellationToken ct) =>
        db.Teams.FirstOrDefaultAsync(t => t.Id == teamId, ct);

    public Task<TeamMember?> FindActiveMembershipAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        db.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId && m.RemovedAtUtc == null, ct);

    public Task<TeamMember?> FindAnyMembershipAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        db.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);

    public async Task<IReadOnlyList<TeamMember>> ListActiveMembersAsync(Guid teamId, CancellationToken ct) =>
        await db.TeamMembers
            .AsNoTracking()
            .Where(m => m.TeamId == teamId && m.RemovedAtUtc == null)
            .OrderBy(m => m.JoinedAtUtc)
            .ToListAsync(ct);

    public Task<int> CountActiveMembersAsync(Guid teamId, CancellationToken ct) =>
        db.TeamMembers.CountAsync(m => m.TeamId == teamId && m.RemovedAtUtc == null, ct);

    public async Task AddTeamAsync(Team team, TeamMember ownerMember, CancellationToken ct)
    {
        await db.Teams.AddAsync(team, ct);
        await db.TeamMembers.AddAsync(ownerMember, ct);
    }

    public Task AddInvitationAsync(TeamInvitation invitation, CancellationToken ct) =>
        db.TeamInvitations.AddAsync(invitation, ct).AsTask();

    public Task<TeamInvitation?> FindInvitationByTokenHashAsync(string tokenHash, CancellationToken ct) =>
        db.TeamInvitations.FirstOrDefaultAsync(i => i.TokenHash == tokenHash, ct);

    public Task AddMemberAsync(TeamMember member, CancellationToken ct) =>
        db.TeamMembers.AddAsync(member, ct).AsTask();

    public Task<TeamCourseAssignment?> FindAssignmentAsync(Guid teamId, Guid courseId, CancellationToken ct) =>
        db.TeamCourseAssignments.FirstOrDefaultAsync(a => a.TeamId == teamId && a.CourseId == courseId, ct);

    public Task AddAssignmentAsync(TeamCourseAssignment assignment, CancellationToken ct) =>
        db.TeamCourseAssignments.AddAsync(assignment, ct).AsTask();

    public async Task<IReadOnlyList<TeamCourseAssignment>> ListAssignmentsAsync(Guid teamId, CancellationToken ct) =>
        await db.TeamCourseAssignments
            .AsNoTracking()
            .Where(a => a.TeamId == teamId)
            .OrderBy(a => a.DueAtUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, CourseBasicInfo>> GetCoursesInfoAsync(
        IReadOnlyCollection<Guid> courseIds,
        CancellationToken ct)
    {
        if (courseIds.Count == 0) return new Dictionary<Guid, CourseBasicInfo>();
        return await db.Courses
            .AsNoTracking()
            .Where(c => courseIds.Contains(c.Id))
            .Select(c => new CourseBasicInfo(c.Id, c.Title, c.LevelCode))
            .ToDictionaryAsync(c => c.Id, ct);
    }

    public async Task<bool> CourseExistsAsync(Guid courseId, Guid teamId, CancellationToken ct)
    {
        var target = await db.Teams.Where(t => t.Id == teamId).Select(t => t.TargetLanguage).SingleOrDefaultAsync(ct);
        if (target is null) return false;
        var language = LanguageCode.FromTrusted(target);
        return await db.Courses.AnyAsync(c => c.Id == courseId && c.TargetLanguage == language
            && c.Status == PublicationStatus.Published && c.Modules.Any(m => m.Status == PublicationStatus.Published
                && m.Lessons.Any(l => l.Status == PublicationStatus.Published)), ct);
    }

    public async Task<IReadOnlyDictionary<Guid, MemberActivitySlice>> ComputeMembershipBoundedActivityAsync(
        IReadOnlyList<TeamMember> members,
        string targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        if (members.Count == 0) return new Dictionary<Guid, MemberActivitySlice>();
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

        var result = new Dictionary<Guid, MemberActivitySlice>(members.Count);
        foreach (var member in members)
        {
            var upperBound = member.RemovedAtUtc ?? nowUtc;
            var xp = xpRows
                .Where(x => x.UserId == member.UserId && x.OccurredAtUtc >= member.JoinedAtUtc && x.OccurredAtUtc <= upperBound)
                .Sum(x => x.Delta);
            var lessons = progressRows
                .Count(p => p.UserId == member.UserId && p.CompletedAtUtc >= member.JoinedAtUtc && p.CompletedAtUtc <= upperBound);
            result[member.UserId] = new MemberActivitySlice(member.UserId, xp, lessons);
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsByMembersAsync(
        IReadOnlyList<TeamCourseAssignment> assignments,
        IReadOnlyList<TeamMember> members,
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
        foreach (var courseId in courseIds)
        {
            var lessonsForCourse = courseLessonMap.Where(x => x.CourseId == courseId).Select(x => x.LessonId).ToHashSet();
            if (lessonsForCourse.Count == 0)
            {
                counts[courseId] = 0;
                continue;
            }

            var assignment = assignments.Single(a => a.CourseId == courseId);
            var completedMembers = members.Count(m =>
                completedByUser.TryGetValue(m.UserId, out var set) && lessonsForCourse.All(id =>
                    set.TryGetValue(id, out var date) && date >= assignment.CreatedAtUtc
                    && date >= m.JoinedAtUtc && date <= (m.RemovedAtUtc ?? nowUtc)));
            counts[courseId] = completedMembers;
        }

        return counts;
    }

    public async Task<bool> TryAcceptInvitationAtomicallyAsync(
        TeamInvitation invitation,
        Team team,
        Guid userId,
        string displayName,
        string email,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var freshInvite = await db.TeamInvitations.FirstOrDefaultAsync(i => i.Id == invitation.Id, ct);
            if (freshInvite is null || !freshInvite.IsUsableAt(nowUtc))
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            var activeCount = await db.TeamMembers.CountAsync(m => m.TeamId == team.Id && m.RemovedAtUtc == null, ct);
            if (activeCount >= team.SeatLimit)
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            var existingMember = await db.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == team.Id && m.UserId == userId, ct);
            if (existingMember is null)
            {
                await db.TeamMembers.AddAsync(TeamMember.Create(team.Id, userId, displayName, email, "Member", nowUtc), ct);
            }
            else if (!existingMember.IsActive)
            {
                existingMember.Reactivate(displayName, email, "Member", nowUtc);
            }
            else
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            freshInvite.MarkAccepted(nowUtc);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return false;
        }
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
