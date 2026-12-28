using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Community.Domain.Teams;

namespace LangLab.Community.Application.Features.Teams;

public sealed class CreateTeamCommandHandler(
    ITeamRepository repository,
    IClock clock)
{
    public async Task<Outcome<TeamSummaryDto>> HandleAsync(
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
        var owner = TeamMember.Create(team.Id, ownerUserId, ownerDisplayName, ownerEmail, TeamRoles.Owner, now);

        await repository.AddTeamAsync(team, owner, ct);
        await repository.SaveChangesAsync(ct);

        return new TeamSummaryDto(team.Id, team.Name, team.TargetLanguage, team.SeatLimit, 1, TeamRoles.Owner, team.CreatedAtUtc);
    }
}
