using System.Security.Cryptography;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Teams;
using static LangLab.Content.Application.Teams.TeamInviteToken;

namespace LangLab.Content.Application.Teams;

public sealed class CreateInviteCommandHandler(
    ITeamRepository repository,
    IClock clock,
    TeamWriteAccess access)
{
    public async Task<Outcome<TeamInviteCreatedDto>> HandleAsync(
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
        if (membership is null || membership.Role is not (TeamRoles.Owner or TeamRoles.Manager))
        {
            return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "Only team owners or managers can invite members.");
        }

        var team = await repository.FindTeamAsync(teamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", teamId.ToString());
        }

        if (await access.IsReadOnlyAsync(team, ct))
            return (DomainFailure)TeamWriteAccess.ReadOnly();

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
}
