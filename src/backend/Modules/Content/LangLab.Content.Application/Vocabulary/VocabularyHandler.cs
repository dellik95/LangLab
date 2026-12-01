using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Application.Vocabulary;

public sealed class VocabularyHandler(
    IVocabularyRepository repository,
    LanguageNormalizerRegistry normalizerRegistry,
    StudentProgressHandler progressHandler,
    TimeProvider? timeProvider = null,
    IMistakeRepository? mistakeRepository = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    // --- Instant Lexeme Lookup for Tap-to-Translate (#122 [UX01]) ---

    public async Task<LexemeLookupDto?> LookupLexemeAsync(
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

        if (matchedLexeme is not null)
        {
            var translation = matchedLexeme.Translations.FirstOrDefault(t =>
                    string.Equals(t.InstructionLocale, normalizedLocale, StringComparison.OrdinalIgnoreCase))
                ?? matchedLexeme.Translations.FirstOrDefault();

            var savedWord = userWords.FirstOrDefault(w =>
                w.LexemeId == matchedLexeme.Id
                || IsLexemeTermMatch(w.Lemma, normalizedTerm, normalizer));

            return new LexemeLookupDto(
                Term: cleaned,
                Lemma: matchedLexeme.Lemma,
                TargetLanguage: lang.Value,
                Translation: translation?.Translation ?? cleaned,
                PartOfSpeech: matchedLexeme.PartOfSpeech,
                LevelCode: matchedLexeme.LevelCode,
                PronunciationIpa: matchedLexeme.PronunciationIpa,
                GrammarNote: translation?.Notes,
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

    public async Task<Guid?> FindSavedUserWordIdAsync(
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

    // --- Personal Dictionary (#34 [V01]) ---

    public async Task<DictionaryResponseDto> GetDictionaryAsync(
        Guid userId,
        string targetLanguageCode,
        string? search = null,
        string? topic = null,
        string? levelCode = null,
        string? statusFilter = null,
        bool favoritesOnly = false,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var allWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);

        var dueCount = 0;
        var masteredCount = 0;
        var addedThisWeek = 0;
        var weekAgo = nowUtc.AddDays(-7);

        var mappedAll = allWords.Select(w =>
        {
            var rs = w.ReviewState;
            var dueAt = rs?.DueAtUtc ?? nowUtc;
            var intervalDays = rs?.IntervalDays ?? 0;
            var state = rs?.State ?? SrsCardState.New;
            var reps = rs?.Repetitions ?? 0;
            var isDue = dueAt <= nowUtc;
            var isMastered = state == SrsCardState.Review && intervalDays >= 7.0;

            if (isDue) dueCount++;
            if (isMastered) masteredCount++;
            if (w.CreatedAtUtc >= weekAgo) addedThisWeek++;

            return new UserWordDto(
                w.Id,
                w.TargetLanguage.Value,
                w.LexemeId,
                w.Lemma,
                w.Translation,
                w.Example,
                w.Topic,
                w.LevelCode,
                w.PartOfSpeech,
                w.PronunciationIpa,
                w.SourceType,
                w.SourceId,
                w.IsFavorite,
                state,
                dueAt,
                intervalDays,
                reps,
                isDue,
                isMastered,
                w.CreatedAtUtc);
        }).ToArray();

        var topics = mappedAll
            .Select(w => w.Topic)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t)
            .ToArray();

        IEnumerable<UserWordDto> filtered = mappedAll;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(w =>
                w.Lemma.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.Translation.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.Example.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(topic))
        {
            filtered = filtered.Where(w => string.Equals(w.Topic, topic.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(levelCode))
        {
            filtered = filtered.Where(w => string.Equals(w.LevelCode, levelCode.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (favoritesOnly)
        {
            filtered = filtered.Where(w => w.IsFavorite);
        }

        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            filtered = statusFilter.Trim().ToLowerInvariant() switch
            {
                "due" => filtered.Where(w => w.IsDue),
                "mastered" => filtered.Where(w => w.IsMastered),
                "learning" => filtered.Where(w => !w.IsMastered),
                _ => filtered
            };
        }

        return new DictionaryResponseDto(
            lang.Value,
            new DictionarySummaryDto(mappedAll.Length, dueCount, masteredCount, addedThisWeek),
            topics,
            filtered.OrderByDescending(w => w.CreatedAtUtc).ToArray());
    }

    public async Task<Outcome<UserWordDto>> SaveWordAsync(
        Guid userId,
        SaveUserWordRequest request,
        string defaultTargetLanguage,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(request.TargetLanguage ?? defaultTargetLanguage);
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();

        string lemma;
        string translation;
        string? example = request.Example;
        string? topic = request.Topic;
        string? levelCode = request.LevelCode;
        string? partOfSpeech = request.PartOfSpeech;
        string? ipa = request.PronunciationIpa;
        var sourceType = request.SourceType;
        Guid? lexemeId = request.LexemeId;

        if (lexemeId is { } lid)
        {
            // Idempotent save from a Lexeme (lesson or starter list)
            var existing = await repository.FindUserWordByLexemeAsync(userId, lid, cancellationToken);
            if (existing is not null)
            {
                return MapUserWordDto(existing, nowUtc);
            }

            var lexeme = await repository.FindLexemeByIdAsync(lid, cancellationToken);
            if (lexeme is null)
            {
                return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LexemeNotFound, "Lexeme not found.");
            }

            var tr = lexeme.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                ?? lexeme.Translations.FirstOrDefault();

            langCode = lexeme.TargetLanguage.Value;
            lemma = lexeme.Lemma;
            translation = string.IsNullOrWhiteSpace(request.Translation) ? (tr?.Translation ?? lexeme.Lemma) : request.Translation;
            example = string.IsNullOrWhiteSpace(request.Example)
                ? lexeme.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty
                : request.Example;
            levelCode ??= lexeme.LevelCode;
            partOfSpeech ??= lexeme.PartOfSpeech;
            ipa ??= lexeme.PronunciationIpa;
            if (sourceType == WordSourceType.Manual)
            {
                sourceType = WordSourceType.Lesson;
            }
        }
        else
        {
            lemma = request.Lemma ?? string.Empty;
            translation = request.Translation ?? string.Empty;
        }

        var createOutcome = UserWord.Create(
            userId,
            LanguageCode.FromTrusted(langCode),
            lemma,
            translation,
            example,
            topic,
            levelCode,
            partOfSpeech,
            ipa,
            sourceType,
            request.SourceId,
            lexemeId,
            nowUtc);

        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var word = (UserWord)createOutcome.Value;
        await repository.AddUserWordAsync(word, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapUserWordDto(word, nowUtc);
    }

    public async Task<int> ImportStarterPackAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();

        var lexemes = await repository.SearchLexemesAsync(lang, query: null, limit: Math.Clamp(limit, 1, 30), cancellationToken);
        var existingWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);
        var existingLexemeIds = existingWords
            .Where(w => w.LexemeId.HasValue)
            .Select(w => w.LexemeId!.Value)
            .ToHashSet();

        var added = 0;
        foreach (var lexeme in lexemes)
        {
            if (existingLexemeIds.Contains(lexeme.Id))
            {
                continue;
            }

            var tr = lexeme.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                ?? lexeme.Translations.FirstOrDefault();

            var outcome = UserWord.Create(
                userId,
                lang,
                lexeme.Lemma,
                tr?.Translation ?? lexeme.Lemma,
                lexeme.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty,
                topic: $"CEFR {lexeme.LevelCode}",
                lexeme.LevelCode,
                lexeme.PartOfSpeech,
                lexeme.PronunciationIpa,
                WordSourceType.StarterPack,
                sourceId: lexeme.LevelCode,
                lexeme.Id,
                nowUtc);

            if (outcome.Value is UserWord uw)
            {
                await repository.AddUserWordAsync(uw, cancellationToken);
                added++;
            }
        }

        if (added > 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    public async Task<Outcome<UserWordDto>> PatchWordAsync(
        Guid userId,
        Guid userWordId,
        PatchUserWordRequest request,
        CancellationToken cancellationToken = default)
    {
        var word = await repository.FindUserWordByIdAsync(userWordId, cancellationToken);
        if (word is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.UserWordNotFound, "Word not found.");
        }

        if (word.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.UserWordForbidden, "You cannot modify another user's word.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        word.UpdatePersonalFields(
            request.Translation,
            request.Example,
            request.Topic,
            request.LevelCode,
            request.IsFavorite,
            nowUtc);
        await repository.SaveChangesAsync(cancellationToken);

        return MapUserWordDto(word, nowUtc);
    }

    public async Task<CommandOutcome> DeleteWordAsync(
        Guid userId,
        Guid userWordId,
        CancellationToken cancellationToken = default)
    {
        var word = await repository.FindUserWordByIdAsync(userWordId, cancellationToken);
        if (word is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.UserWordNotFound, "Word not found.");
        }

        if (word.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.UserWordForbidden, "You cannot delete another user's word.");
        }

        await repository.RemoveUserWordAsync(word, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }

    // --- FSRS-5 Flashcards & Spaced Repetition (#35 [V02]) ---

    public async Task<DueReviewsQueueDto> GetDueReviewsAsync(
        Guid userId,
        string targetLanguageCode,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var take = Math.Clamp(limit ?? VocabularyLimits.DefaultDueQueueLimit, 1, VocabularyLimits.MaxDueQueueLimit);

        var allWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);
        var dueWords = allWords
            .Where(w => (w.ReviewState?.DueAtUtc ?? nowUtc) <= nowUtc)
            .OrderBy(w => w.ReviewState?.DueAtUtc ?? nowUtc)
            .ThenBy(w => w.CreatedAtUtc)
            .ToArray();

        var cards = dueWords
            .Take(take)
            .Select(w =>
            {
                var fsrsState = w.ReviewState?.ToFsrs5State() ?? Fsrs5Scheduler.CreateInitial(nowUtc);
                var preview = Fsrs5Scheduler.Preview(fsrsState, nowUtc);
                return new DueReviewCardDto(
                    w.Id,
                    w.TargetLanguage.Value,
                    w.Lemma,
                    w.Translation,
                    w.Example,
                    BuildClozeSentence(w.Example, w.Lemma),
                    w.Topic,
                    w.LevelCode,
                    w.PartOfSpeech,
                    w.PronunciationIpa,
                    w.IsFavorite,
                    fsrsState.State,
                    fsrsState.Repetitions,
                    fsrsState.Lapses,
                    fsrsState.DueAtUtc,
                    new SrsIntervalPreviewDto(preview.AgainMinutes, preview.HardDays, preview.GoodDays, preview.EasyDays));
            })
            .ToArray();

        return new DueReviewsQueueDto(
            lang.Value,
            VocabularyLimits.Fsrs5AlgorithmVersion,
            dueWords.Length,
            allWords.Count,
            cards);
    }

    public async Task<Outcome<RateReviewCardResponse>> RateCardAsync(
        Guid userId,
        Guid userWordId,
        RateReviewCardRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RequestId) || request.RequestId.Trim().Length > ExerciseLimits.RequestIdMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("requestId", "A unique requestId is required.");
        }

        var trimmedReqId = request.RequestId.Trim();
        var existingEvent = await repository.FindReviewEventByRequestIdAsync(userId, trimmedReqId, cancellationToken);
        if (existingEvent is not null)
        {
            var wordForDup = await repository.FindUserWordByIdAsync(existingEvent.UserWordId, cancellationToken);
            return new RateReviewCardResponse(
                existingEvent.UserWordId,
                existingEvent.Rating,
                existingEvent.AlgorithmVersion,
                wordForDup?.ReviewState?.State ?? SrsCardState.Review,
                existingEvent.PreviousDueAtUtc,
                existingEvent.NextDueAtUtc,
                existingEvent.NewIntervalDays,
                DuplicateRequest: true);
        }

        var word = await repository.FindUserWordByIdAsync(userWordId, cancellationToken);
        if (word is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.UserWordNotFound, "Word not found.");
        }

        if (word.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.UserWordForbidden, "You cannot review another user's word.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var reviewState = word.ReviewState ?? UserWordReviewState.CreateInitial(word.Id, nowUtc);
        var previousDue = reviewState.DueAtUtc;
        var scheduled = reviewState.ApplyRating(request.Rating, nowUtc);

        var reviewEvent = WordReviewEvent.Create(
            userId,
            word.Id,
            trimmedReqId,
            request.Rating,
            previousDue,
            scheduled.NextDueAtUtc,
            scheduled.ScheduledIntervalDays,
            nowUtc);

        await repository.AddReviewEventAsync(reviewEvent, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        // Automatically capture SRS Again ratings into Smart Mistakes Review (#123 [UX02])
        if (mistakeRepository is not null)
        {
            var existingMistake = await mistakeRepository.FindAsync(
                userId,
                word.TargetLanguage,
                MistakeSourceType.SrsCard,
                word.Id,
                cancellationToken);

            if (request.Rating == SrsRating.Again)
            {
                if (existingMistake is null)
                {
                    await mistakeRepository.AddAsync(
                        UserMistake.Create(
                            userId,
                            word.TargetLanguage,
                            MistakeSourceType.SrsCard,
                            word.Id,
                            word.Lemma,
                            word.Translation,
                            submittedAnswer: null,
                            nowUtc),
                        cancellationToken);
                }
                else
                {
                    existingMistake.RecordMistake(word.Lemma, word.Translation, submittedAnswer: null, nowUtc);
                }

                await mistakeRepository.SaveChangesAsync(cancellationToken);
            }
            else if (request.Rating is SrsRating.Good or SrsRating.Easy && existingMistake is { IsActive: true })
            {
                existingMistake.RecordCorrectReview(nowUtc);
                await mistakeRepository.SaveChangesAsync(cancellationToken);
            }
        }

        return new RateReviewCardResponse(
            word.Id,
            request.Rating,
            reviewState.AlgorithmVersion,
            reviewState.State,
            previousDue,
            scheduled.NextDueAtUtc,
            scheduled.ScheduledIntervalDays,
            DuplicateRequest: false);
    }

    public async Task<CompleteSrsSessionResponse> CompleteSrsSessionAsync(
        Guid userId,
        CompleteSrsSessionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var (xpAwarded, dailyGoalBonus, totalXp, currentStreak) =
            await progressHandler.RecordSrsSessionCompletionAsync(
                userId,
                request.SessionKey,
                preferences.ActiveTargetLanguage,
                request.DurationSeconds,
                preferences,
                cancellationToken);

        return new CompleteSrsSessionResponse(
            Math.Max(0, request.ReviewedCount),
            xpAwarded,
            dailyGoalBonus,
            totalXp,
            currentStreak);
    }

    // --- Curated Lexeme Catalog & Admin Lexeme Management (#113 [L02a]) ---

    public async Task<IReadOnlyList<LessonLexemeItemDto>> GetCuratedLexemesAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();
        var lexemes = await repository.SearchLexemesAsync(lang, search, limit: 50, cancellationToken);
        var userWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);
        var savedByLexeme = userWords
            .Where(w => w.LexemeId.HasValue)
            .ToDictionary(w => w.LexemeId!.Value, w => w.Id);

        return lexemes.Select((lex, idx) =>
        {
            var tr = lex.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                ?? lex.Translations.FirstOrDefault();
            savedByLexeme.TryGetValue(lex.Id, out var savedId);

            return new LessonLexemeItemDto(
                lex.Id,
                lex.Lemma,
                lex.PartOfSpeech,
                lex.LevelCode,
                lex.PronunciationIpa,
                lex.GrammarAttributesJson,
                tr?.Translation ?? string.Empty,
                tr?.Notes,
                lex.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty,
                idx + 1,
                savedId == Guid.Empty ? null : savedId);
        }).ToArray();
    }

    public async Task<IReadOnlyList<AdminLexemeDto>> SearchAdminLexemesAsync(
        string targetLanguageCode,
        string? query,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var lexemes = await repository.SearchLexemesAsync(lang, query, limit: 50, cancellationToken);
        return lexemes.Select(MapAdminLexeme).ToArray();
    }

    public async Task<Outcome<AdminLexemeDto>> CreateAdminLexemeAsync(
        CreateAdminLexemeRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = LanguageCode.Create(request.TargetLanguage);
        if (langOutcome.Value is DomainFailure langFail)
        {
            return langFail;
        }

        var lang = (LanguageCode)langOutcome.Value;
        var normalizer = normalizerRegistry.Resolve(lang.Value);
        var normalizedLemma = normalizer.Normalize(request.Lemma);
        var pos = string.IsNullOrWhiteSpace(request.PartOfSpeech) ? "phrase" : request.PartOfSpeech.Trim().ToLowerInvariant();

        var existing = await repository.FindLexemeByNormalizedAsync(lang, normalizedLemma, pos, cancellationToken);
        if (existing is not null)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LexemeDuplicate,
                $"Lexeme '{existing.Lemma}' ({existing.PartOfSpeech}) already exists (id: {existing.Id}). Reuse it instead of creating a duplicate.");
        }

        var createOutcome = Lexeme.Create(
            lang,
            request.Lemma,
            normalizedLemma,
            pos,
            request.LevelCode,
            request.GrammarAttributesJson,
            request.PronunciationIpa);

        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var lexeme = (Lexeme)createOutcome.Value;
        if (!string.IsNullOrWhiteSpace(request.TranslationUk))
        {
            lexeme.UpsertTranslation(DefaultLocales.Ukrainian, request.TranslationUk, request.Notes);
        }

        if (!string.IsNullOrWhiteSpace(request.TranslationEn))
        {
            lexeme.UpsertTranslation(DefaultLocales.English, request.TranslationEn, request.Notes);
        }

        await repository.AddLexemeAsync(lexeme, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapAdminLexeme(lexeme);
    }

    public async Task<Outcome<IReadOnlyList<LessonLexemeItemDto>>> GetAdminLessonLexemesAsync(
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

    public async Task<CommandOutcome> ReplaceAdminLessonLexemesAsync(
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

    private static string BuildClozeSentence(string example, string lemma)
    {
        if (string.IsNullOrWhiteSpace(example))
        {
            return string.Empty;
        }

        // Strip leading Spanish article (el/la/los/las/un/una) to find core stem in context sentence
        var core = Regex.Replace(lemma.Trim(), @"^(el|la|los|las|un|una)\s+", string.Empty, RegexOptions.IgnoreCase);
        if (core.Length < 2)
        {
            return example;
        }

        var replaced = Regex.Replace(example, Regex.Escape(core), "_____", RegexOptions.IgnoreCase);
        return string.Equals(replaced, example, StringComparison.Ordinal)
            ? example
            : replaced;
    }

    private static UserWordDto MapUserWordDto(UserWord w, DateTimeOffset nowUtc)
    {
        var rs = w.ReviewState;
        var dueAt = rs?.DueAtUtc ?? nowUtc;
        var intervalDays = rs?.IntervalDays ?? 0;
        var state = rs?.State ?? SrsCardState.New;
        var reps = rs?.Repetitions ?? 0;

        return new UserWordDto(
            w.Id,
            w.TargetLanguage.Value,
            w.LexemeId,
            w.Lemma,
            w.Translation,
            w.Example,
            w.Topic,
            w.LevelCode,
            w.PartOfSpeech,
            w.PronunciationIpa,
            w.SourceType,
            w.SourceId,
            w.IsFavorite,
            state,
            dueAt,
            intervalDays,
            reps,
            dueAt <= nowUtc,
            state == SrsCardState.Review && intervalDays >= 7.0,
            w.CreatedAtUtc);
    }

    private static AdminLexemeDto MapAdminLexeme(Lexeme l) =>
        new(
            l.Id,
            l.TargetLanguage.Value,
            l.Lemma,
            l.NormalizedLemma,
            l.PartOfSpeech,
            l.LevelCode,
            l.GrammarAttributesJson,
            l.PronunciationIpa,
            l.Translations.ToDictionary(t => t.InstructionLocale, t => t.Translation));

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
