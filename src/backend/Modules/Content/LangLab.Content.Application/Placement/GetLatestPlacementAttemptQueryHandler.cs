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
        if (LanguageCode.Create(targetLanguage).Value is not LanguageCode lang) return null;
        var attempt = await repository.FindLatestAsync(userId, lang, cancellationToken);
        return attempt is null ? null : ForAttempt(attempt)?.MapDto(attempt);
    }
}
