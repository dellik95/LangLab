using LangLab.Community.Domain.Teams;

namespace LangLab.Community.Application.Features.Teams;

public interface ITeamRepository
{
    Task<IReadOnlyList<(Team Team, string Role, int ActiveMemberCount)>> ListTeamsForUserAsync(Guid userId, CancellationToken ct);
    Task<Team?> FindTeamAsync(Guid teamId, CancellationToken ct);
    Task<TeamMember?> FindActiveMembershipAsync(Guid teamId, Guid userId, CancellationToken ct);
    Task<TeamMember?> FindAnyMembershipAsync(Guid teamId, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<TeamMember>> ListActiveMembersAsync(Guid teamId, CancellationToken ct);
    Task<int> CountActiveMembersAsync(Guid teamId, CancellationToken ct);
    Task AddTeamAsync(Team team, TeamMember ownerMember, CancellationToken ct);
    Task AddInvitationAsync(TeamInvitation invitation, CancellationToken ct);
    Task<TeamInvitation?> FindInvitationByTokenHashAsync(string tokenHash, CancellationToken ct);
    Task AddMemberAsync(TeamMember member, CancellationToken ct);
    Task<TeamCourseAssignment?> FindAssignmentAsync(Guid teamId, Guid courseId, CancellationToken ct);
    Task AddAssignmentAsync(TeamCourseAssignment assignment, CancellationToken ct);
    Task<IReadOnlyList<TeamCourseAssignment>> ListAssignmentsAsync(Guid teamId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, CourseBasicInfo>> GetCoursesInfoAsync(IReadOnlyCollection<Guid> courseIds, string targetLanguage, CancellationToken ct);
    Task<bool> TrySaveTeamAsync(CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, MemberActivitySlice>> ComputeMembershipBoundedActivityAsync(
        IReadOnlyList<TeamMember> members,
        string targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsByMembersAsync(
        IReadOnlyList<TeamCourseAssignment> assignments,
        IReadOnlyList<TeamMember> members,
        DateTimeOffset nowUtc,
        CancellationToken ct);
    Task<bool> TryAcceptInvitationAtomicallyAsync(
        TeamInvitation invitation,
        Team team,
        Guid userId,
        string displayName,
        string email,
        DateTimeOffset nowUtc,
        CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
