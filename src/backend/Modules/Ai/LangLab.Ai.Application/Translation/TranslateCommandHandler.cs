using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class TranslateCommandHandler(ResolveTranslationBatchCommandHandler resolveTranslationBatchCommand) : IContextualTranslator
{
    public async Task<Outcome<TranslationResultDto>> HandleAsync(
        Guid userId,
        TranslateTextRequest request,
        string correlationId,
        CancellationToken cancellationToken = default,
        bool publishedLessonText = false)
    {
        var results = await resolveTranslationBatchCommand.HandleAsync(userId, [request], correlationId, cancellationToken, publishedLessonText);
        return results[0];
    }

    Task<Outcome<TranslationResultDto>> IContextualTranslator.TranslateAsync(
        Guid userId, TranslateTextRequest request, string correlationId, CancellationToken cancellationToken, bool publishedLessonText) =>
        HandleAsync(userId, request, correlationId, cancellationToken, publishedLessonText);
}
