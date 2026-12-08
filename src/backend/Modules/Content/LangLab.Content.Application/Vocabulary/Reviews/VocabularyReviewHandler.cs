using static LangLab.Content.Application.Vocabulary.VocabularyLanguage;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Application.Vocabulary.Reviews;

public sealed class VocabularyReviewHandler(
    IVocabularyReviewRepository repository,
    StudentProgressHandler progressHandler,
    TimeProvider? timeProvider = null,
    IMistakeRepository? mistakeRepository = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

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
        if (!RateReviewCardValidator.HasValidRequestId(request))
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
