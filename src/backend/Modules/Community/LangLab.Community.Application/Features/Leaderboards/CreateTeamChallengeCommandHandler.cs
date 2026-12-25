using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Community.Application.Features.Teams;
using LangLab.Community.Domain.Leaderboards;

namespace LangLab.Community.Application.Features.Leaderboards;

public sealed class CreateTeamChallengeCommandHandler(
    ILeaderboardRepository repository,
    ITeamRepository teamRepository,
    IClock clock,
    TeamWriteAccess access)
{
    public async Task<Outcome<GroupChallengeDto>> HandleAsync(
        Guid teamId,
        Guid actingUserId,
        CreateGroupChallengeRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length < 3)
        {
            return (DomainFailure)ValidationFailure.ForField("title", "Challenge title must be at least 3 characters.");
        }

        var member = await teamRepository.FindActiveMembershipAsync(teamId, actingUserId, ct);
        if (member is null || member.Role is not ("Owner" or "Manager"))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can create group challenges.");
        }

        var team = await teamRepository.FindTeamAsync(teamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());
        }

        if (await access.IsReadOnlyAsync(team, ct))
            return (DomainFailure)TeamWriteAccess.ReadOnly();

        var now = clock.UtcNow;
        var duration = Math.Clamp(request.DurationDays, 1, 60);
        var challenge = GroupChallenge.Create(
            teamId,
            request.Title,
            request.Metric,
            now,
            now.AddDays(duration),
            request.TargetValue,
            actingUserId,
            now);

        await repository.AddChallengeAsync(challenge, ct);
        await repository.SaveChangesAsync(ct);

        var currentVal = await repository.ComputeTeamChallengeProgressAsync(teamId, challenge.Metric, team.TargetLanguage, challenge.FromUtc, challenge.ToUtc, ct);
        var pct = Math.Clamp((int)Math.Round((double)currentVal / Math.Max(1, challenge.TargetValue) * 100), 0, 100);

        return new GroupChallengeDto(
            challenge.Id,
            challenge.TeamId,
            challenge.Title,
            challenge.Metric,
            challenge.FromUtc,
            challenge.ToUtc,
            challenge.TargetValue,
            currentVal,
            pct,
            true);
    }
}
