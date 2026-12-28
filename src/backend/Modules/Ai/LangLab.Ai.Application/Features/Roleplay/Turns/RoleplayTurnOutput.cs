using System.ComponentModel;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Roleplay.Turns;

public sealed record RoleplayTurnOutput(
    [property: Description("Natural in-character response in targetLanguage advancing the scenario.")]
    string Reply,
    [property: Description("Optional brief coaching note written strictly in instructionLocale.")]
    string Explanation,
    [property: Description("Grammar or phrasing fixes for learner errors; empty array if none.")]
    IReadOnlyList<TutorCorrectionDto> Corrections,
    [property: Description("1-2 concise practical tips written strictly in instructionLocale.")]
    IReadOnlyList<string> Tips,
    [property: Description("IDs of scenario missions satisfied so far.")]
    IReadOnlyList<string> CompletedMissionIds,
    [property: Description("2 short natural reply ideas in targetLanguage.")]
    IReadOnlyList<string> FollowUpPrompts);
