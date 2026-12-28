using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Community.Domain.Leaderboards;
using static LangLab.Community.Application.Features.Leaderboards.LeaderboardsRules;

namespace LangLab.Community.Application.Features.Leaderboards;

public sealed class UpdatePreferenceCommandHandler(
    ILeaderboardRepository repository,
    IClock clock)
{
    public async Task<Outcome<LeaderboardPreferenceDto>> HandleAsync(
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
}
