using LangLab.Placement.Contracts;
using LangLab.Placement.Domain.Entities;
using static LangLab.Placement.Application.Features.Placement.PlacementAssessment;

namespace LangLab.Placement.Application.Features.Placement;

internal sealed record PlacementDecision(string Level, int Percent, int Correct, AdaptivePlacementBandScoreDto[] Breakdown)
{
    internal static PlacementDecision Evaluate(PlacementAttempt attempt, PlacementAssessment assessment)
    {
        var answers = attempt.Answers
            .Where(a => assessment.FindQuestion(a.QuestionId) is { } q && !IsOpenProduction(q))
            .ToArray();
        var total = Math.Max(1, answers.Length);
        var correct = answers.Count(a => a.IsCorrect);
        var scorePercent = (int)Math.Round(correct * 100.0 / total);

        var breakdown = assessment.Bank.Bands
            .Select(band =>
            {
                var inBand = answers.Where(a => a.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase)).ToArray();
                return new AdaptivePlacementBandScoreDto(band, inBand.Count(a => a.IsCorrect), inBand.Length);
            })
            .Where(b => b.Total > 0)
            .ToArray();

        var level = assessment.DetermineObjectiveCefrLevel(breakdown, correct, total);
        return new(level, scorePercent, correct, breakdown);
    }

    internal static PlacementEvidence[] Evidence(PlacementAttempt attempt, PlacementAssessment assessment)
    {
        var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);
        return attempt.Answers
                .OrderBy(a => a.AnsweredAtUtc)
                .Select(answer =>
                {
                    var q = assessment.FindQuestion(answer.QuestionId);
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
