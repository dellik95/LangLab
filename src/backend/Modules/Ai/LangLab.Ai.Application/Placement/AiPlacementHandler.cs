using System.Text;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Placement;

public sealed record PlacementAgentOutput(
    string RecommendedLevel,
    string Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> FocusAreas);

/// <summary>
/// Grades the onboarding diagnostic test deterministically and enriches the result with AI-powered
/// CEFR placement confirmation, personalized strengths, and focus areas (with graceful fallback
/// so onboarding is never blocked if AI is unavailable or quota-limited).
/// </summary>
public sealed class AiPlacementHandler(IAgentRunner agentRunner)
{
    private static readonly HashSet<string> ValidCefrLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    public PlacementTestDto GetTest(string? targetLanguage, string? instructionLocale) =>
        PlacementQuestionBank.BuildClientTest(targetLanguage, instructionLocale);

    public async Task<Outcome<PlacementEvaluationResultDto>> EvaluateAsync(
        Guid userId,
        EvaluatePlacementRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var targetLanguage = string.IsNullOrWhiteSpace(request.TargetLanguage)
            ? "es"
            : request.TargetLanguage.Trim().ToLowerInvariant();
        var isEn = string.Equals(request.InstructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase);
        var instructionLocale = isEn ? "en" : "uk";

        var definitions = PlacementQuestionBank.GetDefinitions(targetLanguage);
        var submittedById = (request.Answers ?? [])
            .GroupBy(a => a.QuestionId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last().SelectedOptionIndex, StringComparer.OrdinalIgnoreCase);

        if (submittedById.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "answers",
                isEn
                    ? "Please answer at least one placement question."
                    : "Будь ласка, дайте відповідь щонайменше на одне запитання тесту.",
                AiErrorCodes.TextRequired);
        }

        var selfNote = (request.SelfNote ?? string.Empty).Trim();
        if (selfNote.Length > 500)
        {
            selfNote = selfNote[..500];
        }

        var correctTotal = 0;
        var bandScores = new Dictionary<string, (int Correct, int Total)>(StringComparer.OrdinalIgnoreCase);
        var summaryBuilder = new StringBuilder();

        foreach (var band in PlacementQuestionBank.OrderedBands)
        {
            bandScores[band] = (0, 0);
        }

        foreach (var q in definitions)
        {
            var hasAnswer = submittedById.TryGetValue(q.Id, out var selectedIdx);
            var isCorrect = hasAnswer && selectedIdx == q.CorrectIndex;
            if (isCorrect)
            {
                correctTotal++;
            }

            var current = bandScores[q.LevelBand];
            bandScores[q.LevelBand] = (current.Correct + (isCorrect ? 1 : 0), current.Total + 1);

            var chosenText = hasAnswer && selectedIdx >= 0 && selectedIdx < q.Options.Count
                ? q.Options[selectedIdx]
                : "(skipped)";
            summaryBuilder.AppendLine(
                $"- [{q.LevelBand} {q.Skill}] {(isCorrect ? "CORRECT" : "INCORRECT")} | chosen: \"{chosenText}\" | expected: \"{q.Options[q.CorrectIndex]}\"");
        }

        var breakdown = PlacementQuestionBank.OrderedBands
            .Select(b => new PlacementLevelBreakdownDto(b, bandScores[b].Correct, bandScores[b].Total))
            .ToArray();

        var scorePercent = definitions.Count == 0
            ? 0
            : (int)Math.Round(correctTotal * 100.0 / definitions.Count);

        var baselineLevel = DetermineBaselineLevel(correctTotal, bandScores, !string.IsNullOrWhiteSpace(selfNote));

        var metadata = $"""
            Placement score: {correctTotal}/{definitions.Count} ({scorePercent}%)
            Baseline CEFR level from diagnostic scoring: {baselineLevel}
            Band breakdown: {string.Join(", ", breakdown.Select(b => $"{b.LevelCode}:{b.Correct}/{b.Total}"))}
            Instruction locale for all feedback: {instructionLocale}
            Detailed question results:
            {summaryBuilder}
            """;

        var userText = string.IsNullOrWhiteSpace(selfNote)
            ? $"Diagnostic answers completed ({correctTotal}/{definitions.Count})."
            : selfNote;

        var runOutcome = await agentRunner.RunStructuredAsync<PlacementAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.PlacementAssessor,
                RequestId: $"placement:{userId:N}:{Guid.NewGuid():N}",
                CorrelationId: traceId,
                PromptParameters: new PromptRenderParameters(
                    TargetLanguage: targetLanguage,
                    TargetVariant: targetLanguage == "es" ? "es-ES" : targetLanguage,
                    InstructionLocale: instructionLocale,
                    LevelScale: "CEFR",
                    LevelCode: baselineLevel),
                UserInputLabel: "LEARNER_PLACEMENT_SAMPLE",
                UntrustedUserText: userText,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: 900,
                MaxOutputTokens: 650),
            output =>
                !string.IsNullOrWhiteSpace(output.RecommendedLevel) &&
                ValidCefrLevels.Contains(output.RecommendedLevel.Trim()) &&
                !string.IsNullOrWhiteSpace(output.Summary),
            cancellationToken);

        if (runOutcome.Value is AgentRunResult<PlacementAgentOutput> aiResult)
        {
            var aiLevel = NormalizeRecommendedLevel(aiResult.Output.RecommendedLevel, baselineLevel);
            var strengths = (aiResult.Output.Strengths ?? [])
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Take(4)
                .ToArray();
            var focusAreas = (aiResult.Output.FocusAreas ?? [])
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Take(4)
                .ToArray();

            return new PlacementEvaluationResultDto(
                RecommendedLevel: aiLevel,
                ScorePercent: scorePercent,
                CorrectCount: correctTotal,
                TotalQuestions: definitions.Count,
                Summary: aiResult.Output.Summary.Trim(),
                Strengths: strengths.Length > 0 ? strengths : BuildFallbackStrengths(breakdown, isEn),
                FocusAreas: focusAreas.Length > 0 ? focusAreas : BuildFallbackFocusAreas(breakdown, isEn),
                Breakdown: breakdown,
                Model: aiResult.Model,
                TraceId: aiResult.TraceId,
                UsedAiEvaluation: true);
        }

        // Graceful deterministic fallback so onboarding never gets stuck if AI provider or quota is unavailable
        return new PlacementEvaluationResultDto(
            RecommendedLevel: baselineLevel,
            ScorePercent: scorePercent,
            CorrectCount: correctTotal,
            TotalQuestions: definitions.Count,
            Summary: BuildFallbackSummary(baselineLevel, correctTotal, definitions.Count, isEn),
            Strengths: BuildFallbackStrengths(breakdown, isEn),
            FocusAreas: BuildFallbackFocusAreas(breakdown, isEn),
            Breakdown: breakdown,
            Model: "diagnostic-fallback",
            TraceId: traceId,
            UsedAiEvaluation: false);
    }

    private static string DetermineBaselineLevel(
        int correctTotal,
        Dictionary<string, (int Correct, int Total)> bands,
        bool hasRichSelfNote)
    {
        if (correctTotal >= 10 && hasRichSelfNote)
        {
            return "C2";
        }

        if (correctTotal >= 9 && bands["C1"].Correct >= 1)
        {
            return "C1";
        }

        if (correctTotal >= 7 && bands["B2"].Correct >= 1)
        {
            return "B2";
        }

        if (correctTotal >= 5 && bands["B1"].Correct >= 1)
        {
            return "B1";
        }

        if (correctTotal >= 3 && bands["A2"].Correct >= 1)
        {
            return "A2";
        }

        return "A1";
    }

    private static string NormalizeRecommendedLevel(string aiLevel, string baselineLevel)
    {
        var normalized = aiLevel.Trim().ToUpperInvariant();
        if (!ValidCefrLevels.Contains(normalized))
        {
            return baselineLevel;
        }

        // Guard against wild AI hallucination (>1 CEFR band away from graded diagnostic baseline)
        string[] order = ["A1", "A2", "B1", "B2", "C1", "C2"];
        var aiIdx = Array.IndexOf(order, normalized);
        var baseIdx = Array.IndexOf(order, baselineLevel);
        if (Math.Abs(aiIdx - baseIdx) > 1)
        {
            return baselineLevel;
        }

        return normalized;
    }

    private static string BuildFallbackSummary(string level, int correct, int total, bool isEn) =>
        isEn
            ? $"You answered {correct} of {total} questions correctly. Based on your mastery across CEFR bands, we recommend starting at {level}."
            : $"Ви дали {correct} правильних відповідей із {total}. За результатами тесту за рівнями CEFR рекомендуємо стартувати з рівня {level}.";

    private static IReadOnlyList<string> BuildFallbackStrengths(
        IReadOnlyList<PlacementLevelBreakdownDto> breakdown,
        bool isEn)
    {
        var mastered = breakdown.Where(b => b.Total > 0 && b.Correct == b.Total).Select(b => b.LevelCode).ToArray();
        if (mastered.Length > 0)
        {
            return
            [
                isEn
                    ? $"Solid confidence on {string.Join(", ", mastered)} core structures."
                    : $"Впевнене володіння базовими конструкціями рівнів {string.Join(", ", mastered)}."
            ];
        }

        return
        [
            isEn
                ? "Great starting motivation — a structured foundation will help you progress quickly."
                : "Чудовий старт — системне вивчення бази допоможе швидко вийти на впевнене спілкування."
        ];
    }

    private static IReadOnlyList<string> BuildFallbackFocusAreas(
        IReadOnlyList<PlacementLevelBreakdownDto> breakdown,
        bool isEn)
    {
        var gaps = breakdown.Where(b => b.Total > 0 && b.Correct < b.Total).Take(2).Select(b => b.LevelCode).ToArray();
        if (gaps.Length > 0)
        {
            return
            [
                isEn
                    ? $"Focus on grammar and everyday expressions at {string.Join(" & ", gaps)}."
                    : $"Зосередьтеся на граматиці та живих фразах рівнів {string.Join(" і ", gaps)}."
            ];
        }

        return
        [
            isEn
                ? "Polish subtle idioms, register, and spontaneous fluency."
                : "Шліфуйте ідіоми, відтінки стилю та спонтанне мовлення."
        ];
    }
}
