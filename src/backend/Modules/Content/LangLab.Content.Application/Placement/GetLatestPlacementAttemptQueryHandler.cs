using LangLab.BuildingBlocks.Domain.ValueObjects;
using static LangLab.Content.Application.Placement.PlacementAssessment;

namespace LangLab.Content.Application.Placement;

public sealed class GetLatestPlacementAttemptQueryHandler(IPlacementRepository repository)
{
    public async Task<PlacementAttemptDto?> HandleAsync(
        Guid userId,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var attempt = await repository.FindLatestAsync(userId, lang, cancellationToken);
        return attempt is null ? null : ForAttempt(attempt)?.MapDto(attempt);
    }
}
