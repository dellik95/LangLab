using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Teams;

public sealed class GetTeamProgressQueryHandler(
    ITeamRepository repository,
    IClock clock,
    TeamWriteAccess access)
{
    public async Task<Outcome<TeamProgressDto>> HandleAsync(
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
        var completionMap = await repository.CountCourseCompletionsByMembersAsync(assignments, members, now, ct);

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
            memberDtos.Sum(m => m.CompletedLessons),
            await access.IsReadOnlyAsync(team, ct));
    }
}
