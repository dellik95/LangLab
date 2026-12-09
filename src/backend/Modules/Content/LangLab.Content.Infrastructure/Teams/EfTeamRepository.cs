using System.Data;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Teams;
using LangLab.Content.Domain.Teams;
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

    public Task<bool> CourseExistsAsync(Guid courseId, CancellationToken ct) =>
        db.Courses.AsNoTracking().AnyAsync(c => c.Id == courseId, ct);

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
        IReadOnlyCollection<Guid> courseIds,
        IReadOnlyList<TeamMember> members,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        if (courseIds.Count == 0 || members.Count == 0) return new Dictionary<Guid, int>();

        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var courseLessonMap = await db.Modules
            .AsNoTracking()
            .Where(m => courseIds.Contains(m.CourseId))
            .SelectMany(m => m.Lessons.Select(l => new { m.CourseId, LessonId = l.Id }))
            .ToListAsync(ct);

        var allLessonIds = courseLessonMap.Select(x => x.LessonId).Distinct().ToList();
        if (allLessonIds.Count == 0) return new Dictionary<Guid, int>();

        var completed = await db.LessonProgresses
            .AsNoTracking()
            .Where(p => userIds.Contains(p.UserId) && allLessonIds.Contains(p.LessonId) && p.IsCompleted)
            .Select(p => new { p.UserId, p.LessonId })
            .ToListAsync(ct);

        var completedByUser = completed
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.LessonId).ToHashSet());

        var counts = new Dictionary<Guid, int>();
        foreach (var courseId in courseIds)
        {
            var lessonsForCourse = courseLessonMap.Where(x => x.CourseId == courseId).Select(x => x.LessonId).ToHashSet();
            if (lessonsForCourse.Count == 0)
            {
                counts[courseId] = 0;
                continue;
            }

            var completedMembers = members.Count(m =>
                completedByUser.TryGetValue(m.UserId, out var set) && lessonsForCourse.IsSubsetOf(set));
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
