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
        CancellationToken cancellationToken = default)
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
            return MapDto(attempt);
        }

        if (attempt.Status != PlacementAttemptStatus.InProgress || !MapDto(attempt).ReadyToFinish)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.PlacementAlreadyCompleted, "Complete all questions before evaluation.");

        var answers = attempt.Answers.Where(a => !attempt.UsesMixedTest ||
            MixedBank.Any(q => q.Id == a.QuestionId && q.Kind is not ("phrase" or "writing"))).ToArray();
        var total = Math.Max(1, answers.Length);
        var correct = answers.Count(a => a.IsCorrect);
        var scorePercent = (int)Math.Round(correct * 100.0 / total);

        var breakdown = OrderedBands
            .Select(band =>
            {
                var inBand = answers.Where(a => a.LevelBand == band).ToArray();
                return new AdaptivePlacementBandScoreDto(band, inBand.Count(a => a.IsCorrect), inBand.Length);
            })
            .Where(b => b.Total > 0)
            .ToArray();

        var recommendedLevel = DetermineRecommendedLevel(breakdown, correct, total, !string.IsNullOrWhiteSpace(request?.SelfNote));
        var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);

        var summary = isEn
            ? $"You answered {correct} of {answers.Length} adaptive questions correctly ({scorePercent}%). Recommended starting level: {recommendedLevel}."
            : $"Ви дали {correct} правильних відповідей із {answers.Length} адаптивних запитань ({scorePercent}%). Рекомендований стартовий рівень: {recommendedLevel}.";

        var strengths = breakdown
            .Where(b => b.Total > 0 && b.Correct == b.Total)
            .Select(b => isEn
                ? $"Strong mastery at CEFR {b.LevelCode} ({b.Correct}/{b.Total})."
                : $"Впевнене володіння матеріалом рівня {b.LevelCode} ({b.Correct}/{b.Total}).")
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
            var responses = MixedBank.Select(q =>
            {
                var answer = attempt.Answers.Single(a => a.QuestionId == q.Id);
                return new PlacementEvidence(q.LevelBand, q.Kind, isEn ? q.PromptEn : q.PromptUk, q.Context,
                    answer.ResponseText ?? (answer.SelectedOptionIndex >= 0 ? q.Options[answer.SelectedOptionIndex] : null),
                    q.Options.Count > 0 ? q.Options[q.CorrectIndex] : q.Expected);
            }).ToArray();
            if (request is not null && !request.HasValidNote())
                return (DomainFailure)ValidationFailure.ForField("selfNote", "Maximum length is 500 characters.");
            var evaluation = await assessor.AssessAsync(new(attempt.Id, attempt.UserId, attempt.TargetLanguage.Value,
                attempt.InstructionLocale, attempt.AssessmentRetries), recommendedLevel, responses,
                request?.SelfNote?.Trim(), cancellationToken);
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
        return MapDto(attempt);
    }

    private static string DetermineRecommendedLevel(
        IReadOnlyList<AdaptivePlacementBandScoreDto> breakdown,
        int correct,
        int total,
        bool hasSelfNote)
    {
        var byBand = breakdown.ToDictionary(b => b.LevelCode, StringComparer.OrdinalIgnoreCase);

        if (byBand.TryGetValue("C1", out var c1) && c1.Correct >= 2 && correct >= total - 1 && hasSelfNote)
            return "C2";
        if (byBand.TryGetValue("C1", out c1) && c1.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 75)
            return "C1";
        if (byBand.TryGetValue("B2", out var b2) && b2.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 62)
            return "B2";
        if (byBand.TryGetValue("B1", out var b1) && b1.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 50)
            return "B1";
        if (byBand.TryGetValue("A2", out var a2) && a2.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 35)
            return "A2";

        return "A1";
    }
}
