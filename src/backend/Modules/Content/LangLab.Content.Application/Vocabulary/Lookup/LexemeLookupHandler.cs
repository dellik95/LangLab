using LangLab.Ai.Contracts;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Content.Application.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Vocabulary.Lookup;

public sealed class LexemeLookupHandler(
    ILexemeLookupRepository repository,
    LanguageNormalizerRegistry normalizerRegistry,
    IUserLearningContextReader contextReader,
    IContextualTranslator aiTranslator)
{
    public async Task<Outcome<LexemeLookupDto>> HandleAsync(Guid userId, LookupRequest request,
        string defaultLocale, string traceId, CancellationToken ct)
    {
        var (language, term, context, lessonId, locale) = request;
        if (!request.HasValidTerm())
            return (DomainFailure)ValidationFailure.ForField("term", "A valid term (1-160 chars) is required.", LookupRequest.InvalidTermCode);

        var cleanedTerm = term!.Trim();
        var userContext = await contextReader.GetAsync(userId, language, ct);
        var targetLang = userContext.ActiveTargetLanguage;
        var instructionLocale = !string.IsNullOrWhiteSpace(locale) && (locale.Equals("uk", StringComparison.OrdinalIgnoreCase) || locale.Equals("en", StringComparison.OrdinalIgnoreCase))
            ? locale.Trim().ToLowerInvariant()
            : defaultLocale;

        var published = lessonId is { } id
            ? await repository.GetPublishedLessonAsync(id, LanguageCode.FromTrusted(targetLang), ct)
            : null;
        var lesson = published?.Lesson;
        lessonId = lesson?.Id;
        var excerpt = string.IsNullOrWhiteSpace(context) ? cleanedTerm : context.Trim();

        // The player builds its cards from these exact pairs. Prefer them even over a cached AI guess.
        if (published is not null && HandbookLookup.Find(published, cleanedTerm, instructionLocale) is { } card)
        {
            var savedId = await FindSavedUserWordIdAsync(userId, targetLang, cleanedTerm, ct);
            return new LexemeLookupDto(cleanedTerm, cleanedTerm, targetLang, card.Translation,
                cleanedTerm.Contains(' ') ? "phrase" : "word", published.LevelCode, card.Ipa, null,
                excerpt, "Lesson", null, savedId);
        }

        var publicText = lesson?.IsDemoPreview == true
            && excerpt.Contains(cleanedTerm, StringComparison.Ordinal)
            && new[] { lesson.TheoryText, lesson.ExamplesText, lesson.Title, lesson.Summary }
                .Any(field => field?.Contains(excerpt, StringComparison.Ordinal) == true);

        // 1. Instant local Lexeme / LessonLexeme / Personal Dictionary lookup (<100ms)
        var localHit = await LookupLexemeAsync(
            userId,
            targetLang,
            cleanedTerm,
            instructionLocale,
            lessonId,
            context,
            ct);

        if (localHit is not null)
        {
            return localHit;
        }

        var aiOutcome = await aiTranslator.TranslateAsync(
            userId,
            new TranslateTextRequest(
                SourceLanguage: targetLang,
                TargetLanguage: instructionLocale,
                Text: cleanedTerm,
                LevelCode: userContext.LevelCode,
                Context: string.IsNullOrWhiteSpace(context) ? null : context.Trim(),
                InstructionLocale: instructionLocale,
                RequestId: Guid.NewGuid().ToString("N")),
            traceId,
            ct, publishedLessonText: publicText);

        if (aiOutcome.Value is TranslationResultDto aiResult)
        {
            var firstBreakdown = aiResult.GrammarBreakdown.FirstOrDefault();
            var isMultiWordPhrase = cleanedTerm.Contains(' ', StringComparison.Ordinal);
            var resolvedLemma = isMultiWordPhrase
                ? cleanedTerm
                : (!string.IsNullOrWhiteSpace(firstBreakdown?.Term) ? firstBreakdown.Term : cleanedTerm);
            var savedId = await FindSavedUserWordIdAsync(userId, targetLang, resolvedLemma, ct);
            var dto = new LexemeLookupDto(
                Term: cleanedTerm,
                Lemma: resolvedLemma,
                TargetLanguage: targetLang,
                Translation: aiResult.Translation,
                PartOfSpeech: isMultiWordPhrase ? "phrase" : "word",
                LevelCode: aiResult.LevelCode,
                PronunciationIpa: null,
                GrammarNote: firstBreakdown?.GrammarNote ?? aiResult.Explanation,
                ContextExample: !string.IsNullOrWhiteSpace(context) ? context.Trim() : aiResult.Examples.FirstOrDefault() ?? cleanedTerm,
                Source: aiResult.Provider,
                LexemeId: null,
                SavedUserWordId: savedId);

            return dto;
        }

        return (DomainFailure)aiOutcome.Value!;
    }

    private async Task<LexemeLookupDto?> LookupLexemeAsync(
        Guid userId,
        string targetLanguageCode,
        string term,
        string instructionLocale = "uk",
        Guid? lessonId = null,
        string? contextSentence = null,
        CancellationToken cancellationToken = default)
    {
        var cleaned = CleanLookupTerm(term);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return null;
        }

        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var normalizer = normalizerRegistry.Resolve(lang.Value);
        var normalizedTerm = normalizer.Normalize(cleaned);
        var normalizedLocale = string.Equals(instructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";

        Lexeme? matchedLexeme = null;
        string? matchedExample = null;

        // 1. Check current lesson's linked lexemes first (highest contextual relevance, <10ms)
        if (lessonId is { } lid)
        {
            var lessonPairs = await repository.GetLessonLexemesAsync(lid, cancellationToken);
            foreach (var (link, lexeme) in lessonPairs)
            {
                if (IsLexemeTermMatch(lexeme.Lemma, normalizedTerm, normalizer))
                {
                    matchedLexeme = lexeme;
                    matchedExample = link.ContextExample;
                    break;
                }
            }
        }

        // 2. Fallback to curated Lexemes bank
        if (matchedLexeme is null)
        {
            var candidates = await repository.SearchLexemesAsync(lang, cleaned, limit: 20, cancellationToken);
            matchedLexeme = candidates.FirstOrDefault(l => IsLexemeTermMatch(l.Lemma, normalizedTerm, normalizer));
            if (matchedLexeme is null)
            {
                var broader = await repository.SearchLexemesAsync(lang, null, limit: 100, cancellationToken);
                matchedLexeme = broader.FirstOrDefault(l => IsLexemeTermMatch(l.Lemma, normalizedTerm, normalizer));
            }
        }

        var userWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);

        var translation = matchedLexeme?.Translations.FirstOrDefault(t =>
            string.Equals(t.InstructionLocale, normalizedLocale, StringComparison.OrdinalIgnoreCase));
        if (matchedLexeme is not null && !string.IsNullOrWhiteSpace(translation?.Translation))
        {
            var savedWord = userWords.FirstOrDefault(w =>
                w.LexemeId == matchedLexeme.Id
                || IsLexemeTermMatch(w.Lemma, normalizedTerm, normalizer));

            return new LexemeLookupDto(
                Term: cleaned,
                Lemma: matchedLexeme.Lemma,
                TargetLanguage: lang.Value,
                Translation: translation.Translation,
                PartOfSpeech: matchedLexeme.PartOfSpeech,
                LevelCode: matchedLexeme.LevelCode,
                PronunciationIpa: matchedLexeme.PronunciationIpa,
                GrammarNote: translation.Notes,
                ContextExample: !string.IsNullOrWhiteSpace(contextSentence)
                    ? contextSentence.Trim()
                    : matchedExample ?? matchedLexeme.Lemma,
                Source: "Lexeme",
                LexemeId: matchedLexeme.Id,
                SavedUserWordId: savedWord?.Id);
        }

        // 3. Also check user's personal dictionary before falling back to AI
        var personalMatch = userWords.FirstOrDefault(w => IsLexemeTermMatch(w.Lemma, normalizedTerm, normalizer));
        if (personalMatch is not null)
        {
            return new LexemeLookupDto(
                Term: cleaned,
                Lemma: personalMatch.Lemma,
                TargetLanguage: lang.Value,
                Translation: personalMatch.Translation,
                PartOfSpeech: personalMatch.PartOfSpeech,
                LevelCode: personalMatch.LevelCode,
                PronunciationIpa: personalMatch.PronunciationIpa,
                GrammarNote: null,
                ContextExample: !string.IsNullOrWhiteSpace(contextSentence)
                    ? contextSentence.Trim()
                    : personalMatch.Example,
                Source: "Dictionary",
                LexemeId: personalMatch.LexemeId,
                SavedUserWordId: personalMatch.Id);
        }

        return null;
    }

    private async Task<Guid?> FindSavedUserWordIdAsync(
        Guid userId,
        string targetLanguageCode,
        string term,
        CancellationToken cancellationToken = default)
    {
        var cleaned = CleanLookupTerm(term);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return null;
        }

        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var normalizer = normalizerRegistry.Resolve(lang.Value);
        var normalizedTerm = normalizer.Normalize(cleaned);
        var userWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);
        return userWords.FirstOrDefault(w => IsLexemeTermMatch(w.Lemma, normalizedTerm, normalizer))?.Id;
    }

    private static string CleanLookupTerm(string term) =>
        term.Trim().Trim('¡', '¿', '.', ',', '!', '?', ';', ':', '"', '\'', '«', '»', '(', ')', '[', ']');

    private static bool IsLexemeTermMatch(string lemma, string normalizedTerm, ITextNormalizer normalizer)
    {
        var normLemma = normalizer.Normalize(CleanLookupTerm(lemma));
        if (normalizer.Compare(normLemma, normalizedTerm, AccentPolicy.Lenient).IsMatch)
        {
            return true;
        }

        var strippedArticle = StripLeadingArticle(normLemma);
        if (normalizer.Compare(strippedArticle, normalizedTerm, AccentPolicy.Lenient).IsMatch)
        {
            return true;
        }

        // Match individual token inside short multi-word lexeme when term is >= 4 chars
        if (normalizedTerm.Length >= 4)
        {
            var tokens = normLemma.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length <= 3 && tokens.Any(t => normalizer.Compare(t, normalizedTerm, AccentPolicy.Lenient).IsMatch))
            {
                return true;
            }
        }

        return false;
    }

    private static string StripLeadingArticle(string normalizedLemma)
    {
        foreach (var prefix in new[] { "el ", "la ", "los ", "las ", "un ", "una ", "unos ", "unas " })
        {
            if (normalizedLemma.StartsWith(prefix, StringComparison.Ordinal))
            {
                return normalizedLemma[prefix.Length..];
            }
        }
        return normalizedLemma;
    }

}
