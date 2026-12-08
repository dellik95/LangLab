using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed record TranslationAgentOutput(
    string Translation,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto>? GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto>? RelatedExpressions,
    string? UsageNote,
    IReadOnlyList<string>? Examples);

public sealed class ContextualTranslatorHandler(
    IEnumerable<ITranslationProvider> providers,
    ITranslationStore store,
    IAiRepository repository,
    IAiGatewayOptions options,
    IClock clock) : IContextualTranslator
{
    public static bool IsLanguageCode(string? code) =>
        code is { Length: >= 2 and <= AiLimits.LanguageCodeMaxLength } &&
        System.Text.RegularExpressions.Regex.IsMatch(code, "^[a-z]{2,3}(-[a-z0-9]{2,8})?$");

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Outcome<TranslationResultDto>> TranslateAsync(
        Guid userId,
        TranslateTextRequest request,
        string correlationId,
        CancellationToken cancellationToken = default,
        bool publishedLessonText = false)
    {
        var results = await ResolveBatchAsync(userId, [request], correlationId, cancellationToken, publishedLessonText);
        return results[0];
    }

    private static Outcome<TranslateTextRequest> Normalize(TranslateTextRequest request)
    {
        var sourceLang = (request.SourceLanguage ?? string.Empty).Trim().ToLowerInvariant();
        var targetLang = (request.TargetLanguage ?? string.Empty).Trim().ToLowerInvariant();
        var text = (request.Text ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(text))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "text",
                "Text to translate cannot be empty.",
                AiErrorCodes.TextRequired));
        }

        if (text.Length > AiLimits.TranslationTextMaxLength)
        {
            return new DomainFailure(ValidationFailure.ForField(
                "text",
                $"Text exceeds maximum length of {AiLimits.TranslationTextMaxLength} characters.",
                AiErrorCodes.TextTooLong));
        }

        if (sourceLang == targetLang || !IsLanguageCode(sourceLang) || !IsLanguageCode(targetLang))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "languagePair",
                $"Unsupported translation pair '{sourceLang}->{targetLang}'. Use distinct source and target language codes.",
                AiErrorCodes.InvalidLanguagePair));
        }

        var instructionLocale = ResolveInstructionLocale(sourceLang, targetLang, request.InstructionLocale);

        var levelCode = NormalizeLevelCode(request.LevelCode);
        var requestId = string.IsNullOrWhiteSpace(request.RequestId)
            ? Guid.NewGuid().ToString("N")
            : request.RequestId.Trim();

        var context = (request.Context ?? "").Trim().Normalize();
        if (context.Length > AiLimits.TranslationContextMaxLength || requestId.Length > AiLimits.RequestIdMaxLength)
            return new DomainFailure(ValidationFailure.ForField("request", "Context or request ID exceeds the supported length."));

        text = text.Normalize();
        return new TranslateTextRequest(sourceLang, targetLang, text, levelCode, context, instructionLocale, requestId);
    }

    private static string Key(TranslateTextRequest input) => TranslationIdentity.Create(input.Text,
        input.SourceLanguage, input.TargetLanguage, input.InstructionLocale!, input.LevelCode!, input.Context!);

    public async Task<Outcome<TranslationResultDto>[]> ResolveBatchAsync(Guid userId, IReadOnlyList<TranslateTextRequest> inputs,
        string traceId, CancellationToken ct, bool publishedLessonText = false)
    {
        var owner = publishedLessonText ? Guid.Empty : userId;
        TranslationMetrics.Requests.Add(inputs.Count);
        var normalized = inputs.Select(Normalize).ToArray();
        var requests = normalized.Select(x => x.Value).OfType<TranslateTextRequest>().GroupBy(Key)
            .ToDictionary(g => g.Key, g => g.First());
        TranslationMetrics.Deduplicated.Add(normalized.Count(x => x.Value is TranslateTextRequest) - requests.Count);
        var resolved = new Dictionary<string, Outcome<TranslationEntry>>();
        var reused = new HashSet<string>();
        var leases = new Stack<IAsyncDisposable>();
        try
        {
            foreach (var (key, _) in requests.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                ct.ThrowIfCancellationRequested();
                var entry = await store.FindAsync(owner, key, ct);
                if (entry is null)
                {
                    leases.Push(await store.LockAsync(owner, key, ct));
                    entry = await store.FindAsync(owner, key, ct);
                }
                if (entry is null) continue;
                resolved[key] = entry;
                reused.Add(key);
            }
            var missing = requests.Where(x => !resolved.ContainsKey(x.Key)).Select(x => x.Value).ToArray();
            if (missing.Length > 0)
            {
                await foreach (var (input, outcome) in GenerateMissingAsync(userId, owner, missing, traceId, null, ct))
                {
                    if (outcome.Value is TranslationEntry entry)
                    {
                        await repository.AddTranslationEntryAsync(entry, ct);
                        store.Remember(owner, Key(input), entry);
                    }
                    resolved[Key(input)] = outcome;
                }
            }
        }
        finally
        {
            while (leases.TryPop(out var lease)) await lease.DisposeAsync();
        }

        return normalized.Select<Outcome<TranslateTextRequest>, Outcome<TranslationResultDto>>(item =>
        {
            if (item.Value is DomainFailure invalid) return invalid;
            var input = (TranslateTextRequest)item.Value!;
            var key = Key(input);
            if (resolved[key].Value is DomainFailure failure) return failure;
            return ToResult((TranslationEntry)resolved[key].Value!, input.RequestId!, !reused.Add(key));
        }).ToArray();
    }

    public async Task<Outcome<TranslationEntry>> GenerateAsync(Guid userId, TranslateTextRequest normalized,
        string correlationId, string? selectedProvider, CancellationToken cancellationToken)
    {
        await foreach (var (_, outcome) in GenerateMissingAsync(userId, userId, [normalized], correlationId, selectedProvider, cancellationToken))
            return outcome;
        throw new InvalidOperationException("Missing translation outcome");
    }

    private async IAsyncEnumerable<(TranslateTextRequest, Outcome<TranslationEntry>)> GenerateMissingAsync(Guid userId, Guid owner,
        IReadOnlyList<TranslateTextRequest> requests, string traceId, string? selectedProvider,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        DomainFailure unavailable = new UnexpectedFailure("translation_unavailable", "Translation providers are unavailable.");
        var attempted = new HashSet<string>();
        var pending = requests.ToDictionary(Key, _ => unavailable);
        var configured = await store.GetProvidersAsync(ct);
        foreach (var settings in configured.Where(p => p.Enabled && (selectedProvider == null || p.Name == selectedProvider))
                     .OrderBy(p => p.Priority).ThenBy(p => p.Name))
        {
            var provider = providers.FirstOrDefault(p => p.Name == settings.Name);
            if (provider is null) continue;
            var languages = settings.Languages.Split(',', StringSplitOptions.TrimEntries);
            var groups = requests.Where(x => pending.ContainsKey(Key(x)) && languages.Contains(x.SourceLanguage) && languages.Contains(x.TargetLanguage)
                && (settings.AllowFallback || !attempted.Contains(Key(x))) && provider.Supports(x)).GroupBy(x => (x.SourceLanguage, x.TargetLanguage));
            foreach (var batch in groups.SelectMany(group => group.Chunk(10)))
            {
                ct.ThrowIfCancellationRequested();
                foreach (var input in batch)
                    if (!attempted.Add(Key(input))) TranslationMetrics.Fallback.Add(1, new KeyValuePair<string, object?>("provider", provider.Name));
                var outcomes = await provider.GenerateBatchAsync(userId, batch, traceId, settings, ct);
                ct.ThrowIfCancellationRequested();
                for (var index = 0; index < batch.Length; index++)
                {
                    var input = batch[index];
                    var key = Key(input);
                    if (outcomes[index].Value is AgentRunResult<TranslationAgentOutput> success)
                    {
                        pending.Remove(key);
                        yield return (input, BuildEntry(owner, input, success));
                    }
                    else if (outcomes[index].Value is DomainFailure failure)
                    {
                        if (failure.Value is ValidationFailure)
                        {
                            pending.Remove(key);
                            yield return (input, failure);
                        }
                        else pending[key] = failure;
                    }
                }
            }
        }
        foreach (var input in requests)
            if (pending.TryGetValue(Key(input), out var failure))
            {
                bool supported = configured.Any(p =>
                {
                    var langs = p.Languages.Split(',', StringSplitOptions.TrimEntries);
                    return langs.Contains(input.SourceLanguage) && langs.Contains(input.TargetLanguage);
                });
                yield return (input, supported ? failure : new DomainFailure(ValidationFailure.ForField("languagePair",
                    "No configured provider supports this language pair.", AiErrorCodes.InvalidLanguagePair)));
            }
    }

    private TranslationEntry BuildEntry(Guid userId, TranslateTextRequest normalized, AgentRunResult<TranslationAgentOutput> result)
    {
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

        var payload = JsonSerializer.Serialize(new StoredExplanationPayload(output.Explanation.Trim(), breakdown, related, usageNote, examples), JsonOptions);
        var entry = TranslationEntry.Create(userId, normalized.RequestId!, sourceLang, targetLang, normalized.InstructionLocale!,
            normalized.LevelCode!, normalized.Text, output.Translation, payload, result.TraceId, clock.UtcNow);
        entry.SetOrigin(Key(normalized), normalized.Context ?? "", result.Provider, result.Model, result.PromptVersion);
        entry.SetCost(result.CostUsd);
        return entry;
    }

    private static TranslationResultDto ToResult(TranslationEntry entry, string requestId, bool reused)
    {
        var dto = MapHistoryItem(entry);
        return new TranslationResultDto(entry.Id, requestId, entry.SourceLanguage, entry.TargetLanguage,
            entry.InstructionLocale, entry.LevelCode, entry.SourceText, entry.TranslatedText, dto.Explanation,
            dto.GrammarBreakdown, dto.RelatedExpressions, dto.UsageNote, dto.Examples,
            entry.PromptVersion, entry.Model, entry.TraceId, reused, entry.CreatedAtUtc, entry.Provider);
    }

    public async Task<IReadOnlyList<TranslationHistoryItemDto>> GetHistoryAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var entries = await repository.GetUserTranslationsAsync(userId, Math.Clamp(limit, 1, 50), cancellationToken);
        return entries.Select(MapHistoryItem).ToArray();
    }

    public async Task<CommandOutcome> DeleteHistoryItemAsync(
        Guid userId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await repository.DeleteUserTranslationAsync(userId, entryId, cancellationToken);
        return deleted
            ? Success.Value
            : new DomainFailure(new NotFoundFailure(AiErrorCodes.TranslationNotFound, "Translation history entry not found."));
    }

    public async Task<AiQuotaSummaryDto> GetQuotaSummaryAsync(
        Guid userId,
        string agentKey = AiAgentKeys.Translator,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var periodKey = nowUtc.ToString("yyyy-MM");
        var quota = await repository.GetOrCreateQuotaAsync(
            userId,
            agentKey,
            periodKey,
            options.DefaultMonthlyTokenLimit,
            options.DefaultMonthlySpendCapUsd,
            nowUtc,
            cancellationToken);

        return new AiQuotaSummaryDto(
            quota.AgentKey,
            quota.PeriodKey,
            quota.MonthlyTokenLimit,
            quota.UsedTokens,
            quota.ReservedTokens,
            quota.RemainingTokens,
            quota.MonthlySpendCapUsd,
            quota.SpentUsd,
            options.Provider,
            options.Region,
            options.EnforceEuResidency);
    }

    private static string ResolveInstructionLocale(string sourceLang, string targetLang, string? explicitLocale)
    {
        var candidate = (explicitLocale ?? string.Empty).Trim().ToLowerInvariant();
        if (candidate is "uk" or "en")
        {
            return candidate;
        }

        if (sourceLang is "uk" or "en") return sourceLang;
        if (targetLang is "uk" or "en") return targetLang;
        return "uk";
    }

    private static string NormalizeLevelCode(string? levelCode)
    {
        var normalized = (levelCode ?? "A1").Trim().ToUpperInvariant();
        return normalized is "A1" or "A2" or "B1" or "B2" or "C1" or "C2" ? normalized : "A1";
    }

    private static TranslationHistoryItemDto MapHistoryItem(TranslationEntry entry)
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

    private sealed record StoredExplanationPayload(
        string Explanation,
        IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
        IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
        string UsageNote,
        IReadOnlyList<string> Examples);
}
