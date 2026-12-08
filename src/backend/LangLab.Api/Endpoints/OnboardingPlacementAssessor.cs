using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Placement;
using LangLab.Content.Domain.Entities;

namespace LangLab.Api.Endpoints;

public sealed class OnboardingPlacementAssessor(IAgentRunner runner) : IPlacementAssessor
{
    private static readonly JsonSerializerOptions EvidenceJson = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public async Task<Outcome<PlacementFeedback>> AssessAsync(PlacementAttempt attempt, string objectiveLevel,
        IReadOnlyList<PlacementEvidence> responses, string? selfNote, CancellationToken cancellationToken)
    {
        var request = new AgentRunRequest(attempt.UserId, AiAgentKeys.PlacementAssessor,
            $"onboarding:{attempt.Id:N}:{attempt.AssessmentRetries}", attempt.Id.ToString(),
            new PromptRenderParameters(attempt.TargetLanguage.Value, "es-ES", attempt.InstructionLocale, "CEFR", "unassessed"),
            "PLACEMENT_RESPONSES", JsonSerializer.Serialize(new { responses, selfNote }, EvidenceJson),
            $"""
            Baseline CEFR level from diagnostic scoring: {objectiveLevel} (objective items only, which stop at B1).
            Establish the full diagnostic baseline yourself from all responses including the writing.
            Judge task fulfilment, accuracy, vocabulary, cohesion and complexity. Accept valid alternative wording.
            Recommend a starting level from A1 through C1 supported by the evidence. Give one example in a two-sentence summary (up to 35 words).
            Give two strengths and two focus areas, at most eight words each. Output only the requested JSON.
            """, EstimatedTokens: 2200);
        var outcome = await runner.RunStructuredAsync<PlacementFeedback>(request,
            feedback => feedback.RecommendedLevel is "A1" or "A2" or "B1" or "B2" or "C1"
                && !string.IsNullOrWhiteSpace(feedback.Summary) && feedback.Summary.Length <= 1000
                && feedback.Strengths is { Length: > 0 } && feedback.FocusAreas is { Length: > 0 },
            cancellationToken);
        if (outcome.Value is DomainFailure failure) return failure;
        return ((AgentRunResult<PlacementFeedback>)outcome.Value).Output;
    }
}
