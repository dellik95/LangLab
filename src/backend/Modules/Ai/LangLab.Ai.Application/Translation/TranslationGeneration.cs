using System.Text.Json;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class TranslationGeneration(
    IEnumerable<ITranslationProvider> providers,
    ITranslationStore store,
    IClock clock,
    TranslationPolicy policy)
{
    public async Task<Outcome<TranslationEntry>> GenerateAsync(Guid userId, TranslateTextRequest normalized,
        string correlationId, string? selectedProvider, CancellationToken cancellationToken)
    {
        var prepared = (await policy.PrepareAsync(userId, [normalized], null, cancellationToken))[0];
        if (prepared.Value is DomainFailure error) return error;
        await foreach (var (_, outcome) in GenerateMissingAsync(userId, [(TranslationWork)prepared.Value!], correlationId, selectedProvider, cancellationToken))
            return outcome;
        throw new InvalidOperationException("Missing translation outcome");
    }

    private const int ProviderBatchSize = 10;

    internal const string LanguagePattern = "^[a-z]{2,3}(-[a-z0-9]{2,8})?$";
    public static bool IsLanguageCode(string? code) =>
        code is { Length: >= 2 and <= AiLimits.LanguageCodeMaxLength } &&
        System.Text.RegularExpressions.Regex.IsMatch(code, LanguagePattern);

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal async IAsyncEnumerable<(TranslationWork, Outcome<TranslationEntry>)> GenerateMissingAsync(Guid userId,
        IReadOnlyList<TranslationWork> requests, string traceId, string? selectedProvider,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        DomainFailure unavailable = new UnexpectedFailure(AiErrorCodes.TranslationUnavailable, "Translation providers are unavailable.");
        var attempted = new HashSet<string>();
        var pending = requests.ToDictionary(x => x.Key, _ => unavailable);
        var configured = await store.GetProvidersAsync(ct);
        foreach (var settings in configured.Where(p => p.Enabled && (selectedProvider == null || p.Name == selectedProvider))
                     .OrderBy(p => p.Priority).ThenBy(p => p.Name))
        {
            var provider = providers.FirstOrDefault(p => p.Name == settings.Name);
            if (provider is null || !provider.IsReady(settings)) continue;
            var groups = requests.Where(x => pending.ContainsKey(x.Key) && SupportsPair(settings, x.Input)
                && (settings.AllowFallback || !attempted.Contains(x.Key)) && provider.Supports(x.Input))
                .GroupBy(x => (x.Input.SourceLanguage, x.Input.TargetLanguage, x.Input.Operation));
            foreach (var batch in groups.SelectMany(group => group.Chunk(ProviderBatchSize)))
            {
                ct.ThrowIfCancellationRequested();
                foreach (var input in batch)
                    if (!attempted.Add(input.Key)) TranslationMetrics.Fallback.Add(1, new KeyValuePair<string, object?>("provider", provider.Name));
                var outcomes = await provider.GenerateBatchAsync(userId, batch.Select(x => x.Prepared).ToArray(), traceId, settings, ct);
                ct.ThrowIfCancellationRequested();
                for (var index = 0; index < batch.Length; index++)
                {
                    var input = batch[index];
                    var key = input.Key;
                    if (outcomes[index].Value is AgentRunResult<TranslationAgentOutput> success)
                    {
                        pending.Remove(key);
                        yield return (input, BuildEntry(userId, input, success));
                    }
                    else if (outcomes[index].Value is DomainFailure failure)
                    {
                        if (failure.Value is ValidationFailure or ForbiddenFailure or TooManyRequestsFailure)
                        {
                            pending.Remove(key);
                            yield return (input, failure);
                        }
                        else
                            pending[key] = failure;
                    }
                }
            }
        }
        foreach (var input in requests)
            if (pending.TryGetValue(input.Key, out var failure))
            {
                var supported = configured.Any(p => (selectedProvider == null || p.Name == selectedProvider) &&
                    SupportsPair(p, input.Input) && (p.Name == TranslationProviderNames.Ai
                        ? input.Input.Operation != TranslationOperations.Plain
                        : providers.Any(provider => provider.Name == p.Name && provider.Supports(input.Input))));
                yield return (input, supported ? failure : new DomainFailure(ValidationFailure.ForField("languagePair",
                    "No configured provider supports this language pair.", AiErrorCodes.InvalidLanguagePair)));
            }
    }

    private static bool SupportsPair(TranslationProviderSettings settings, TranslateTextRequest input)
    {
        var languages = settings.Languages.Split(',', StringSplitOptions.TrimEntries);
        return languages.Contains(input.SourceLanguage) && languages.Contains(input.TargetLanguage);
    }

    private TranslationEntry BuildEntry(Guid userId, TranslationWork work, AgentRunResult<TranslationAgentOutput> result)
    {
        var normalized = work.Input;
        var sourceLang = normalized.SourceLanguage;
        var targetLang = normalized.TargetLanguage;
        var output = result.Output;
        var breakdown = (output.GrammarBreakdown ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item?.Term))
            .ToArray();
        var related = (output.RelatedExpressions ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item?.Expression))
            .ToArray();
        var examples = (output.Examples ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();
        var usageNote = (output.UsageNote ?? string.Empty).Trim();

        var payload = normalized.Operation == TranslationOperations.Explain
            ? JsonSerializer.Serialize(new StoredExplanationPayload(output.Explanation.Trim(), breakdown, related, usageNote, examples), JsonOptions)
            : "{}";
        var entry = TranslationEntry.Create(userId, normalized.RequestId!, sourceLang, targetLang, normalized.InstructionLocale!,
            normalized.LevelCode!, normalized.Text, output.Translation, payload, result.TraceId, clock.UtcNow);
        entry.SetOrigin(work.Key, normalized.Context ?? "", result.Provider, result.Model, result.PromptVersion, normalized.Operation);
        entry.SetCost(result.CostUsd);
        return entry;
    }

    internal static TranslationHistoryItemDto MapHistoryItem(TranslationEntry entry)
    {
        StoredExplanationPayload? payload = null;
        try
        {
            payload = JsonSerializer.Deserialize<StoredExplanationPayload>(entry.ExplanationJson, JsonOptions);
        }
        catch (JsonException)
        {
            // Keep graceful empty fallback for malformed legacy rows
        }

        return new TranslationHistoryItemDto(
            entry.Id,
            entry.SourceLanguage,
            entry.TargetLanguage,
            entry.InstructionLocale,
            entry.LevelCode,
            entry.SourceText,
            entry.TranslatedText,
            payload?.Explanation ?? string.Empty,
            payload?.GrammarBreakdown ?? [],
            payload?.RelatedExpressions ?? [],
            payload?.UsageNote ?? string.Empty,
            payload?.Examples ?? [],
            entry.TraceId,
            entry.CreatedAtUtc, entry.Provider, entry.Model, entry.PromptVersion);
    }

    internal sealed record StoredExplanationPayload(
        string Explanation,
        IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
        IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
        string UsageNote,
        IReadOnlyList<string> Examples);
}
