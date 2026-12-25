using static LangLab.Community.Application.Features.Leaderboards.LeaderboardsRules;

namespace LangLab.Community.Application.Features.Leaderboards;

public sealed class GetLeaderboardPreferenceQueryHandler(ILeaderboardRepository repository)
{
    public async Task<LeaderboardPreferenceDto> HandleAsync(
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
}
