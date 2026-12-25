using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Community.Domain.Teams;

namespace LangLab.Community.Application.Features.Teams;

public sealed class AssignCourseCommandHandler(
    ITeamRepository repository,
    IClock clock,
    TeamWriteAccess access)
{
    public async Task<Outcome<TeamAssignmentDto>> HandleAsync(
        Guid teamId,
        Guid actingUserId,
        AssignTeamCourseRequest request,
        CancellationToken ct = default)
    {
        var actor = await repository.FindActiveMembershipAsync(teamId, actingUserId, ct);
        if (actor is null || actor.Role is not (TeamRoles.Owner or TeamRoles.Manager))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can assign courses.");
        }

        var team = await repository.FindTeamAsync(teamId, ct);
        if (team is null)
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());

        if (await access.IsReadOnlyAsync(team, ct))
            return (DomainFailure)TeamWriteAccess.ReadOnly();

        var courses = await repository.GetCoursesInfoAsync([request.CourseId], team.TargetLanguage, ct);
        if (!courses.TryGetValue(request.CourseId, out var course))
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

        if (!await repository.TrySaveTeamAsync(ct))
            return (DomainFailure)new ConflictFailure("TEAM_ASSIGNMENT_CHANGED", "Assignment changed. Reload the team.");

        var members = await repository.ListActiveMembersAsync(teamId, ct);
        var counts = await repository.CountCourseCompletionsByMembersAsync([existing], members, clock.UtcNow, ct);
        return new TeamAssignmentDto(existing.Id, course.Id, course.Title, course.LevelCode, existing.DueAtUtc,
            counts.GetValueOrDefault(course.Id), members.Count);
    }
}
