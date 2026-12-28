using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

internal static class VocabularyDeckMapping
{
    internal static VocabularyDeckDto MapDeckDto(
        VocabularyDeck deck,
        IReadOnlyDictionary<Guid, UserWord> wordsById,
        DateTimeOffset nowUtc)
    {
        var deckWords = deck.Items
            .OrderBy(i => i.Position)
            .Select(i => wordsById.GetValueOrDefault(i.UserWordId))
            .Where(w => w is not null)
            .Cast<UserWord>()
            .ToArray();

        var dueCount = 0;
        var masteredCount = 0;

        foreach (var w in deckWords)
        {
            var rs = w.ReviewState;
            var dueAt = rs?.DueAtUtc ?? nowUtc;
            var intervalDays = rs?.IntervalDays ?? 0;
            var state = rs?.State ?? SrsCardState.New;

            if (dueAt <= nowUtc) dueCount++;
            if (state == SrsCardState.Review && intervalDays >= 7.0) masteredCount++;
        }

        var wordCount = deckWords.Length;
        var masteryPercent = wordCount == 0 ? 0 : (int)Math.Round(masteredCount * 100.0 / wordCount);
        var previewWords = deckWords.Take(4).Select(w => w.Lemma).ToArray();

        return new VocabularyDeckDto(
            deck.Id,
            deck.TargetLanguage.Value,
            deck.Title,
            deck.Description,
            deck.Icon,
            deck.Color,
            deck.IsPinned,
            wordCount,
            dueCount,
            masteredCount,
            masteryPercent,
            previewWords,
            deck.UpdatedAtUtc);
    }
}
