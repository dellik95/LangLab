using System.Diagnostics;
using System.Text.Json;

using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Translation.Application.Features.Translation;

internal sealed record GeneratedTranslation(TranslationWork Work, Outcome<TranslationEntry> Outcome, bool IsFallback);

public sealed class TranslationGeneration(
    IEnumerable<ITranslationProvider> providers,
    ITranslationStore store,
    IClock clock,
    TranslationPolicy policy,
    ITranslationExecutionOptions? executionOptions = null)
{
    private readonly ITranslationExecutionOptions options = executionOptions ?? DefaultTranslationExecutionOptions.Instance;

    public async Task<Outcome<TranslationEntry>> GenerateAsync(Guid userId, TranslateTextRequest normalized,
        string correlationId, string? selectedProvider, CancellationToken cancellationToken)
    {
        var prepared = (await policy.PrepareAsync(userId, [normalized], null, cancellationToken))[0];
        if (prepared.Value is DomainFailure error) return error;
        await foreach (var item in GenerateMissingAsync(userId, [(TranslationWork)prepared.Value!], correlationId, selectedProvider, cancellationToken, isAdminProbe: selectedProvider is not null))
            return item.Outcome;
        throw new InvalidOperationException("Missing translation outcome");
    }

    internal const string LanguagePattern = "^[a-z]{2,3}(-[a-z0-9]{2,8})?$";
    public static bool IsLanguageCode(string? code) =>
        code is { Length: >= 2 and <= TranslationLimits.LanguageCodeMaxLength } &&
        System.Text.RegularExpressions.Regex.IsMatch(code, LanguagePattern);

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal async IAsyncEnumerable<GeneratedTranslation> GenerateMissingAsync(Guid userId,
        IReadOnlyList<TranslationWork> requests, string traceId, string? selectedProvider,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        bool isAdminProbe = false,
        TranslationTimeBudget? sharedBudget = null)
    {
        DomainFailure unavailable = new UnexpectedFailure(TranslationErrorCodes.TranslationUnavailable, "Translation providers are unavailable.");
        var hasAi = requests.Any(x => x.Input.Operation != TranslationOperations.Plain);
        var budget = sharedBudget ?? TranslationTimeBudget.Start(clock,
            TimeSpan.FromSeconds(hasAi ? options.AiBudgetSeconds : options.InteractiveNmtBudgetSeconds));

        var attempted = new HashSet<string>();
        var pending = requests.ToDictionary(x => x.Key, _ => unavailable);
        var configured = await store.GetProvidersAsync(ct);

        foreach (var settings in configured.Where(p => p.Enabled && (selectedProvider == null || p.Name == selectedProvider))
                     .OrderBy(p => p.Priority).ThenBy(p => p.Name))
        {
            if (pending.Count == 0) break;
            if (budget.IsExpired(clock))
            {
                foreach (var key in pending.Keys.ToArray())
                    pending[key] = new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, "Translation deadline exceeded.");
                break;
            }

            var provider = providers.FirstOrDefault(p => p.Name == settings.Name);
            if (provider is null || !provider.IsReady(settings))
            {
                if (provider is not null) TranslationMetrics.RecordPreSendRejection("not_ready", hasAi ? TranslationOperations.Explain : TranslationOperations.Plain);
                continue;
            }

            var groups = requests.Where(x => pending.ContainsKey(x.Key) && TranslationRouteSelector.SupportsPair(settings, x.Input)
                && (settings.AllowFallback || !attempted.Contains(x.Key)) && provider.Supports(x.Input))
                .GroupBy(x => (x.Input.SourceLanguage, x.Input.TargetLanguage, x.Input.Operation));

            foreach (var group in groups)
            {
                var chunks = TranslationBatchChunker.Chunk(group.ToArray(), provider);
                foreach (var batch in chunks)
                {
                    ct.ThrowIfCancellationRequested();
                    if (budget.IsExpired(clock))
                    {
                        foreach (var item in batch)
                            pending[item.Key] = new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, "Translation deadline exceeded.");
                        break;
                    }

                    var fallbackFlags = new bool[batch.Length];
                    for (var i = 0; i < batch.Length; i++)
                    {
                        var isFallback = !attempted.Add(batch[i].Key);
                        fallbackFlags[i] = isFallback;
                        if (isFallback)
                            TranslationMetrics.Fallback.Add(1, new KeyValuePair<string, object?>("provider", provider.Name));
                    }

                    var timer = Stopwatch.StartNew();
                    var context = new TranslationExecutionContext(
                        budget.DeadlineUtc,
                        isAdminProbe,
                        isAdminProbe ? TranslationOperations.AdminProbe : null);
                    var outcomes = await provider.GenerateBatchAsync(userId, batch.Select(x => x.Prepared).ToArray(), traceId, settings, ct, context);
                    ct.ThrowIfCancellationRequested();

                    for (var index = 0; index < batch.Length; index++)
                    {
                        var input = batch[index];
                        var key = input.Key;
                        if (outcomes[index].Value is TranslationProviderResult success)
                        {
                            var quality = TranslationQualityValidator.Assess(input.Input, success.Output.Translation, success.Output.Explanation);
                            if (quality.IsRejected)
                            {
                                pending[key] = new UnexpectedFailure(TranslationErrorCodes.SchemaValidationFailed,
                                    $"Provider output failed quality validation ({quality.Reason}).");
                                TranslationMetrics.RecordAttempt(provider.Name, input.Input.Operation, TranslationAttemptStatus.InvalidResponse, success.CostUsd, timer.Elapsed.TotalMilliseconds);
                                continue;
                            }

                            pending.Remove(key);
                            yield return new(input, BuildEntry(userId, input, success, quality.Status), fallbackFlags[index]);
                        }
                        else if (outcomes[index].Value is DomainFailure failure)
                        {
                            if (failure.Value is ValidationFailure or ForbiddenFailure ||
                                (failure.Value is TooManyRequestsFailure && failure.GetCode() == TranslationErrorCodes.TranslationQuotaExceeded))
                            {
                                pending.Remove(key);
                                yield return new(input, failure, fallbackFlags[index]);
                            }
                            else
                            {
                                pending[key] = failure;
                            }
                        }
                    }
                }
            }
        }

        foreach (var input in requests)
        {
            if (!pending.TryGetValue(input.Key, out var failure)) continue;
            var supported = configured.Any(p => (selectedProvider == null || p.Name == selectedProvider) &&
                TranslationRouteSelector.SupportsPair(p, input.Input) && (p.Name == TranslationProviderNames.Ai
                    ? input.Input.Operation != TranslationOperations.Plain
                    : providers.Any(provider => provider.Name == p.Name && provider.Supports(input.Input))));
            yield return new(input, supported ? failure : new DomainFailure(ValidationFailure.ForField("languagePair",
                "No configured provider supports this language pair.", TranslationErrorCodes.InvalidLanguagePair)), attempted.Contains(input.Key));
        }
    }

    private TranslationEntry BuildEntry(Guid userId, TranslationWork work, TranslationProviderResult result, string qualityStatus)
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
        entry.SetOrigin(work.Key, normalized.Context ?? "", result.Provider, result.Model, result.PromptVersion, normalized.Operation, qualityStatus);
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
