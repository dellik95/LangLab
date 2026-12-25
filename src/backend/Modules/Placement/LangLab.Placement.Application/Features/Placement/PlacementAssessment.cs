using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Learning;
using LangLab.Placement.Domain.Entities;
using LangLab.Placement.Domain.Enums;

namespace LangLab.Placement.Application.Features.Placement;

internal sealed class PlacementAssessment(PlacementBank bank)
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly PlacementAssessment[] Assessments = PlacementBank.LoadAll()
        .OrderByDescending(b => b.Version).Select(b => new PlacementAssessment(b)).ToArray();

    internal static PlacementAssessment? Latest(string language, string scale) =>
        Assessments.FirstOrDefault(item => item.Bank.Supports(language, scale));

    internal static PlacementAssessment? ForAttempt(PlacementAttempt attempt) =>
        Assessments.FirstOrDefault(item => item.Bank.Version == attempt.BankVersion &&
            item.Bank.Language.Equals(attempt.TargetLanguage.Value, StringComparison.OrdinalIgnoreCase));

    internal PlacementBank Bank => bank;
    internal int AdaptiveTotalQuestions => bank.ObjectiveCount + OpenTaskCount;
    private const int OpenTaskCount = 2;

    internal sealed record QuestionDef(
        string Id,
        string LevelBand,
        string Skill,
        string PromptUk,
        string PromptEn,
        string? Context,
        IReadOnlyList<string> Options,
        int CorrectIndex,
        string Kind = "choice",
        string? Expected = null,
        IReadOnlyList<LearningGoal>? Goals = null);

    private readonly QuestionDef[] ObjectiveAdaptiveBank = bank.Questions.Where(q => !IsOpenProduction(q)).ToArray();
    private readonly QuestionDef[] OpenProductionBank = bank.Questions.Where(IsOpenProduction).ToArray();

    internal QuestionDef? FindQuestion(string? questionId) =>
        string.IsNullOrWhiteSpace(questionId)
            ? null
            : bank.Questions.FirstOrDefault(q => string.Equals(q.Id, questionId.Trim(), StringComparison.OrdinalIgnoreCase));

    internal static bool IsOpenProduction(QuestionDef q) => q.Kind is "phrase" or "writing";

    internal PlacementAttemptDto MapDto(PlacementAttempt attempt, IReadOnlyList<string>? userGoals = null)
    {
        var answeredIds = attempt.Answers
            .Select(a => a.QuestionId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var readyToFinish = attempt.Status == PlacementAttemptStatus.InProgress &&
                            answeredIds.Count >= attempt.TotalPlannedQuestions;

        AdaptivePlacementQuestionDto? nextQuestion = null;
        if (attempt.Status == PlacementAttemptStatus.InProgress && !readyToFinish)
        {
            var nextDef = SelectNextAdaptiveQuestion(attempt, answeredIds, userGoals);

            if (nextDef is not null)
            {
                var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);
                nextQuestion = new AdaptivePlacementQuestionDto(
                    nextDef.Id,
                    nextDef.LevelBand,
                    nextDef.Skill,
                    isEn ? nextDef.PromptEn : nextDef.PromptUk,
                    nextDef.Context,
                    nextDef.Options,
                    nextDef.Kind,
                    CanSkip: true);
            }
            else
            {
                readyToFinish = true;
            }
        }

        var strengths = ReadStoredList<string>(attempt.StrengthsJson);
        var focusAreas = ReadStoredList<string>(attempt.FocusAreasJson);
        var breakdown = ReadStoredList<AdaptivePlacementBandScoreDto>(attempt.BreakdownJson);

        return new PlacementAttemptDto(
            attempt.Id,
            attempt.TargetLanguage.Value,
            attempt.InstructionLocale,
            attempt.Status,
            attempt.CurrentBand,
            answeredIds.Count,
            attempt.TotalPlannedQuestions,
            nextQuestion,
            readyToFinish,
            attempt.RecommendedLevel,
            attempt.ScorePercent,
            attempt.CorrectCount,
            attempt.Summary,
            strengths,
            focusAreas,
            breakdown,
            attempt.StartedAtUtc,
            attempt.CompletedAtUtc,
            attempt.UsedAiEvaluation);
    }

    internal QuestionDef? SelectNextAdaptiveQuestion(
        PlacementAttempt attempt,
        HashSet<string> answeredIds,
        IReadOnlyList<string>? userGoals)
    {
        var objectiveCap = bank.ObjectiveCount;
        var answeredCount = answeredIds.Count;

        if (answeredCount >= objectiveCap)
        {
            var desiredKind = answeredCount == objectiveCap ? "phrase" : "writing";
            var openPool = OpenProductionBank
                .Where(q => q.Kind == desiredKind && !answeredIds.Contains(q.Id))
                .ToList();

            var bandOrder = GetBandPreferenceOrder(attempt.CurrentBand);
            foreach (var band in bandOrder)
            {
                var inBand = openPool.Where(q => q.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inBand.Count == 0) continue;

                var goalMatched = PickBestGoalMatch(inBand, userGoals);
                if (goalMatched is not null) return goalMatched;
                return inBand[0];
            }

            return openPool.FirstOrDefault();
        }

        // Questions 1..16: Computer-Adaptive Objective Selection balancing skills & matching user goals
        var usedSkillsInBand = attempt.Answers
            .Where(a => a.LevelBand.Equals(attempt.CurrentBand, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Skill)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var skillCounts = attempt.Answers
            .GroupBy(a => a.Skill, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        foreach (var band in GetBandPreferenceOrder(attempt.CurrentBand))
        {
            var candidates = ObjectiveAdaptiveBank
                .Where(q => q.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase) && !answeredIds.Contains(q.Id))
                .ToList();

            if (candidates.Count == 0) continue;

            return candidates
                .OrderByDescending(q => !usedSkillsInBand.Contains(q.Skill) ? 1 : 0)
                .ThenBy(q => skillCounts.GetValueOrDefault(q.Skill, 0))
                .ThenByDescending(q => GoalMatchScore(q, userGoals))
                .First();
        }

        return ObjectiveAdaptiveBank.FirstOrDefault(q => !answeredIds.Contains(q.Id));
    }

    internal string DetermineObjectiveCefrLevel(
        IReadOnlyList<AdaptivePlacementBandScoreDto> breakdown,
        int totalCorrect,
        int totalObjective)
    {
        if (totalObjective <= 0 || totalCorrect <= 0)
        {
            return bank.Bands[0];
        }

        var overallPct = totalCorrect * 100.0 / totalObjective;
        var byBand = breakdown.ToDictionary(b => b.LevelCode, StringComparer.OrdinalIgnoreCase);

        bool Mastered(string band, double minOverallPct)
        {
            if (overallPct < minOverallPct || !byBand.TryGetValue(band, out var score) || score.Total == 0)
            {
                return false;
            }

            var bandPct = score.Correct * 100.0 / score.Total;
            return bandPct >= bank.MasteryPercent;
        }

        return bank.Bands.Skip(1).Reverse().FirstOrDefault(band => Mastered(band, bank.MinimumScorePercent[band]))
            ?? bank.Bands[0];
    }

    private IReadOnlyList<string> GetBandPreferenceOrder(string currentBand)
    {
        var idx = Array.IndexOf(bank.Bands, currentBand.Trim().ToUpperInvariant());
        if (idx < 0) idx = Array.IndexOf(bank.Bands, bank.StartingBand);

        var order = new List<string>(bank.Bands.Length) { bank.Bands[idx] };
        for (var offset = 1; offset < bank.Bands.Length; offset++)
        {
            if (idx + offset < bank.Bands.Length) order.Add(bank.Bands[idx + offset]);
            if (idx - offset >= 0) order.Add(bank.Bands[idx - offset]);
        }

        return order;
    }

    private static QuestionDef? PickBestGoalMatch(IReadOnlyList<QuestionDef> candidates, IReadOnlyList<string>? userGoals)
    {
        var parsed = LearningGoalCatalog.ParseGoals(userGoals);
        if (parsed.Count == 0)
        {
            return null;
        }

        return candidates
            .OrderByDescending(q => GoalMatchScore(q, parsed))
            .FirstOrDefault(q => GoalMatchScore(q, parsed) > 0);
    }

    private static int GoalMatchScore(QuestionDef question, IReadOnlyList<string>? userGoals) =>
        GoalMatchScore(question, LearningGoalCatalog.ParseGoals(userGoals));

    private static int GoalMatchScore(QuestionDef question, IReadOnlyList<LearningGoal> parsedGoals)
    {
        if (parsedGoals.Count == 0 || question.Goals is null || question.Goals.Count == 0)
        {
            return 0;
        }

        var matches = 0;
        foreach (var goal in parsedGoals)
        {
            if (question.Goals.Contains(goal))
            {
                matches++;
            }
        }

        return matches;
    }

    private static IReadOnlyList<T> ReadStoredList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<T>>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }
}
