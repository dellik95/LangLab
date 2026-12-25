namespace LangLab.Ai.Application.Features.Roleplay.Summary;

public sealed record RoleplayFinishAgentOutput(
    int OverallScore,
    bool GoalAchieved,
    IReadOnlyList<string> StrongPhrases,
    IReadOnlyList<string> ImprovementTips,
    string NextStepHint);
