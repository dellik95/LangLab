using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

public sealed class GetAdminLessonLexemesQueryHandler(ILexemeCatalogRepository repository)
{
    public async Task<Outcome<IReadOnlyList<LessonLexemeItemDto>>> HandleAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.LessonExistsAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var links = await repository.GetLessonLexemesAsync(lessonId, cancellationToken);
        return links
            .OrderBy(x => x.Link.Position)
            .Select(x =>
            {
                var tr = x.Lexeme.Translations.FirstOrDefault(t => t.InstructionLocale == DefaultLocales.Ukrainian)
                    ?? x.Lexeme.Translations.FirstOrDefault();
                return new LessonLexemeItemDto(
                    x.Lexeme.Id,
                    x.Lexeme.Lemma,
                    x.Lexeme.PartOfSpeech,
                    x.Lexeme.LevelCode,
                    x.Lexeme.PronunciationIpa,
                    x.Lexeme.GrammarAttributesJson,
                    tr?.Translation ?? string.Empty,
                    tr?.Notes,
                    x.Link.ContextExample,
                    x.Link.Position,
                    null);
            })
            .ToArray();
    }
}
