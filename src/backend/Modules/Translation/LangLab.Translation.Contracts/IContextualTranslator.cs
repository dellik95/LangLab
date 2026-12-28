using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Translation.Contracts;

public interface IContextualTranslator
{
    Task<Outcome<TranslationResultDto>> TranslateAsync(Guid userId, TranslateTextRequest request,
        string correlationId, CancellationToken cancellationToken = default, LessonTranslationScope? lesson = null);
}
