using System.Security.Cryptography;
using System.Text;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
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

public sealed class TeamsHandler(ITeamRepository repository, IClock clock)
{
    public async Task<IReadOnlyList<TeamSummaryDto>> ListMyTeamsAsync(Guid userId, CancellationToken ct = default)
    {
        var items = await repository.ListTeamsForUserAsync(userId, ct);
        return items
            .Select(x => new TeamSummaryDto(
                x.Team.Id,
                x.Team.Name,
                x.Team.TargetLanguage,
                x.Team.SeatLimit,
                x.ActiveMemberCount,
                x.Role,
                x.Team.CreatedAtUtc))
            .ToList();
    }

    public async Task<Outcome<TeamSummaryDto>> CreateTeamAsync(
        Guid ownerUserId,
        string ownerDisplayName,
        string ownerEmail,
        CreateTeamRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
        {
            return (DomainFailure)ValidationFailure.ForField("name", "Team name must be at least 2 characters.");
        }

        if (request.SeatLimit < 1 || request.SeatLimit > 500)
        {
            return (DomainFailure)ValidationFailure.ForField("seatLimit", "Seat limit must be between 1 and 500.");
        }

        var now = clock.UtcNow;
        var team = Team.Create(ownerUserId, request.Name, request.TargetLanguage, request.SeatLimit, null, now);
        var owner = TeamMember.Create(team.Id, ownerUserId, ownerDisplayName, ownerEmail, "Owner", now);

        await repository.AddTeamAsync(team, owner, ct);
        await repository.SaveChangesAsync(ct);

        return new TeamSummaryDto(team.Id, team.Name, team.TargetLanguage, team.SeatLimit, 1, "Owner", team.CreatedAtUtc);
    }

    public async Task<Outcome<TeamInviteCreatedDto>> CreateInviteAsync(
        Guid teamId,
        Guid actingUserId,
        CreateTeamInviteRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
        {
            return (DomainFailure)ValidationFailure.ForField("email", "Please provide a valid email address.");
        }

        var membership = await repository.FindActiveMembershipAsync(teamId, actingUserId, ct);
        if (membership is null || membership.Role is not ("Owner" or "Manager"))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can invite members.");
        }

        var team = await repository.FindTeamAsync(teamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());
        }

        var activeCount = await repository.CountActiveMembersAsync(teamId, ct);
        if (activeCount >= team.SeatLimit)
        {
            return (DomainFailure)new ConflictFailure("TEAM_SEAT_LIMIT", $"Team seat limit ({team.SeatLimit}) reached. Remove a member or upgrade seats first.");
        }

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var tokenHash = HashToken(rawToken);
        var now = clock.UtcNow;
        var ttl = TimeSpan.FromHours(Math.Clamp(request.ExpiresInHours, 1, 168));

        var invite = TeamInvitation.Create(teamId, request.Email, tokenHash, actingUserId, now, ttl);
        await repository.AddInvitationAsync(invite, ct);
        await repository.SaveChangesAsync(ct);

        return new TeamInviteCreatedDto(invite.Id, teamId, invite.Email, rawToken, invite.ExpiresAtUtc);
    }

    public async Task<Outcome<TeamSummaryDto>> AcceptInviteAsync(
        Guid userId,
        string displayName,
        string email,
        AcceptTeamInviteRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return (DomainFailure)ValidationFailure.ForField("token", "Invitation token is required.");
        }

        var tokenHash = HashToken(request.Token.Trim());
        var invite = await repository.FindInvitationByTokenHashAsync(tokenHash, ct);
        if (invite is null)
        {
            return (DomainFailure)new NotFoundFailure("TeamInvitation", "invalid_token");
        }

        var now = clock.UtcNow;
        if (invite.AcceptedAtUtc is not null)
        {
            return (DomainFailure)new ConflictFailure("INVITE_ALREADY_USED", "This invitation link has already been used.");
        }

        if (invite.RevokedAtUtc is not null || invite.ExpiresAtUtc <= now)
        {
            return (DomainFailure)ValidationFailure.ForField("token", "This invitation has expired or been revoked.");
        }

        var team = await repository.FindTeamAsync(invite.TeamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", invite.TeamId.ToString());
        }

        var alreadyActive = await repository.FindActiveMembershipAsync(team.Id, userId, ct);
        if (alreadyActive is not null)
        {
            return (DomainFailure)new ConflictFailure("ALREADY_TEAM_MEMBER", "You are already an active member of this team.");
        }

        var accepted = await repository.TryAcceptInvitationAtomicallyAsync(invite, team, userId, displayName, email, now, ct);
        if (!accepted)
        {
            return (DomainFailure)new ConflictFailure("TEAM_SEAT_LIMIT", $"Team seat limit ({team.SeatLimit}) reached or invitation already claimed.");
        }

        var activeCount = await repository.CountActiveMembersAsync(team.Id, ct);
        return new TeamSummaryDto(team.Id, team.Name, team.TargetLanguage, team.SeatLimit, activeCount, "Member", team.CreatedAtUtc);
    }

    public async Task<Outcome<bool>> RemoveMemberAsync(
        Guid teamId,
        Guid actingUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        var actor = await repository.FindActiveMembershipAsync(teamId, actingUserId, ct);
        if (actor is null || actor.Role is not ("Owner" or "Manager"))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can remove members.");
        }

        var target = await repository.FindActiveMembershipAsync(teamId, targetUserId, ct);
        if (target is null)
        {
            return (DomainFailure)new NotFoundFailure("TeamMember", targetUserId.ToString());
        }

        if (target.Role == "Owner")
        {
            return (DomainFailure)ValidationFailure.ForField("userId", "Cannot remove the team owner.");
        }

        target.Remove(clock.UtcNow);
        await repository.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Outcome<TeamAssignmentDto>> AssignCourseAsync(
        Guid teamId,
        Guid actingUserId,
        AssignTeamCourseRequest request,
        CancellationToken ct = default)
    {
        var actor = await repository.FindActiveMembershipAsync(teamId, actingUserId, ct);
        if (actor is null || actor.Role is not ("Owner" or "Manager"))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can assign courses.");
        }

        if (!await repository.CourseExistsAsync(request.CourseId, ct))
        {
            return (DomainFailure)new NotFoundFailure("Course", request.CourseId.ToString());
        }

        var existing = await repository.FindAssignmentAsync(teamId, request.CourseId, ct);
        if (existing is null)
        {
            existing = TeamCourseAssignment.Create(teamId, request.CourseId, request.DueAtUtc, actingUserId, clock.UtcNow);
            await repository.AddAssignmentAsync(existing, ct);
        }
        else
        {
            existing.UpdateDueDate(request.DueAtUtc);
        }

        await repository.SaveChangesAsync(ct);
        var info = await repository.GetCoursesInfoAsync([request.CourseId], ct);
        var course = info.TryGetValue(request.CourseId, out var c)
            ? c
            : new CourseBasicInfo(request.CourseId, "Course", "A1");
        var activeCount = await repository.CountActiveMembersAsync(teamId, ct);

        return new TeamAssignmentDto(existing.Id, course.Id, course.Title, course.LevelCode, existing.DueAtUtc, 0, activeCount);
    }

    public async Task<Outcome<TeamProgressDto>> GetTeamProgressAsync(
        Guid teamId,
        Guid requestingUserId,
        CancellationToken ct = default)
    {
        var actor = await repository.FindActiveMembershipAsync(teamId, requestingUserId, ct);
        if (actor is null)
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "You do not have active membership in this team.");
        }

        var team = await repository.FindTeamAsync(teamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());
        }

        var now = clock.UtcNow;
        var members = await repository.ListActiveMembersAsync(teamId, ct);
        var activityByUser = await repository.ComputeMembershipBoundedActivityAsync(members, team.TargetLanguage, now, ct);
        var assignments = await repository.ListAssignmentsAsync(teamId, ct);
        var courseIds = assignments.Select(a => a.CourseId).Distinct().ToList();
        var courseMap = await repository.GetCoursesInfoAsync(courseIds, ct);
        var completionMap = await repository.CountCourseCompletionsByMembersAsync(courseIds, members, now, ct);

        var memberDtos = members
            .Select(m =>
            {
                var slice = activityByUser.TryGetValue(m.UserId, out var s)
                    ? s
                    : new MemberActivitySlice(m.UserId, 0, 0);
                return new TeamMemberDto(m.UserId, m.DisplayName, m.Email, m.Role, m.JoinedAtUtc, slice.PeriodXp, slice.CompletedLessons);
            })
            .OrderByDescending(m => m.PeriodXp)
            .ThenBy(m => m.JoinedAtUtc)
            .ToList();

        var assignmentDtos = assignments
            .Select(a =>
            {
                var info = courseMap.TryGetValue(a.CourseId, out var ci)
                    ? ci
                    : new CourseBasicInfo(a.CourseId, "Course", "A1");
                var completed = completionMap.TryGetValue(a.CourseId, out var cnt) ? cnt : 0;
                return new TeamAssignmentDto(a.Id, a.CourseId, info.Title, info.LevelCode, a.DueAtUtc, completed, members.Count);
            })
            .ToList();

        var summary = new TeamSummaryDto(team.Id, team.Name, team.TargetLanguage, team.SeatLimit, members.Count, actor.Role, team.CreatedAtUtc);
        return new TeamProgressDto(
            summary,
            memberDtos,
            assignmentDtos,
            memberDtos.Sum(m => m.PeriodXp),
            memberDtos.Sum(m => m.CompletedLessons));
    }

    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
