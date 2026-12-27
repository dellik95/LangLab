using System.ComponentModel;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Placement.Contracts;

public sealed record PlacementEvidence(string Band, string Kind, string Prompt, string? Context, string? Answer, string? Expected);
public sealed record PlacementFeedback(
    [property: Description("Recommended CEFR level: A1, A2, B1, B2, C1, or C2 (within 1 step of baseline).")]
    string RecommendedLevel,
    [property: Description("Warm 2-3 sentence diagnostic summary written strictly in instructionLocale.")]
    string Summary,
    [property: Description("2-3 concrete learner strengths written strictly in instructionLocale.")]
    string[] Strengths,
    [property: Description("2-3 actionable next focus areas written strictly in instructionLocale.")]
    string[] FocusAreas);

public sealed record PlacementAssessmentContext(
    Guid Id,
    Guid UserId,
    string TargetLanguage,
    string InstructionLocale,
    int AssessmentRetries,
    IReadOnlyList<string>? Goals = null,
    IReadOnlyList<string>? Interests = null);

public interface IPlacementAssessor
{
    Task<Outcome<PlacementFeedback>> AssessAsync(PlacementAssessmentContext attempt, string objectiveLevel,
        IReadOnlyList<PlacementEvidence> responses, string? selfNote, CancellationToken cancellationToken);
}
