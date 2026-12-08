using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Placement;

public sealed record PlacementEvidence(string Band, string Kind, string Prompt, string? Context, string? Answer, string? Expected);
public sealed record PlacementFeedback(string RecommendedLevel, string Summary, string[] Strengths, string[] FocusAreas);

public interface IPlacementAssessor
{
    Task<Outcome<PlacementFeedback>> AssessAsync(PlacementAttempt attempt, string objectiveLevel,
        IReadOnlyList<PlacementEvidence> responses, string? selfNote, CancellationToken cancellationToken);
}
