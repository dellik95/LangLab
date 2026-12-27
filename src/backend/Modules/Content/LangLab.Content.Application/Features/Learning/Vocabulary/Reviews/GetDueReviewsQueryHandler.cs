using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;

public sealed class GetDueReviewsQueryHandler(
    IVocabularyReviewRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<DueReviewsQueueDto> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        int? limit = null,
        Guid? deckId = null,
        bool practiceAll = false,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var take = Math.Clamp(limit ?? VocabularyLimits.DefaultDueQueueLimit, 1, VocabularyLimits.MaxDueQueueLimit);

        var allWords = await repository.GetUserWordsAsync(userId, lang, instructionLocale, cancellationToken);
        var scopedWords = deckId is { } did
            ? allWords.Where(w => w.DeckLinks.Any(d => d.DeckId == did)).ToArray()
            : allWords;

        var dueWords = (practiceAll
                ? scopedWords
                : scopedWords.Where(w => (w.ReviewState?.DueAtUtc ?? nowUtc) <= nowUtc))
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
                    new SrsIntervalPreviewDto(preview.AgainMinutes, preview.HardDays, preview.GoodDays, preview.EasyDays),
                    w.ReviewState?.Version ?? 0);
            })
            .ToArray();

        return new DueReviewsQueueDto(
            lang.Value,
            VocabularyLimits.Fsrs5AlgorithmVersion,
            dueWords.Length,
            scopedWords.Count,
            cards);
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
}
