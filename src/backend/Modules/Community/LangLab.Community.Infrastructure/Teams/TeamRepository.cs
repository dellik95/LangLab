using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Community.Application.Features.Teams;
using LangLab.Community.Domain.Teams;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Community.Infrastructure.Teams;

public sealed class TeamRepository(
    CommunityDbContext db,
    ILearningMetricsReader? learningMetrics = null) : ITeamRepository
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
            .Select(t => (t, roleMap.GetValueOrDefault(t.Id, TeamRoles.Member), counts.GetValueOrDefault(t.Id, 0)))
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
        string targetLanguage,
        CancellationToken ct)
    {
        if (courseIds.Count == 0 || learningMetrics is null)
            return new Dictionary<Guid, CourseBasicInfo>();

        var courses = await learningMetrics.GetPublishedCoursesAsync(courseIds, targetLanguage, ct);
        return courses.ToDictionary(kv => kv.Key, kv => new CourseBasicInfo(kv.Value.Id, kv.Value.Title, kv.Value.LevelCode));
    }

    public async Task<IReadOnlyDictionary<Guid, MemberActivitySlice>> ComputeMembershipBoundedActivityAsync(
        IReadOnlyList<TeamMember> members,
        string targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        if (members.Count == 0 || learningMetrics is null)
            return new Dictionary<Guid, MemberActivitySlice>();

        var windows = members.Select(m => new MemberWindow(m.UserId, m.JoinedAtUtc, m.RemovedAtUtc)).ToArray();
        var activity = await learningMetrics.ComputeMemberActivityAsync(windows, targetLanguage, nowUtc, ct);
        return activity.ToDictionary(kv => kv.Key, kv => new MemberActivitySlice(kv.Value.UserId, kv.Value.Xp, kv.Value.CompletedLessons));
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsByMembersAsync(
        IReadOnlyList<TeamCourseAssignment> assignments,
        IReadOnlyList<TeamMember> members,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        if (assignments.Count == 0 || members.Count == 0 || learningMetrics is null)
            return new Dictionary<Guid, int>();

        var assignmentWindows = assignments.Select(a => new CourseAssignmentWindow(a.CourseId, a.CreatedAtUtc)).ToArray();
        var memberWindows = members.Select(m => new MemberWindow(m.UserId, m.JoinedAtUtc, m.RemovedAtUtc)).ToArray();
        return await learningMetrics.CountCourseCompletionsAsync(assignmentWindows, memberWindows, nowUtc, ct);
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
        if (invitation.TeamId != team.Id || !invitation.IsUsableAt(nowUtc)) return false;
        var activeCount = await CountActiveMembersAsync(team.Id, ct);
        if (activeCount >= team.SeatLimit) return false;

        var existing = await db.TeamMembers
            .Where(m => m.TeamId == team.Id && m.UserId == userId)
            .OrderByDescending(m => m.JoinedAtUtc)
            .FirstOrDefaultAsync(ct);
        if (existing is { IsActive: true }) return false;
        if (existing is null)
            db.TeamMembers.Add(TeamMember.Create(team.Id, userId, displayName, email, TeamRoles.Member, nowUtc));
        else
            existing.Reactivate(displayName, email, TeamRoles.Member, nowUtc);

        invitation.MarkAccepted(nowUtc);
        // Include the capacity row in the same commit, even if its limit is unchanged.
        // SQL Server advances RowVersion, so two snapshots cannot both spend the final seat.
        db.Entry(team).Property(t => t.SeatLimit).IsModified = true;
        return await TrySaveTeamAsync(ct);
    }

    public async Task<bool> TrySaveTeamAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
