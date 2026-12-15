using System.Text.RegularExpressions;
using LangLab.Ai.Application.Placement;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockPlacementResponses
{
    internal static PlacementAgentOutput Build(string userPrompt, bool isUk)
    {
        var baselineMatch = Regex.Match(userPrompt, @"Baseline CEFR level from diagnostic scoring:\s*(A1|A2|B1|B2|C1|C2)", RegexOptions.IgnoreCase);
        var level = baselineMatch.Success ? baselineMatch.Groups[1].Value.ToUpperInvariant() : "A1";

        var summary = isUk
            ? $"На основі ваших відповідей у тесті оптимальний стартовий рівень — CEFR {level}. Програма автоматично адаптує уроки та вправи саме під цей рівень."
            : $"Based on your diagnostic test answers, your optimal starting level is CEFR {level}. Your curriculum and drills will adapt directly to this level.";

        var strengths = isUk
            ? new[]
            {
                $"Впевнена база для старту на рівні {level}",
                "Розуміння ключових конструкцій у контексті"
            }
            : new[]
            {
                $"Solid foundation to start at CEFR {level}",
                "Good grasp of core structures in context"
            };

        var focusAreas = isUk
            ? new[]
            {
                "Системне відпрацювання дієслівних часів і прийменників",
                "Активне розширення словникового запасу через SRS і діалоги"
            }
            : new[]
            {
                "Consistent practice with verb tenses and prepositions",
                "Expanding active vocabulary through SRS and dialogues"
            };

        return new PlacementAgentOutput(level, summary, strengths, focusAreas);
    }
}
