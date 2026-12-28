using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Learning;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Placement.Contracts;

namespace LangLab.Ai.Application.Features.Placement;

public sealed class OnboardingPlacementAssessor(IAgentRunner runner) : IPlacementAssessor
{
    private static readonly JsonSerializerOptions EvidenceJson = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public async Task<Outcome<PlacementFeedback>> AssessAsync(PlacementAssessmentContext attempt, string objectiveLevel,
        IReadOnlyList<PlacementEvidence> responses, string? selfNote, CancellationToken cancellationToken)
    {
        var effectiveGoals = LearningGoalCatalog.ResolveEffectiveGoals(attempt.Goals, attempt.Interests);
        var goalsSummary = effectiveGoals.Count > 0
            ? LearningGoalCatalog.FormatGoalsSummary(effectiveGoals, attempt.InstructionLocale)
            : "general fluency";
        var topicsSummary = effectiveGoals.Count > 0
            ? LearningGoalCatalog.FormatTopicsSummary(effectiveGoals, attempt.InstructionLocale)
            : "everyday topics";

        var request = new AgentRunRequest(attempt.UserId, AiAgentKeys.PlacementAssessor,
            $"onboarding:{attempt.Id:N}:{attempt.AssessmentRetries}", attempt.Id.ToString(),
            new PromptRenderParameters(attempt.TargetLanguage, "es-ES", attempt.InstructionLocale, "CEFR", objectiveLevel),
            "PLACEMENT_RESPONSES", JsonSerializer.Serialize(new { responses, selfNote, goals = effectiveGoals.Select(g => g.ToString()), topics = topicsSummary }, EvidenceJson),
            $"""
            Adaptive CEFR diagnostic baseline from 16 objective items (A1-C1): {objectiveLevel}.
            Learner's selected goals: {goalsSummary}. Priority topics: {topicsSummary}.
            Evaluate all objective responses plus the 2 open-production responses (phrase + writing).
            Judge task fulfilment, accuracy, vocabulary, cohesion and complexity. Accept valid alternative wording.
            Recommend a starting level from A1 through C1 supported by the evidence, and align focus areas with the learner's goals ({goalsSummary}).
            Give one example in a two-sentence summary (up to 45 words).
            Give two strengths and two focus areas, at most ten words each. Output only the requested JSON.
            """, EstimatedTokens: 2600);
        var outcome = await runner.RunStructuredAsync<PlacementFeedback>(request,
            feedback => feedback.RecommendedLevel is "A1" or "A2" or "B1" or "B2" or "C1"
                && !string.IsNullOrWhiteSpace(feedback.Summary) && feedback.Summary.Length <= 1000
                && feedback.Strengths is { Length: > 0 } && feedback.FocusAreas is { Length: > 0 },
            cancellationToken);
        if (outcome.Value is DomainFailure failure) return failure;
        return ((AgentRunResult<PlacementFeedback>)outcome.Value).Output;
    }
}
