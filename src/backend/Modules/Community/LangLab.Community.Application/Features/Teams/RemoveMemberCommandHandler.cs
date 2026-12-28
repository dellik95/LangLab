using LangLab.Community.Domain.Teams;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Community.Application.Features.Teams;

public sealed class RemoveMemberCommandHandler(
    ITeamRepository repository,
    IClock clock,
    TeamWriteAccess access)
{
    public async Task<Outcome<bool>> HandleAsync(
        Guid teamId,
        Guid actingUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        var actor = await repository.FindActiveMembershipAsync(teamId, actingUserId, ct);
        if (actor is null || actor.Role is not (TeamRoles.Owner or TeamRoles.Manager))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can remove members.");
        }

        var team = await repository.FindTeamAsync(teamId, ct);
        if (team is null)
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());

        if (await access.IsReadOnlyAsync(team, ct))
            return (DomainFailure)TeamWriteAccess.ReadOnly();

        var target = await repository.FindActiveMembershipAsync(teamId, targetUserId, ct);
        if (target is null)
        {
            return (DomainFailure)new NotFoundFailure("TeamMember", targetUserId.ToString());
        }

        if (target.Role == TeamRoles.Owner)
        {
            return (DomainFailure)ValidationFailure.ForField("userId", "Cannot remove the team owner.");
        }

        target.Remove(clock.UtcNow);
        await repository.SaveChangesAsync(ct);
        return true;
    }
}
