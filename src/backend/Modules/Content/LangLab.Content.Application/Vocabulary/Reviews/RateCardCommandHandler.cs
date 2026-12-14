using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Vocabulary.Reviews;

public sealed class RateCardCommandHandler(
    IVocabularyReviewRepository repository,
    TimeProvider? timeProvider = null,
    IMistakeRepository? mistakeRepository = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<RateReviewCardResponse>> HandleAsync(
        Guid userId,
        Guid userWordId,
        RateReviewCardRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!RateReviewCardValidator.HasValidRequestId(request))
        {
            return (DomainFailure)ValidationFailure.ForField("requestId", "A unique requestId is required.");
        }

        if (!Enum.IsDefined(request.Rating) || request.ExpectedVersion < 0)
            return (DomainFailure)ValidationFailure.ForField(nameof(request.Rating), "Invalid review rating or version.");

        static DomainFailure Stale() => new ConflictFailure(ContentErrorCodes.ReviewStale, "The card changed. Reload the review queue.");
        Outcome<RateReviewCardResponse> Replay(WordReviewEvent existingEvent)
        {
            if (existingEvent.UserWordId != userWordId || existingEvent.Rating != request.Rating ||
                existingEvent.ExpectedVersion != request.ExpectedVersion)
                return (DomainFailure)new ConflictFailure(ContentErrorCodes.ReviewRequestConflict, "Review key already used with different inputs.");
            if (existingEvent.NextState is not { } state) return Stale();
            return new RateReviewCardResponse(
                existingEvent.UserWordId,
                existingEvent.Rating,
                existingEvent.AlgorithmVersion,
                state,
                existingEvent.PreviousDueAtUtc,
                existingEvent.NextDueAtUtc,
                existingEvent.NewIntervalDays,
                DuplicateRequest: true,
                existingEvent.ResultVersion);
        }

        var trimmedReqId = request.RequestId.Trim();
        var existingEvent = await repository.FindReviewEventByRequestIdAsync(userId, trimmedReqId, cancellationToken);
        if (existingEvent is not null) return Replay(existingEvent);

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
        if (request.ExpectedVersion is { } expected && expected != (word.ReviewState?.Version ?? 0))
        {
            var winner = await repository.FindReviewEventByRequestIdAsync(userId, trimmedReqId, cancellationToken);
            return winner is null ? Stale() : Replay(winner);
        }
        var reviewState = word.EnsureReviewState(nowUtc);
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
            nowUtc,
            request.ExpectedVersion,
            reviewState.Version,
            reviewState.State);

        await repository.AddReviewEventAsync(reviewEvent, cancellationToken);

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

            }
            else if (request.Rating is SrsRating.Good or SrsRating.Easy && existingMistake is { IsActive: true })
            {
                existingMistake.RecordCorrectReview(nowUtc);
            }
        }

        if (!await repository.TrySaveReviewAsync(cancellationToken))
        {
            var winner = await repository.FindReviewEventByRequestIdAsync(userId, trimmedReqId, cancellationToken);
            return winner is null ? Stale() : Replay(winner);
        }

        return new RateReviewCardResponse(
            word.Id,
            request.Rating,
            reviewState.AlgorithmVersion,
            reviewState.State,
            previousDue,
            scheduled.NextDueAtUtc,
            scheduled.ScheduledIntervalDays,
            DuplicateRequest: false,
            reviewState.Version);
    }
}
