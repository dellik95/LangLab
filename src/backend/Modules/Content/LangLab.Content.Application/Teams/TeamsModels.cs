using LangLab.Content.Domain.Teams;

namespace LangLab.Content.Application.Teams;

public sealed record CreateTeamRequest(
    string Name,
    string TargetLanguage = "es",
    int SeatLimit = 10);

public sealed record CreateTeamInviteRequest(
    string Email,
    int ExpiresInHours = 72);

public sealed record AcceptTeamInviteRequest(string Token);

public sealed record AssignTeamCourseRequest(
    Guid CourseId,
    DateTimeOffset? DueAtUtc = null);

public sealed record TeamSummaryDto(
    Guid Id,
    string Name,
    string TargetLanguage,
    int SeatLimit,
    int ActiveMemberCount,
    string MyRole,
    DateTimeOffset CreatedAtUtc);

public sealed record TeamMemberDto(
    Guid UserId,
    string DisplayName,
    string Email,
    string Role,
    DateTimeOffset JoinedAtUtc,
    int PeriodXp,
    int CompletedLessons);

public sealed record TeamInviteCreatedDto(
    Guid InvitationId,
    Guid TeamId,
    string Email,
    string RawToken,
    DateTimeOffset ExpiresAtUtc);

public sealed record TeamAssignmentDto(
    Guid Id,
    Guid CourseId,
    string CourseTitle,
    string LevelCode,
    DateTimeOffset? DueAtUtc,
    int AssignedMembersCompleted,
    int TotalActiveMembers);

public sealed record TeamProgressDto(
    TeamSummaryDto Team,
    IReadOnlyList<TeamMemberDto> Members,
    IReadOnlyList<TeamAssignmentDto> Assignments,
    int TotalPeriodXp,
    int TotalCompletedLessons);

public sealed record MemberActivitySlice(
    Guid UserId,
    int PeriodXp,
    int CompletedLessons);

public sealed record CourseBasicInfo(Guid Id, string Title, string LevelCode);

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
    Task<IReadOnlyDictionary<Guid, CourseBasicInfo>> GetCoursesInfoAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct);
    Task<bool> CourseExistsAsync(Guid courseId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, MemberActivitySlice>> ComputeMembershipBoundedActivityAsync(
        IReadOnlyList<TeamMember> members,
        string targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsByMembersAsync(
        IReadOnlyCollection<Guid> courseIds,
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
