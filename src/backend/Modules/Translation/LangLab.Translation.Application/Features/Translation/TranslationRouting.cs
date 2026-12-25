using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record TranslationProviderLimits(int MaxItemsPerBatch, int MaxUnitsPerBatch, string UnitType)
{
    public static readonly TranslationProviderLimits Default = new(10, 10_000, TranslationUnitTypes.Utf16Chars);
}

public sealed record TranslationRouteCandidate(
    string Provider,
    int Priority,
    bool Enabled,
    bool Ready,
    bool CircuitOpen,
    bool Eligible,
    string Reason);

public sealed record TranslationRoutePreviewRequest(
    string SourceLanguage,
    string TargetLanguage,
    string Operation = TranslationOperations.Plain,
    string? InstructionLocale = null,
    string? Context = null,
    bool IsGuest = false);

public sealed record TranslationRoutePreviewResult(
    string Operation,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale,
    string? SelectedPrimary,
    IReadOnlyList<TranslationRouteCandidate> Candidates);

/// <summary>
/// Pure routing decision and batch-chunking logic shared between live execution and Admin Route Preview (TR03, TR08, TR11).
/// </summary>
public static class TranslationRouteSelector
{
    public static bool SupportsPair(TranslationProviderSettings settings, TranslateTextRequest input)
    {
        var languages = settings.Languages.Split(',', StringSplitOptions.TrimEntries);
        return languages.Contains(input.SourceLanguage) && languages.Contains(input.TargetLanguage);
    }

    public static IReadOnlyList<TranslationRouteCandidate> Evaluate(
        IReadOnlyList<TranslationProviderSettings> configured,
        IEnumerable<ITranslationProvider> providers,
        TranslateTextRequest input,
        string? selectedProvider = null,
        IReadOnlyDictionary<string, bool>? openCircuits = null,
        bool isGuest = false)
    {
        var providerMap = providers.ToDictionary(p => p.Name, StringComparer.Ordinal);
        var ordered = configured
            .Where(p => selectedProvider == null || p.Name == selectedProvider)
            .OrderBy(p => p.Priority)
            .ThenBy(p => p.Name);

        var candidates = new List<TranslationRouteCandidate>();
        var hasEligiblePrimary = false;
        foreach (var settings in ordered)
        {
            var circuitOpen = openCircuits is not null && openCircuits.TryGetValue(settings.Name, out var open) && open;
            if (!settings.Enabled)
            {
                candidates.Add(new(settings.Name, settings.Priority, false, false, circuitOpen, false, TranslationRouteReasons.Disabled));
                continue;
            }
            if (!providerMap.TryGetValue(settings.Name, out var provider))
            {
                candidates.Add(new(settings.Name, settings.Priority, true, false, circuitOpen, false, TranslationRouteReasons.NotRegistered));
                continue;
            }
            if (isGuest && settings.Name == TranslationProviderNames.Ai)
            {
                candidates.Add(new(settings.Name, settings.Priority, true, provider.IsReady(settings), circuitOpen, false, TranslationRouteReasons.GuestDisallowed));
                continue;
            }
            var ready = provider.IsReady(settings);
            if (!ready)
            {
                candidates.Add(new(settings.Name, settings.Priority, true, false, circuitOpen, false, TranslationRouteReasons.NotReadyOrRegionBlocked));
                continue;
            }
            if (!SupportsPair(settings, input))
            {
                candidates.Add(new(settings.Name, settings.Priority, true, true, circuitOpen, false, TranslationRouteReasons.LanguagePairUnsupported));
                continue;
            }
            if (!provider.Supports(input))
            {
                candidates.Add(new(settings.Name, settings.Priority, true, true, circuitOpen, false, TranslationRouteReasons.OperationOrDirectionUnsupported));
                continue;
            }
            if (provider.CountUnits(input.Text) > provider.Limits.MaxUnitsPerBatch)
            {
                candidates.Add(new(settings.Name, settings.Priority, true, true, circuitOpen, false, TranslationRouteReasons.ExceedsProviderUnitLimit));
                continue;
            }
            if (circuitOpen)
            {
                candidates.Add(new(settings.Name, settings.Priority, true, true, true, false, TranslationRouteReasons.CircuitOpen));
                continue;
            }
            if (hasEligiblePrimary && !settings.AllowFallback)
            {
                candidates.Add(new(settings.Name, settings.Priority, true, true, false, false, TranslationRouteReasons.FallbackDisabled));
                continue;
            }

            hasEligiblePrimary = true;
            candidates.Add(new(settings.Name, settings.Priority, true, true, false, true, TranslationRouteReasons.Eligible));
        }

        return candidates;
    }
}

public static class TranslationBatchChunker
{
    /// <summary>
    /// Packs translation items into provider-safe chunks respecting both item count and provider unit limits (TR08).
    /// Items exceeding the provider's single-item unit limit are excluded so they never fail valid neighbors.
    /// </summary>
    internal static IReadOnlyList<TranslationWork[]> Chunk(IReadOnlyList<TranslationWork> items, ITranslationProvider provider)
    {
        var limits = provider.Limits;
        var maxItems = Math.Max(1, limits.MaxItemsPerBatch);
        var maxUnits = Math.Max(1, limits.MaxUnitsPerBatch);
        var chunks = new List<TranslationWork[]>();
        var current = new List<TranslationWork>(Math.Min(items.Count, maxItems));
        var currentUnits = 0;

        foreach (var item in items)
        {
            var units = provider.CountUnits(item.Input.Text);
            if (units > maxUnits) continue;

            if (current.Count > 0 && (current.Count >= maxItems || currentUnits + units > maxUnits))
            {
                chunks.Add(current.ToArray());
                current.Clear();
                currentUnits = 0;
            }

            current.Add(item);
            currentUnits += units;
        }

        if (current.Count > 0) chunks.Add(current.ToArray());
        return chunks;
    }
}
