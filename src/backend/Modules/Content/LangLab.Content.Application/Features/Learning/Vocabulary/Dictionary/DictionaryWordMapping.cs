using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

internal static class DictionaryWordMapping
{
    internal static UserWordDto MapUserWordDto(UserWord w, DateTimeOffset nowUtc)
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
            w.CreatedAtUtc,
            w.DeckLinks.Select(d => d.DeckId).ToArray());
    }
}
