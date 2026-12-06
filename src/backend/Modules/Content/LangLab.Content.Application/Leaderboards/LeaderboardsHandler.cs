using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Teams;
using LangLab.Content.Domain.Leaderboards;

namespace LangLab.Content.Application.Leaderboards;

public sealed record LeaderboardPreferenceDto(
    string TargetLanguage,
    bool IsOptedIn,
    string PublicAlias,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateLeaderboardPreferenceRequest(
    string TargetLanguage,
    bool IsOptedIn,
    string PublicAlias);

public sealed record LeaderboardRowDto(
    int Rank,
    Guid UserId,
    string PublicAlias,
    int PeriodXp,
    string League,
    bool IsCurrentUser,
    DateTimeOffset FirstEarnedAtUtc);

public sealed record LeaderboardResponseDto(
    string Period,
    string Scope,
    string TargetLanguage,
    DateTimeOffset PeriodStartUtc,
    DateTimeOffset PeriodEndUtc,
    bool IsCurrentUserOptedIn,
    string CurrentUserLeague,
    int? CurrentUserRank,
    IReadOnlyList<LeaderboardRowDto> Entries);

public sealed record CreateGroupChallengeRequest(
    string Title,
    string Metric,
    int TargetValue,
    int DurationDays = 7);

public sealed record GroupChallengeDto(
    Guid Id,
    Guid TeamId,
    string Title,
    string Metric,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int TargetValue,
    int CurrentValue,
    int ProgressPercent,
    bool IsActive);

public sealed record UserPeriodXpRow(
    Guid UserId,
    string PublicAlias,
    int PeriodXp,
    DateTimeOffset FirstEarnedAtUtc);

public interface ILeaderboardRepository
{
    Task<LeaderboardOptIn?> FindPreferenceAsync(Guid userId, string targetLanguage, CancellationToken ct);
    Task AddPreferenceAsync(LeaderboardOptIn preference, CancellationToken ct);
    Task<IReadOnlyList<UserPeriodXpRow>> QueryOptedInPeriodXpAsync(
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        IReadOnlyCollection<Guid>? restrictToUserIds,
        CancellationToken ct);
    Task<int> GetUserPeriodXpAsync(Guid userId, string targetLanguage, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
    Task<IReadOnlyList<GroupChallenge>> ListTeamChallengesAsync(Guid teamId, CancellationToken ct);
    Task AddChallengeAsync(GroupChallenge challenge, CancellationToken ct);
    Task<int> ComputeTeamChallengeProgressAsync(
        Guid teamId,
        string metric,
        string targetLanguage,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}

public sealed class LeaderboardsHandler(
    ILeaderboardRepository repository,
    ITeamRepository teamRepository,
    IClock clock)
{
    public async Task<LeaderboardPreferenceDto> GetPreferenceAsync(
        Guid userId,
        string targetLanguage,
        string defaultAlias,
        CancellationToken ct = default)
    {
        var lang = NormalizeLanguage(targetLanguage);
        var existing = await repository.FindPreferenceAsync(userId, lang, ct);
        if (existing is null)
        {
            // Default is strictly OPT-OUT (false) until learner explicitly consents (#53 [X04])
            return new LeaderboardPreferenceDto(lang, false, SanitizeAlias(defaultAlias), null);
        }

        return new LeaderboardPreferenceDto(existing.TargetLanguage, existing.IsOptedIn, existing.PublicAlias, existing.UpdatedAtUtc);
    }

    public async Task<Outcome<LeaderboardPreferenceDto>> UpdatePreferenceAsync(
        Guid userId,
        UpdateLeaderboardPreferenceRequest request,
        CancellationToken ct = default)
    {
        var lang = NormalizeLanguage(request.TargetLanguage);
        var alias = SanitizeAlias(request.PublicAlias);
        if (request.IsOptedIn && alias.Length < 2)
        {
            return (DomainFailure)ValidationFailure.ForField("publicAlias", "Public alias must be at least 2 characters when opting in.");
        }

        var now = clock.UtcNow;
        var existing = await repository.FindPreferenceAsync(userId, lang, ct);
        if (existing is null)
        {
            existing = LeaderboardOptIn.Create(userId, lang, request.IsOptedIn, alias, now);
            await repository.AddPreferenceAsync(existing, ct);
        }
        else
        {
            existing.Update(request.IsOptedIn, alias, now);
        }

        await repository.SaveChangesAsync(ct);
        return new LeaderboardPreferenceDto(existing.TargetLanguage, existing.IsOptedIn, existing.PublicAlias, existing.UpdatedAtUtc);
    }

    public async Task<Outcome<LeaderboardResponseDto>> GetLeaderboardAsync(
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

        IReadOnlyCollection<Guid>? restrictToUsers = null;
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

            var teamMembers = await teamRepository.ListActiveMembersAsync(teamId.Value, ct);
            restrictToUsers = teamMembers.Select(m => m.UserId).ToList();
        }

        var now = clock.UtcNow;
        var (fromUtc, toUtc) = ComputePeriodWindow(normalizedPeriod, now);

        var pref = await repository.FindPreferenceAsync(currentUserId, lang, ct);
        var isOptedIn = pref?.IsOptedIn ?? false;

        var rawRows = await repository.QueryOptedInPeriodXpAsync(lang, fromUtc, toUtc, restrictToUsers, ct);

        // Deterministic tie-breaker: PeriodXp DESC -> FirstEarnedAtUtc ASC -> UserId ASC (#53 [X04])
        var ordered = rawRows
            .OrderByDescending(r => r.PeriodXp)
            .ThenBy(r => r.FirstEarnedAtUtc)
            .ThenBy(r => r.UserId)
            .Take(50)
            .Select((r, idx) => new LeaderboardRowDto(
                Rank: idx + 1,
                UserId: r.UserId,
                PublicAlias: r.PublicAlias,
                PeriodXp: r.PeriodXp,
                League: ResolveLeague(r.PeriodXp),
                IsCurrentUser: r.UserId == currentUserId,
                FirstEarnedAtUtc: r.FirstEarnedAtUtc))
            .ToList();

        var myXp = await repository.GetUserPeriodXpAsync(currentUserId, lang, fromUtc, toUtc, ct);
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

    public async Task<Outcome<IReadOnlyList<GroupChallengeDto>>> ListTeamChallengesAsync(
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

    public async Task<Outcome<GroupChallengeDto>> CreateTeamChallengeAsync(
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

    public static string ResolveLeague(int periodXp) => periodXp switch
    {
        >= 1500 => "Diamond",
        >= 800 => "Sapphire",
        >= 400 => "Gold",
        >= 150 => "Silver",
        _ => "Bronze"
    };

    public static (DateTimeOffset FromUtc, DateTimeOffset ToUtc) ComputePeriodWindow(string period, DateTimeOffset nowUtc)
    {
        if (period == "monthly")
        {
            var monthStart = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
            return (monthStart, monthStart.AddMonths(1));
        }

        var diff = ((int)nowUtc.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var weekStart = new DateTimeOffset(nowUtc.UtcDateTime.Date.AddDays(-diff), TimeSpan.Zero);
        return (weekStart, weekStart.AddDays(7));
    }

    private static string NormalizeLanguage(string? targetLanguage) =>
        string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();

    private static string SanitizeAlias(string? alias)
    {
        var trimmed = (alias ?? string.Empty).Trim();
        return trimmed.Length > 40 ? trimmed[..40] : trimmed;
    }
}
