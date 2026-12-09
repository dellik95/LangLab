using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Vocabulary.LearningPaths;

public sealed class GetLessonVocabularyQueryHandler(ILearningPathRepository repository)
{
    public async Task<Outcome<IReadOnlyList<LessonLexemeItemDto>>> HandleAsync(
        Guid lessonId,
        Guid? userId,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.IsPublishedLessonAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var links = await repository.GetLessonLexemesAsync(lessonId, cancellationToken);
        if (links.Count == 0)
        {
            return Array.Empty<LessonLexemeItemDto>();
        }

        var savedByLexeme = new Dictionary<Guid, Guid>();
        if (userId is { } uid)
        {
            var lang = links[0].Lexeme.TargetLanguage;
            var userWords = await repository.GetUserWordsAsync(uid, lang, cancellationToken);
            foreach (var uw in userWords)
            {
                if (uw.LexemeId is { } lid)
                {
                    savedByLexeme[lid] = uw.Id;
                }
            }
        }

        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();
        var items = links
            .OrderBy(x => x.Link.Position)
            .Select(x =>
            {
                var tr = x.Lexeme.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                    ?? x.Lexeme.Translations.FirstOrDefault();
                savedByLexeme.TryGetValue(x.Lexeme.Id, out var savedId);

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
                    savedId == Guid.Empty ? null : savedId);
            })
            .ToArray();

        return items;
    }
}
