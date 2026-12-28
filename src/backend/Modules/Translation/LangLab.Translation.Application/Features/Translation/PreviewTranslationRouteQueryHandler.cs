using LangLab.Translation.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class PreviewTranslationRouteQueryHandler(
    ITranslationStore store,
    IEnumerable<ITranslationProvider> providers,
    ILanguageRegistryReader registry,
    IClock clock,
    ITranslationUsageReader usageReader)
{
    public async Task<Outcome<TranslationRoutePreviewResult>> HandleAsync(TranslationRoutePreviewRequest request, CancellationToken ct)
    {
        var source = request.SourceLanguage?.Trim().ToLowerInvariant() ?? "";
        var locale = string.IsNullOrWhiteSpace(request.InstructionLocale)
            ? DefaultLocales.Ukrainian
            : request.InstructionLocale.Trim().ToLowerInvariant();
        var target = string.IsNullOrWhiteSpace(request.TargetLanguage)
            ? locale
            : request.TargetLanguage.Trim().ToLowerInvariant();

        var languages = await registry.GetActiveLanguagesAsync(ct);
        var profile = languages.FirstOrDefault(l => l.IsEnabled &&
            ((l.Code == source && DefaultLocales.InstructionLocales.Contains(target)) ||
             (l.Code == target && DefaultLocales.InstructionLocales.Contains(source))));
        if (source == target || profile is null || !DefaultLocales.InstructionLocales.Contains(locale))
            return (DomainFailure)ValidationFailure.ForField("languagePair", "Unsupported translation direction or locale.");

        var operation = request.IsGuest ? TranslationOperations.Plain : (request.Operation ?? TranslationOperations.Plain);
        if (operation is not (TranslationOperations.Plain or TranslationOperations.Contextual or TranslationOperations.Explain))
            return (DomainFailure)ValidationFailure.ForField("operation", "Unsupported translation operation.");

        var context = operation == TranslationOperations.Plain ? "" : (request.Context?.Trim() ?? "context");
        var probe = new TranslateTextRequest(source, target, "sample", ProficiencyLevels.Cefr[0], context, locale, Operation: operation);
        var configured = await store.GetProvidersAsync(ct);
        var now = clock.UtcNow;
        var circuits = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var item in configured)
            circuits[item.Name] = await usageReader.IsCircuitOpenAsync(item.Name, now, item.CircuitFailures, item.CircuitSeconds, ct);

        var candidates = TranslationRouteSelector.Evaluate(configured, providers, probe, openCircuits: circuits, isGuest: request.IsGuest);
        var primary = candidates.FirstOrDefault(c => c.Eligible)?.Provider;
        return new TranslationRoutePreviewResult(operation, source, target, locale, primary, candidates);
    }
}
