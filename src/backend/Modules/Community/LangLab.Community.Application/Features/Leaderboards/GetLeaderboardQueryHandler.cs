using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Community.Application.Features.Teams;
using static LangLab.Community.Application.Features.Leaderboards.LeaderboardsRules;

namespace LangLab.Community.Application.Features.Leaderboards;

public sealed class GetLeaderboardQueryHandler(
    ILeaderboardRepository repository,
    ITeamRepository teamRepository,
    IClock clock)
{
    public async Task<Outcome<LeaderboardResponseDto>> HandleAsync(
        Guid currentUserId,
        string period,
        string scope,
        string targetLanguage,
        Guid? teamId,
        CancellationToken ct = default)
    {
        var lang = NormalizeLanguage(targetLanguage);
        var normalizedPeriod = string.Equals(period, "monthly", StringComparison.OrdinalIgnoreCase) ? "monthly" : "weekly";
        var normalizedScope = string.Equals(scope, "team", StringComparison.OrdinalIgnoreCase) ? "team" : "global";

        Guid? activeTeam = null;
        DateTimeOffset? joined = null;
        if (normalizedScope == "team")
        {
            if (teamId is null)
            {
                return (DomainFailure)ValidationFailure.ForField("teamId", "teamId is required when scope is 'team'.");
            }

            var member = await teamRepository.FindActiveMembershipAsync(teamId.Value, currentUserId, ct);
            if (member is null)
            {
                return (DomainFailure)new ForbiddenFailure("TEAM_FORBIDDEN", "You must be an active member of this team to view its leaderboard.");
            }

            activeTeam = teamId;
            joined = member.JoinedAtUtc;
        }

        var now = clock.UtcNow;
        var (fromUtc, toUtc) = ComputePeriodWindow(normalizedPeriod, now);

        var pref = await repository.FindPreferenceAsync(currentUserId, lang, ct);
        var isOptedIn = pref?.IsOptedIn ?? false;

        const int leaderboardSize = 50;
        var rawRows = await repository.QueryOptedInPeriodXpAsync(lang, fromUtc, toUtc, activeTeam, ct);

        // Deterministic tie-breaker: PeriodXp DESC -> FirstEarnedAtUtc ASC -> UserId ASC (#53 [X04])
        var ordered = rawRows
            .OrderByDescending(r => r.PeriodXp)
            .ThenBy(r => r.FirstEarnedAtUtc)
            .ThenBy(r => r.UserId)
            .Take(leaderboardSize)
            .Select((r, idx) => new LeaderboardRowDto(
                Rank: idx + 1,
                UserId: r.UserId,
                PublicAlias: r.PublicAlias,
                PeriodXp: r.PeriodXp,
                League: ResolveLeague(r.PeriodXp),
                IsCurrentUser: r.UserId == currentUserId,
                FirstEarnedAtUtc: r.FirstEarnedAtUtc))
            .ToList();

        var myXp = await repository.GetUserPeriodXpAsync(currentUserId, lang, joined > fromUtc ? joined.Value : fromUtc, toUtc, ct);
        var myRow = ordered.FirstOrDefault(r => r.IsCurrentUser);

        return new LeaderboardResponseDto(
            normalizedPeriod,
            normalizedScope,
            lang,
            fromUtc,
            toUtc,
            isOptedIn,
            ResolveLeague(myXp),
            myRow?.Rank,
            ordered);
    }
}
