using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Placement.PlacementAssessment;

namespace LangLab.Content.Application.Placement;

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
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.PlacementAttemptNotFound, "Placement attempt not found.");
        }

        if (attempt.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.PlacementAttemptForbidden, "You do not have access to this placement attempt.");
        }

        if (attempt.Status != PlacementAttemptStatus.InProgress)
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.PlacementAlreadyCompleted, "Placement attempt is already completed.");
        }

        var question = FindQuestion(request.QuestionId);
        if (question is null)
        {
            return (DomainFailure)ValidationFailure.ForField("questionId", "Unknown placement question ID.");
        }

        if (attempt.Answers.Any(a => string.Equals(a.QuestionId, question.Id, StringComparison.OrdinalIgnoreCase)))
        {
            return MapDto(attempt, userGoals);
        }

        if (MapDto(attempt, userGoals).NextQuestion?.Id != question.Id)
            return (DomainFailure)ValidationFailure.ForField("questionId", "Answer the current question first.");

        var text = request.ResponseText?.Trim();
        var index = request.SelectedOptionIndex ?? -1;
        if (!request.IsValidFor(question.Options.Count, attempt.UsesMixedTest))
            return (DomainFailure)ValidationFailure.ForField("answer", "Provide a valid answer.");

        var isCorrect = !request.Skipped && (question.Options.Count > 0
            ? index == question.CorrectIndex
            : !string.IsNullOrEmpty(question.Expected) && string.Equals(text, question.Expected, StringComparison.OrdinalIgnoreCase));

        var isLegacy = question.Id.StartsWith("mix-", StringComparison.OrdinalIgnoreCase);
        var nextBand = isLegacy
            ? LegacyMixedBank[Math.Min(attempt.Answers.Count + 1, LegacyMixedBank.Length - 1)].LevelBand
            : ComputeNextAdaptiveBand(attempt.CurrentBand, isCorrect, IsOpenProduction(question));

        attempt.RecordAnswer(
            question.Id,
            question.LevelBand,
            question.Skill,
            question.Options.Count > 0 ? index : -1,
            isCorrect,
            nextBand,
            _timeProvider.GetUtcNow(),
            question.Options.Count == 0 ? text : null);

        // Right as the objective adaptive phase finishes (question 16 of 18), calibrate the band for the 2 open tasks!
        var objectiveCap = Math.Max(1, attempt.TotalPlannedQuestions - 2);
        if (!isLegacy && attempt.Answers.Count == objectiveCap)
        {
            var calibratedBand = EstimateObjectiveBand(attempt.Answers);
            // Update CurrentBand by recording nothing extra — compute next open task band cleanly
            if (!string.Equals(attempt.CurrentBand, calibratedBand, StringComparison.OrdinalIgnoreCase))
            {
                attempt.SetCurrentBand(calibratedBand);
            }
        }

        await repository.SaveChangesAsync(cancellationToken);
        return MapDto(attempt, userGoals);
    }

    private static string ComputeNextAdaptiveBand(string currentBand, bool wasCorrect, bool isOpenTask)
    {
        if (isOpenTask)
        {
            return currentBand;
        }

        var idx = Array.IndexOf(OrderedBands, currentBand.ToUpperInvariant());
        if (idx < 0) idx = 1;
        var nextIdx = wasCorrect
            ? Math.Min(OrderedBands.Length - 1, idx + 1)
            : Math.Max(0, idx - 1);
        return OrderedBands[nextIdx];
    }
}
