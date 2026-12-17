using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Teams;

namespace LangLab.Content.Application.Teams;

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

        if (!await repository.CourseExistsAsync(request.CourseId, teamId, ct))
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
}
