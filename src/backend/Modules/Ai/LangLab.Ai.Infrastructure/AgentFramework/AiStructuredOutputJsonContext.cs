using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Roleplay.Summary;
using LangLab.Ai.Application.Features.Roleplay.Turns;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;
using LangLab.Placement.Contracts;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Source-generated System.Text.Json serialization context for all frequent LangLab AI structured output DTOs.
/// Reduces reflection overhead and allocations; paired with reflection fallback for custom/test DTOs.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AiTranslationAgentOutput))]
[JsonSerializable(typeof(TutorAgentOutput))]
[JsonSerializable(typeof(ExerciseGeneratorAgentOutput))]
[JsonSerializable(typeof(PlacementFeedback))]
[JsonSerializable(typeof(RoleplayTurnOutput))]
[JsonSerializable(typeof(RoleplayFinishAgentOutput))]
[JsonSerializable(typeof(SpeakingCoachAgentOutput))]
[JsonSerializable(typeof(StudyPlanAgentOutput))]
[JsonSerializable(typeof(WritingCoachAgentOutput))]
public sealed partial class AiStructuredOutputJsonContext : JsonSerializerContext
{
    public static readonly JsonSerializerOptions CombinedOptions = CreateCombinedOptions();

    private static JsonSerializerOptions CreateCombinedOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
            TypeInfoResolver = JsonTypeInfoResolver.Combine(Default, new DefaultJsonTypeInfoResolver())
        };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
