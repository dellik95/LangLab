using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class TranslateCommandHandler(ResolveTranslationBatchCommandHandler resolveTranslationBatchCommand) : IContextualTranslator
{
    public async Task<Outcome<TranslationResultDto>> TranslateAsync(
        Guid userId,
        TranslateTextRequest request,
        string correlationId,
        CancellationToken cancellationToken = default,
        bool publishedLessonText = false)
    {
        var results = await resolveTranslationBatchCommand.HandleAsync(userId, [request], correlationId, cancellationToken, publishedLessonText);
        return results[0];
    }
}
