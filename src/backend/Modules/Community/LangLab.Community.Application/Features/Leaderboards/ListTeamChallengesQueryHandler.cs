using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Community.Application.Features.Teams;

namespace LangLab.Community.Application.Features.Leaderboards;

public sealed class ListTeamChallengesQueryHandler(
    ILeaderboardRepository repository,
    ITeamRepository teamRepository,
    IClock clock)
{
    public async Task<Outcome<IReadOnlyList<GroupChallengeDto>>> HandleAsync(
        Guid teamId,
        Guid requestingUserId,
        CancellationToken ct = default)
    {
        var member = await teamRepository.FindActiveMembershipAsync(teamId, requestingUserId, ct);
        if (member is null)
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only active team members can view team challenges.");
        }

        var team = await teamRepository.FindTeamAsync(teamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());
        }

        var now = clock.UtcNow;
        var challenges = await repository.ListTeamChallengesAsync(teamId, ct);
        var results = new List<GroupChallengeDto>(challenges.Count);

        foreach (var ch in challenges)
        {
            var currentVal = await repository.ComputeTeamChallengeProgressAsync(teamId, ch.Metric, team.TargetLanguage, ch.FromUtc, ch.ToUtc, ct);
            var pct = Math.Clamp((int)Math.Round((double)currentVal / Math.Max(1, ch.TargetValue) * 100), 0, 100);
            results.Add(new GroupChallengeDto(
                ch.Id,
                ch.TeamId,
                ch.Title,
                ch.Metric,
                ch.FromUtc,
                ch.ToUtc,
                ch.TargetValue,
                currentVal,
                pct,
                ch.FromUtc <= now && now <= ch.ToUtc));
        }

        return results;
    }
}
