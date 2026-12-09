
namespace LangLab.Ai.Application.Placement;

public sealed record PlacementAgentOutput(
    string RecommendedLevel,
    string Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> FocusAreas);
