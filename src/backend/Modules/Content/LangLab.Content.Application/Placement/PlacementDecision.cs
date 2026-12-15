using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Placement.PlacementAssessment;

namespace LangLab.Content.Application.Placement;

internal sealed record PlacementDecision(string Level, int Percent, int Correct, string Summary, string[] Strengths,
    string[] Focus, AdaptivePlacementBandScoreDto[] Breakdown)
{
    private const int StrengthPercent = 65;
    private const int MaxFeedbackItems = 3;

    internal static PlacementDecision Evaluate(PlacementAttempt attempt)
    {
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
            .Where(b => b.Total > 0 && b.Correct * 100.0 / b.Total >= StrengthPercent)
            .Select(b => isEn
                ? $"Strong mastery at CEFR {b.LevelCode} ({b.Correct}/{b.Total})."
                : $"Впевнене володіння матеріалом рівня {b.LevelCode} ({b.Correct}/{b.Total}).")
            .Take(MaxFeedbackItems)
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
            .Take(MaxFeedbackItems)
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

        return new(recommendedLevel, scorePercent, correct, summary, strengths, focusAreas, breakdown);
    }

    internal static PlacementEvidence[] Evidence(PlacementAttempt attempt)
    {
        var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);
        return attempt.Answers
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
    }
}
