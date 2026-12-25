using LangLab.Identity.Contracts;
using LangLab.Translation.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Contracts;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;

public sealed class LexemeLookupHandler(
    ILexemeLookupRepository repository,
    LanguageNormalizerRegistry normalizerRegistry,
    IUserLearningContextReader contextReader,
    IContextualTranslator aiTranslator,
    ILanguageRegistryReader languages)
{
    public async Task<Outcome<LexemeLookupDto>> HandleAsync(Guid userId, LookupRequest request,
        string defaultLocale, string traceId, CancellationToken ct)
    {
        var (language, term, context, lessonId, locale, version, contextual) = request;
        if (!request.HasValidTerm())
            return (DomainFailure)ValidationFailure.ForField("term", "A valid term (1-160 chars) is required.", LookupRequest.InvalidTermCode);

        var cleanedTerm = term!.Trim().Normalize();
        var userContext = await contextReader.GetAsync(userId, language, ct);
        var targetLang = userContext.ActiveTargetLanguage;
        var instructionLocale = string.IsNullOrWhiteSpace(locale) ? defaultLocale : locale.Trim().ToLowerInvariant();
        if (!DefaultLocales.InstructionLocales.Contains(instructionLocale) || targetLang == instructionLocale ||
            await languages.FindActiveByCodeAsync(targetLang, ct) is null)
            return (DomainFailure)ValidationFailure.ForField("language", "Unsupported lookup language or locale.");

        var published = lessonId is { } id
            ? await repository.GetPublishedLessonAsync(id, LanguageCode.FromTrusted(targetLang), ct)
            : null;
        var lesson = published?.Lesson;
        if ((lessonId.HasValue && lesson is null) || (version.HasValue && lesson?.Version != version))
            return (DomainFailure)new ConflictFailure("vocabulary.lesson_changed", "Reload the published lesson before looking up a word.");
        var excerpt = string.IsNullOrWhiteSpace(context) ? cleanedTerm : context.Trim().Normalize();

        var lang = LanguageCode.FromTrusted(targetLang);
        var cleaned = UserWord.LookupKey(cleanedTerm);
        var saved = await repository.FindWordAsync(userId, lang, cleaned, instructionLocale, ct);

        // The player builds its cards from these exact pairs. Prefer them even over a cached AI guess.
        if (published is not null && HandbookLookup.Find(published, cleanedTerm, instructionLocale) is { } card)
        {
            return new LexemeLookupDto(cleanedTerm, cleanedTerm, targetLang, card.Translation,
                cleanedTerm.Contains(' ') ? "phrase" : "word", published.LevelCode, card.Ipa, null,
                excerpt, "Lesson", null, saved?.Id);
        }

        var hasContext = !string.Equals(excerpt, cleanedTerm, StringComparison.Ordinal);
        if (!contextual)
        {
            var normalized = normalizerRegistry.Resolve(targetLang).Normalize(cleaned);
            var lexeme = await repository.FindLexemeAsync(lang, normalized, instructionLocale, lessonId, ct);
            if (lexeme is not null && lexeme.Translations.SingleOrDefault() is { } translation)
            {
                var example = lexeme.LessonLinks.FirstOrDefault()?.ContextExample;
                return new LexemeLookupDto(cleanedTerm, lexeme.Lemma, targetLang, translation.Translation,
                    lexeme.PartOfSpeech, lexeme.LevelCode, lexeme.PronunciationIpa, translation.Notes,
                    string.IsNullOrWhiteSpace(context) ? example ?? lexeme.Lemma : excerpt, "Lexeme", lexeme.Id, saved?.Id);
            }
            if (saved is not null)
                return new LexemeLookupDto(cleanedTerm, saved.Lemma, targetLang, saved.Translation,
                    saved.PartOfSpeech, saved.LevelCode, saved.PronunciationIpa, null,
                    string.IsNullOrWhiteSpace(context) ? saved.Example : excerpt, "Dictionary", saved.LexemeId, saved.Id);
        }
        if (contextual != hasContext)
            return (DomainFailure)ValidationFailure.ForField("context", "Choose contextual AI or request just the term.");

        var aiOutcome = await aiTranslator.TranslateAsync(
            userId,
            new TranslateTextRequest(
                SourceLanguage: targetLang,
                TargetLanguage: instructionLocale,
                Text: cleanedTerm,
                LevelCode: userContext.LevelCode,
                Context: contextual ? excerpt : null,
                InstructionLocale: instructionLocale,
                Operation: contextual ? TranslationOperations.Contextual : TranslationOperations.Plain),
            traceId,
            ct, lesson is null ? null : new LessonTranslationScope(lesson.Id, lesson.Version, lesson.PublishedRevisionId));

        if (aiOutcome.Value is TranslationResultDto aiResult)
        {
            var dto = new LexemeLookupDto(
                Term: cleanedTerm,
                Lemma: cleanedTerm,
                TargetLanguage: targetLang,
                Translation: aiResult.Translation,
                PartOfSpeech: string.Empty,
                LevelCode: aiResult.LevelCode,
                PronunciationIpa: null,
                GrammarNote: null,
                ContextExample: excerpt,
                Source: aiResult.Provider,
                LexemeId: null,
                SavedUserWordId: saved?.Id);

            return dto;
        }

        return (DomainFailure)aiOutcome.Value!;
    }
}
