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

        var assessment = ForAttempt(attempt);
        if (assessment is null)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.PlacementAlreadyCompleted, "Restart placement with the current question bank.");
        if (attempt.Status == PlacementAttemptStatus.Completed)
            return assessment.MapDto(attempt, userGoals);

        if (attempt.Status != PlacementAttemptStatus.InProgress || !assessment.MapDto(attempt, userGoals).ReadyToFinish)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.PlacementAlreadyCompleted, "Complete all questions before evaluation.");

        var decision = PlacementDecision.Evaluate(attempt, assessment);
        var responses = PlacementDecision.Evidence(attempt, assessment);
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
            decision.Level,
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
        attempt.Complete(
            feedback.RecommendedLevel,
            decision.Percent,
            decision.Correct,
            feedback.Summary,
            JsonSerializer.Serialize(feedback.Strengths, JsonOptions),
            JsonSerializer.Serialize(feedback.FocusAreas, JsonOptions),
            JsonSerializer.Serialize(decision.Breakdown, JsonOptions),
            _timeProvider.GetUtcNow());

        await repository.SaveChangesAsync(cancellationToken);
        return assessment.MapDto(attempt, userGoals);
    }
}
