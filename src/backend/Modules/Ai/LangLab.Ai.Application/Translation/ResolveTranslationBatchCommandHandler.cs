using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationGeneration;

namespace LangLab.Ai.Application.Translation;

public sealed class ResolveTranslationBatchCommandHandler(
    ITranslationStore store,
    TranslationPolicy policy,
    TranslationGeneration translationGeneration,
    IClock? clock = null,
    ITranslationDelay? delay = null,
    ITranslationExecutionOptions? executionOptions = null) : IContextualTranslator
{
    private readonly IClock effectiveClock = clock ?? new SystemClockFallback();
    private readonly ITranslationDelay effectiveDelay = delay ?? SystemTranslationDelay.Instance;
    private readonly ITranslationExecutionOptions effectiveOptions = executionOptions ?? DefaultTranslationExecutionOptions.Instance;

    async Task<Outcome<TranslationResultDto>> IContextualTranslator.TranslateAsync(
        Guid userId, TranslateTextRequest request, string correlationId, CancellationToken cancellationToken,
        LessonTranslationScope? lesson) =>
        (await HandleAsync(userId, [request], correlationId, cancellationToken, lesson))[0];

    public async Task<Outcome<TranslationResultDto>[]> HandleAsync(Guid userId, IReadOnlyList<TranslateTextRequest> inputs,
        string traceId, CancellationToken ct, LessonTranslationScope? lesson = null)
    {
        if (userId == Guid.Empty)
        {
            DomainFailure denied = new ForbiddenFailure("translation.owner_required", "A private translation owner is required.");
            TranslationMetrics.RecordPreSendRejection("owner_required", TranslationOperations.Plain);
            return inputs.Select(_ => new Outcome<TranslationResultDto>(denied)).ToArray();
        }
        TranslationMetrics.Requests.Add(inputs.Count);
        var normalized = await policy.PrepareAsync(userId, inputs, lesson, ct);

        // Enforce 409 Conflict when the caller explicitly reuses a RequestId with a different semantic payload.
        for (var i = 0; i < normalized.Length; i++)
        {
            if (normalized[i].Value is not TranslationWork work || !work.HasExplicitRequestId) continue;
            var existing = await store.FindByRequestIdAsync(userId, work.Input.RequestId!, ct);
            if (existing is not null && !string.Equals(existing.IdentityKey, work.Key, StringComparison.Ordinal))
            {
                TranslationMetrics.RecordPreSendRejection("request_conflict", work.Input.Operation);
                normalized[i] = (DomainFailure)new ConflictFailure(AiErrorCodes.RequestConflict,
                    "The supplied requestId was already used for a different translation request.");
            }
        }

        var valid = normalized.Select(x => x.Value).OfType<TranslationWork>().ToArray();
        var requests = valid.DistinctBy(x => x.Key).ToDictionary(x => x.Key);
        TranslationMetrics.Deduplicated.Add(valid.Length - requests.Count);
        var batch = new TranslationBatch(userId, traceId, store, translationGeneration, effectiveClock, effectiveDelay, effectiveOptions);
        await batch.ResolveAsync(requests, ct);

        var output = new Outcome<TranslationResultDto>[normalized.Length];
        for (var i = 0; i < normalized.Length; i++)
        {
            if (normalized[i].Value is DomainFailure invalid)
            {
                TranslationMetrics.RecordPreSendRejection(invalid.GetCode(), inputs[i]?.Operation ?? TranslationOperations.Plain);
                output[i] = invalid;
                continue;
            }

            var work = (TranslationWork)normalized[i].Value!;
            var result = batch.Result(work.Key);
            if (result.Value is DomainFailure failure)
            {
                // Graceful degradation for explain: keep an already-available plain translation and mark explanation unavailable.
                if (work.Input.Operation == TranslationOperations.Explain &&
                    failure.Value is UnexpectedFailure or TooManyRequestsFailure &&
                    await store.FindAsync(userId, work.PlainKey, ct, work.PlainStandardKey) is { } baseEntry)
                {
                    TranslationMetrics.RecordPartialResult(baseEntry.Provider, TranslationOperations.Explain);
                    output[i] = ToResult(baseEntry, work.Input.RequestId!, reused: true, isFallback: false,
                        operation: TranslationOperations.Explain, explanationUnavailableReason: failure.GetCode());
                    continue;
                }

                output[i] = failure;
                continue;
            }

            var entry = (TranslationEntry)result.Value!;
            var reused = batch.WasReused(work.Key);
            var isFallback = !reused && batch.WasFallback(work.Key);
            output[i] = ToResult(entry, work.Input.RequestId!, reused, isFallback, work.Input.Operation, null);
        }
        return output;
    }

    private static TranslationResultDto ToResult(TranslationEntry entry, string requestId, bool reused, bool isFallback,
        string operation, string? explanationUnavailableReason)
    {
        var dto = MapHistoryItem(entry);
        return new TranslationResultDto(entry.Id, requestId, entry.SourceLanguage, entry.TargetLanguage,
            entry.InstructionLocale, entry.LevelCode, entry.SourceText, entry.TranslatedText,
            explanationUnavailableReason is null ? dto.Explanation : string.Empty,
            explanationUnavailableReason is null ? dto.GrammarBreakdown : [],
            explanationUnavailableReason is null ? dto.RelatedExpressions : [],
            explanationUnavailableReason is null ? dto.UsageNote : string.Empty,
            explanationUnavailableReason is null ? dto.Examples : [],
            entry.PromptVersion, entry.Model, entry.TraceId, reused, entry.CreatedAtUtc, entry.Provider,
            operation, isFallback, entry.QualityStatus, explanationUnavailableReason);
    }

    private sealed class SystemClockFallback : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
