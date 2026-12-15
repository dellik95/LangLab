using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Placement.PlacementAssessment;

namespace LangLab.Content.Application.Placement;

public sealed class FinishPlacementAttemptCommandHandler(
    IPlacementRepository repository,
    IPlacementAssessor assessor,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<PlacementAttemptDto>> HandleAsync(
        Guid userId,
        Guid attemptId,
        FinishPlacementAttemptRequest? request,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? userGoals = null,
        IReadOnlyList<string>? userInterests = null)
    {
        var attempt = await repository.FindByIdWithAnswersAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.PlacementAttemptNotFound, "Placement attempt not found.");
        }

        if (attempt.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.PlacementAttemptForbidden, "You do not have access to this placement attempt.");
        }

        if (attempt.Status == PlacementAttemptStatus.Completed)
        {
            return MapDto(attempt, userGoals);
        }

        if (attempt.Status != PlacementAttemptStatus.InProgress || !MapDto(attempt, userGoals).ReadyToFinish)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.PlacementAlreadyCompleted, "Complete all questions before evaluation.");

        var (recommendedLevel, scorePercent, correct, summary, strengths, focusAreas, breakdown) = PlacementDecision.Evaluate(attempt);
        if (attempt.UsesMixedTest)
        {
            var responses = PlacementDecision.Evidence(attempt);
            if (request is not null && !request.HasValidNote())
                return (DomainFailure)ValidationFailure.ForField("selfNote", "Maximum length is 500 characters.");

            var evaluation = await assessor.AssessAsync(
                new PlacementAssessmentContext(
                    attempt.Id,
                    attempt.UserId,
                    attempt.TargetLanguage.Value,
                    attempt.InstructionLocale,
                    attempt.AssessmentRetries,
                    userGoals,
                    userInterests),
                recommendedLevel,
                responses,
                request?.SelfNote?.Trim(),
                cancellationToken);

            if (evaluation.Value is DomainFailure failure)
            {
                if (failure.Value is not ConflictFailure)
                {
                    attempt.RetryAssessment();
                    await repository.SaveChangesAsync(cancellationToken);
                }
                return failure;
            }

            var feedback = (PlacementFeedback)evaluation.Value;
            recommendedLevel = feedback.RecommendedLevel;
            summary = feedback.Summary;
            strengths = feedback.Strengths;
            focusAreas = feedback.FocusAreas;
        }

        attempt.Complete(
            recommendedLevel,
            scorePercent,
            correct,
            summary,
            JsonSerializer.Serialize(strengths, JsonOptions),
            JsonSerializer.Serialize(focusAreas, JsonOptions),
            JsonSerializer.Serialize(breakdown, JsonOptions),
            _timeProvider.GetUtcNow());

        await repository.SaveChangesAsync(cancellationToken);
        return MapDto(attempt, userGoals);
    }
}
