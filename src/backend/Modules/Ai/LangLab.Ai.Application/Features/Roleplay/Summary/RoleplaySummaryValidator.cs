namespace LangLab.Ai.Application.Features.Roleplay.Summary;

internal static class RoleplaySummaryValidator
{
    internal static bool ValidateFinishOutput(RoleplayFinishAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.NextStepHint) || (output.StrongPhrases is not null && output.StrongPhrases.Count > 0);
}
