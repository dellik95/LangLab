using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Placement.PlacementAssessment;

namespace LangLab.Content.Application.Placement;

public sealed class StartOrResumePlacementAttemptCommandHandler(
    IPlacementRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<PlacementAttemptDto> HandleAsync(
        Guid userId,
        StartPlacementAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(request.TargetLanguage));
        var locale = NormalizeLocale(request.InstructionLocale);
        var nowUtc = _timeProvider.GetUtcNow();

        var existing = await repository.FindLatestActiveAsync(userId, lang, cancellationToken);
        if (existing is not null)
        {
            if (request.ForceRestart)
            {
                existing.Abandon();
            }
            else
            {
                return MapDto(existing);
            }
        }

        var attempt = PlacementAttempt.Create(userId, lang, locale, totalPlannedQuestions: MixedBank.Length, nowUtc);
        await repository.AddAsync(attempt, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(attempt);
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
}
