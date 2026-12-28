using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public sealed class GetDictionaryQueryHandler(
    IPersonalDictionaryRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<DictionaryResponseDto> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        string? search = null,
        string? topic = null,
        string? levelCode = null,
        string? statusFilter = null,
        bool favoritesOnly = false,
        Guid? deckId = null,
        bool unassignedOnly = false,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var allWords = await repository.GetUserWordsAsync(userId, lang, instructionLocale, cancellationToken);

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
                w.CreatedAtUtc,
                w.DeckLinks.Select(d => d.DeckId).ToArray());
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

        if (deckId is { } did)
        {
            filtered = filtered.Where(w => w.DeckIds is not null && w.DeckIds.Contains(did));
        }
        else if (unassignedOnly)
        {
            filtered = filtered.Where(w => w.DeckIds is null || w.DeckIds.Count == 0);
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
}
