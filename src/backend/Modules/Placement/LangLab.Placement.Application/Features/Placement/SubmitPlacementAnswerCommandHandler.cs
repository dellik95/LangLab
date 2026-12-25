using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Domain.Enums;
using static LangLab.Placement.Application.Features.Placement.PlacementAssessment;

namespace LangLab.Placement.Application.Features.Placement;

public sealed class SubmitPlacementAnswerCommandHandler(
    IPlacementRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<PlacementAttemptDto>> HandleAsync(
        Guid userId,
        Guid attemptId,
        SubmitPlacementAnswerRequest request,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? userGoals = null)
    {
        var attempt = await repository.FindByIdWithAnswersAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return (DomainFailure)new NotFoundFailure(PlacementErrorCodes.PlacementAttemptNotFound, "Placement attempt not found.");
        }

        if (attempt.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(PlacementErrorCodes.PlacementAttemptForbidden, "You do not have access to this placement attempt.");
        }

        if (attempt.Status != PlacementAttemptStatus.InProgress || ForAttempt(attempt) is not { } assessment)
        {
            return (DomainFailure)new ConflictFailure(PlacementErrorCodes.PlacementAlreadyCompleted, "Placement attempt is already completed.");
        }

        var question = assessment.FindQuestion(request.QuestionId);
        if (question is null)
        {
            return (DomainFailure)ValidationFailure.ForField("questionId", "Unknown placement question ID.");
        }

        if (attempt.Answers.Any(a => string.Equals(a.QuestionId, question.Id, StringComparison.OrdinalIgnoreCase)))
        {
            return assessment.MapDto(attempt, userGoals);
        }

        if (assessment.MapDto(attempt, userGoals).NextQuestion?.Id != question.Id)
            return (DomainFailure)ValidationFailure.ForField("questionId", "Answer the current question first.");

        var text = request.ResponseText?.Trim();
        var index = request.SelectedOptionIndex ?? -1;
        if (!request.IsValidFor(question.Options.Count))
            return (DomainFailure)ValidationFailure.ForField("answer", "Provide a valid answer.");

        var isCorrect = !request.Skipped && (question.Options.Count > 0
            ? index == question.CorrectIndex
            : !string.IsNullOrEmpty(question.Expected) && string.Equals(text, question.Expected, StringComparison.OrdinalIgnoreCase));

        var nextBand = ComputeNextAdaptiveBand(assessment.Bank, attempt.CurrentBand, isCorrect, IsOpenProduction(question));

        attempt.RecordAnswer(
            question.Id,
            question.LevelBand,
            question.Skill,
            question.Options.Count > 0 ? index : -1,
            isCorrect,
            nextBand,
            _timeProvider.GetUtcNow(),
            question.Options.Count == 0 ? text : null);

        if (attempt.Answers.Count == assessment.Bank.ObjectiveCount)
            attempt.SetCurrentBand(PlacementDecision.Evaluate(attempt, assessment).Level);

        await repository.SaveChangesAsync(cancellationToken);
        return assessment.MapDto(attempt, userGoals);
    }

    private static string ComputeNextAdaptiveBand(PlacementBank bank, string currentBand, bool wasCorrect, bool isOpenTask)
    {
        if (isOpenTask)
        {
            return currentBand;
        }

        var idx = Array.IndexOf(bank.Bands, currentBand.ToUpperInvariant());
        if (idx < 0) idx = Array.IndexOf(bank.Bands, bank.StartingBand);
        var nextIdx = wasCorrect
            ? Math.Min(bank.Bands.Length - 1, idx + 1)
            : Math.Max(0, idx - 1);
        return bank.Bands[nextIdx];
    }
}
