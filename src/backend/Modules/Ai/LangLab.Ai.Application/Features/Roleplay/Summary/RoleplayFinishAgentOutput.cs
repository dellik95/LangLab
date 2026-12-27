using System.ComponentModel;

namespace LangLab.Ai.Application.Features.Roleplay.Summary;

public sealed record RoleplayFinishAgentOutput(
    [property: Description("Overall roleplay performance score from 0 to 100.")]
    int OverallScore,
    [property: Description("Whether the learner achieved the main scenario goal.")]
    bool GoalAchieved,
    [property: Description("2-3 strong phrases used by the learner in targetLanguage.")]
    IReadOnlyList<string> StrongPhrases,
    [property: Description("2 actionable improvement tips written strictly in instructionLocale.")]
    IReadOnlyList<string> ImprovementTips,
    [property: Description("1 concise next-step recommendation written strictly in instructionLocale.")]
    string NextStepHint);
