using static LangLab.Content.Application.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Vocabulary.PersonalDictionary;

public sealed class PersonalDictionaryHandler(
    IPersonalDictionaryRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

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
}
