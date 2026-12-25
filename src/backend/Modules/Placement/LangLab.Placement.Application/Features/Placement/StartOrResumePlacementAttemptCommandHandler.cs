using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Domain.Entities;
using static LangLab.Placement.Application.Features.Placement.PlacementAssessment;

namespace LangLab.Placement.Application.Features.Placement;

public sealed class StartOrResumePlacementAttemptCommandHandler(
    IPlacementRepository repository,
    ILanguageRegistryReader languageRegistry,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<PlacementAttemptDto>> HandleAsync(
        Guid userId,
        StartPlacementAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        var parsed = LanguageCode.Create(request.TargetLanguage);
        if (parsed.Value is DomainFailure codeFailure) return codeFailure;
        var code = (LanguageCode)parsed.Value;

        var profile = await languageRegistry.FindActiveByCodeAsync(code.Value, cancellationToken);
        if (profile is null || !profile.IsEnabled)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.TargetLanguage,
                $"Target language '{code.Value}' is not supported or is disabled.",
                PlacementErrorCodes.LanguageDisabled);
        }

        var assessment = Latest(profile.Code, profile.LevelScale);
        if (assessment is null)
            return (DomainFailure)ValidationFailure.ForField("targetLanguage", "No placement bank for this language and level scale.");

        var lang = LanguageCode.FromTrusted(profile.Code);
        var locale = NormalizeLocale(request.InstructionLocale);
        var nowUtc = _timeProvider.GetUtcNow();

        var existing = await repository.FindLatestActiveAsync(userId, lang, cancellationToken);
        if (existing is not null)
        {
            if (request.ForceRestart || ForAttempt(existing) is not { } current || !current.Bank.Supports(profile.Code, profile.LevelScale))
            {
                existing.Abandon();
            }
            else
            {
                return current.MapDto(existing, request.Goals);
            }
        }

        var attempt = PlacementAttempt.Create(userId, lang, locale, assessment.Bank.Version,
            assessment.Bank.StartingBand, assessment.AdaptiveTotalQuestions, nowUtc);
        await repository.AddAsync(attempt, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return assessment.MapDto(attempt, request.Goals);
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
}
