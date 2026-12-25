using LangLab.Community.Domain.Teams;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Community.Application.Features.Teams.TeamInviteToken;

namespace LangLab.Community.Application.Features.Teams;

public sealed class AcceptInviteCommandHandler(
    ITeamRepository repository,
    IClock clock,
    TeamWriteAccess access)
{
    public async Task<Outcome<TeamSummaryDto>> HandleAsync(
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

        if (!string.Equals(invite.Email, email.Trim(), StringComparison.OrdinalIgnoreCase))
            return (DomainFailure)new ForbiddenFailure("TEAM_INVITE_RECIPIENT", "Sign in with the invited email address.");

        var team = await repository.FindTeamAsync(invite.TeamId, ct);
        if (team is null)
        {
            return (DomainFailure)new NotFoundFailure("Team", invite.TeamId.ToString());
        }

        if (await access.IsReadOnlyAsync(team, ct))
            return (DomainFailure)TeamWriteAccess.ReadOnly();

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
        return new TeamSummaryDto(team.Id, team.Name, team.TargetLanguage, team.SeatLimit, activeCount, TeamRoles.Member, team.CreatedAtUtc);
    }
}
