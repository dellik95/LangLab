
namespace LangLab.Community.Application.Features.Teams;

public sealed class ListMyTeamsQueryHandler(ITeamRepository repository)
{
    public async Task<IReadOnlyList<TeamSummaryDto>> HandleAsync(Guid userId, CancellationToken ct = default)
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
}
