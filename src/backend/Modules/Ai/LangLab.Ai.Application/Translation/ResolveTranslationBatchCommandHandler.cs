using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationGeneration;

namespace LangLab.Ai.Application.Translation;

public sealed class ResolveTranslationBatchCommandHandler(
    ITranslationStore store,
    IAiRepository repository,
    TranslationGeneration translationGeneration)
{
    public async Task<Outcome<TranslationResultDto>[]> HandleAsync(Guid userId, IReadOnlyList<TranslateTextRequest> inputs,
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
                await foreach (var (input, outcome) in translationGeneration.GenerateMissingAsync(userId, owner, missing, traceId, null, ct))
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

    private static TranslationResultDto ToResult(TranslationEntry entry, string requestId, bool reused)
    {
        var dto = MapHistoryItem(entry);
        return new TranslationResultDto(entry.Id, requestId, entry.SourceLanguage, entry.TargetLanguage,
            entry.InstructionLocale, entry.LevelCode, entry.SourceText, entry.TranslatedText, dto.Explanation,
            dto.GrammarBreakdown, dto.RelatedExpressions, dto.UsageNote, dto.Examples,
            entry.PromptVersion, entry.Model, entry.TraceId, reused, entry.CreatedAtUtc, entry.Provider);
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
}
