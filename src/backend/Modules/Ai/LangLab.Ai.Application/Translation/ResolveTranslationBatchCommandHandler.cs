using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationGeneration;

namespace LangLab.Ai.Application.Translation;

public sealed class ResolveTranslationBatchCommandHandler(
    ITranslationStore store,
    TranslationPolicy policy,
    TranslationGeneration translationGeneration) : IContextualTranslator
{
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
            return inputs.Select(_ => new Outcome<TranslationResultDto>(denied)).ToArray();
        }
        TranslationMetrics.Requests.Add(inputs.Count);
        var normalized = await policy.PrepareAsync(userId, inputs, lesson, ct);
        var valid = normalized.Select(x => x.Value).OfType<TranslationWork>().ToArray();
        var requests = valid.DistinctBy(x => x.Key).ToDictionary(x => x.Key);
        TranslationMetrics.Deduplicated.Add(valid.Length - requests.Count);
        var batch = new TranslationBatch(userId, traceId, store, translationGeneration);
        await batch.ResolveAsync(requests, ct);

        return normalized.Select<Outcome<TranslationWork>, Outcome<TranslationResultDto>>(item =>
        {
            if (item.Value is DomainFailure invalid) return invalid;
            var work = (TranslationWork)item.Value!;
            var result = batch.Result(work.Key);
            if (result.Value is DomainFailure failure) return failure;
            return ToResult((TranslationEntry)result.Value!, work.Input.RequestId!, batch.WasReused(work.Key));
        }).ToArray();
    }

    private static TranslationResultDto ToResult(TranslationEntry entry, string requestId, bool reused)
    {
        var dto = MapHistoryItem(entry);
        return new TranslationResultDto(entry.Id, requestId, entry.SourceLanguage, entry.TargetLanguage,
            entry.InstructionLocale, entry.LevelCode, entry.SourceText, entry.TranslatedText, dto.Explanation,
            dto.GrammarBreakdown, dto.RelatedExpressions, dto.UsageNote, dto.Examples,
            entry.PromptVersion, entry.Model, entry.TraceId, reused, entry.CreatedAtUtc, entry.Provider);
    }
}
