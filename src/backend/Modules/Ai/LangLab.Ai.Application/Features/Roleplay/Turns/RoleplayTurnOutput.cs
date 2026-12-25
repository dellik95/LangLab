using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Roleplay.Turns;

public sealed record RoleplayTurnOutput(
    string Reply,
    string Explanation,
    IReadOnlyList<TutorCorrectionDto> Corrections,
    IReadOnlyList<string> Tips,
    IReadOnlyList<string> CompletedMissionIds,
    IReadOnlyList<string> FollowUpPrompts);
