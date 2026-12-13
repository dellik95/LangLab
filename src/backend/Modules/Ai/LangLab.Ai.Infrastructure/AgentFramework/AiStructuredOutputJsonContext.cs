using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Placement;
using LangLab.Ai.Application.Roleplay.Summary;
using LangLab.Ai.Application.Roleplay.Turns;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Writing;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Source-generated System.Text.Json serialization context for all frequent LangLab AI structured output DTOs.
/// Reduces reflection overhead and allocations; paired with reflection fallback for custom/test DTOs.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(TranslationAgentOutput))]
[JsonSerializable(typeof(TutorAgentOutput))]
[JsonSerializable(typeof(ExerciseGeneratorAgentOutput))]
[JsonSerializable(typeof(PlacementAgentOutput))]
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
