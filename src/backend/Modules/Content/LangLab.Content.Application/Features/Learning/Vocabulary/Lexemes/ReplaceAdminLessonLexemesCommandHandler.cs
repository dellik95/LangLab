using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

public sealed class ReplaceAdminLessonLexemesCommandHandler(ILexemeCatalogRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid lessonId,
        ReplaceLessonLexemesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.LessonExistsAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var deduped = request.Items
            .GroupBy(i => i.LexemeId)
            .Select(g => (g.Key, g.First().ContextExample ?? string.Empty))
            .ToArray();

        await repository.ReplaceLessonLexemesAsync(lessonId, deduped, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }
}
