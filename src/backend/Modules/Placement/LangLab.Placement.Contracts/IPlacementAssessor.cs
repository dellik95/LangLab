using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Placement.Contracts;

public sealed record PlacementEvidence(string Band, string Kind, string Prompt, string? Context, string? Answer, string? Expected);
public sealed record PlacementFeedback(string RecommendedLevel, string Summary, string[] Strengths, string[] FocusAreas);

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
