using LangLab.Content.Contracts;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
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

        var answers = attempt.Answers
            .Where(a => FindQuestion(a.QuestionId) is { } q && !IsOpenProduction(q))
            .ToArray();
        var total = Math.Max(1, answers.Length);
        var correct = answers.Count(a => a.IsCorrect);
        var scorePercent = (int)Math.Round(correct * 100.0 / total);

        var breakdown = OrderedBands
            .Select(band =>
            {
                var inBand = answers.Where(a => a.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase)).ToArray();
                return new AdaptivePlacementBandScoreDto(band, inBand.Count(a => a.IsCorrect), inBand.Length);
            })
            .Where(b => b.Total > 0)
            .ToArray();

        var recommendedLevel = DetermineObjectiveCefrLevel(breakdown, correct, total);
        var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);

        var summary = isEn
            ? $"You answered {correct} of {answers.Length} adaptive questions correctly ({scorePercent}%). Recommended starting level: {recommendedLevel}."
            : $"Ви дали {correct} правильних відповідей із {answers.Length} адаптивних запитань ({scorePercent}%). Рекомендований стартовий рівень: {recommendedLevel}.";

        var strengths = breakdown
            .Where(b => b.Total > 0 && b.Correct * 100.0 / b.Total >= 65)
            .Select(b => isEn
                ? $"Strong mastery at CEFR {b.LevelCode} ({b.Correct}/{b.Total})."
                : $"Впевнене володіння матеріалом рівня {b.LevelCode} ({b.Correct}/{b.Total}).")
            .Take(3)
            .ToArray();
        if (strengths.Length == 0)
        {
            strengths =
            [
                isEn
                    ? "Clear baseline identified — structured lessons will accelerate your fluency."
                    : "Базовий рівень визначено — системні уроки допоможуть швидко вийти на новий етап."
            ];
        }

        var focusAreas = breakdown
            .Where(b => b.Total > 0 && b.Correct < b.Total)
            .Select(b => isEn
                ? $"Reinforce grammar and vocabulary structures at {b.LevelCode}."
                : $"Зміцніть граматику та лексику рівня {b.LevelCode}.")
            .Take(3)
            .ToArray();
        if (focusAreas.Length == 0)
        {
            focusAreas =
            [
                isEn
                    ? "Practice natural idioms and spontaneous conversation."
                    : "Практикуйте живі ідіоми та спонтанне мовлення."
            ];
        }

        if (attempt.UsesMixedTest)
        {
            var responses = attempt.Answers
                .OrderBy(a => a.AnsweredAtUtc)
                .Select(answer =>
                {
                    var q = FindQuestion(answer.QuestionId);
                    if (q is null) return null;
                    return new PlacementEvidence(
                        q.LevelBand,
                        q.Kind,
                        isEn ? q.PromptEn : q.PromptUk,
                        q.Context,
                        answer.ResponseText ?? (answer.SelectedOptionIndex >= 0 && answer.SelectedOptionIndex < q.Options.Count ? q.Options[answer.SelectedOptionIndex] : null),
                        q.Options.Count > 0 && q.CorrectIndex >= 0 ? q.Options[q.CorrectIndex] : q.Expected);
                })
                .OfType<PlacementEvidence>()
                .ToArray();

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
