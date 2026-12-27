using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Roleplay.Turns;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Placement.Contracts;

namespace LangLab.Ai.Application.Features.Gateway;

/// <summary>
/// Central registry of all built-in LangLab AI agent contracts.
/// Eliminates scattered agentKey switches and lets Admin Playground & Golden Eval run
/// with the exact same typed C# contracts and native JSON schemas as production handlers.
/// </summary>
public sealed class AiAgentContractRegistry : IAiAgentContractRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static AiAgentContractRegistry Default { get; } = new();

    private sealed record RegisteredAgent(
        AiAgentContractDescriptor Descriptor,
        Func<IAiChatProvider, AiProviderRequest, CancellationToken, Task<AiProviderResponse<JsonElement>>> Executor);

    private readonly Dictionary<string, RegisteredAgent> _entries;

    public AiAgentContractRegistry()
    {
        var items = new RegisteredAgent[]
        {
            Register<AiTranslationAgentOutput>(
                AiAgentKeys.Translator,
                (sourceLang, targetLang, locale, level) =>
                    $"Direction: {sourceLang} -> {targetLang}\nInstruction locale for all explanations: {locale}\nLevel: {level}"),
            Register<TutorAgentOutput>(
                AiAgentKeys.Tutor,
                (_, targetLang, locale, level) =>
                    $"Instruction locale for all explanations: {locale}\nTarget language: {targetLang}\nLevel: {level}"),
            Register<ExerciseGeneratorAgentOutput>(
                AiAgentKeys.ExerciseGenerator,
                (_, _, locale, level) =>
                    $"Requested exercise count: 2\nRequested exercise type: MultipleChoice\nInstruction locale for all explanations: {locale}\nLevel: {level}"),
            Register<RoleplayTurnOutput>(
                AiAgentKeys.Roleplay,
                (_, _, locale, level) =>
                    $"ACTION=ROLEPLAY_TURN\nScenario: cafe-order\nInstruction locale for all explanations: {locale}\nLevel: {level}"),
            Register<WritingCoachAgentOutput>(
                AiAgentKeys.WritingCoach,
                (_, targetLang, locale, level) =>
                    $"Instruction locale for all explanations: {locale}\nTarget language: {targetLang}\nLevel: {level}"),
            Register<StudyPlanAgentOutput>(
                AiAgentKeys.StudyPlanner,
                (_, _, locale, level) =>
                    $"DAILY_MINUTES_BUDGET: 20\nPUBLISHED_LESSONS: []\nInstruction locale for all explanations: {locale}\nLevel: {level}"),
            Register<SpeakingCoachAgentOutput>(
                AiAgentKeys.SpeakingCoach,
                (_, _, locale, level) =>
                    $"EXPECTED_TEXT: ¡Buenos días! Quiero un café con leche.\nInstruction locale for all explanations: {locale}\nLevel: {level}"),
            Register<PlacementFeedback>(
                AiAgentKeys.PlacementAssessor,
                (_, targetLang, locale, level) =>
                    $"Instruction locale for all explanations: {locale}\nTarget language: {targetLang}\nLevel: {level}")
        };

        _entries = items.ToDictionary(x => x.Descriptor.AgentKey, StringComparer.OrdinalIgnoreCase);
        All = items.Select(x => x.Descriptor).ToArray();
    }

    public IReadOnlyCollection<AiAgentContractDescriptor> All { get; }

    public AiAgentContractDescriptor? TryResolve(string agentKey) =>
        string.IsNullOrWhiteSpace(agentKey)
            ? null
            : _entries.TryGetValue(agentKey.Trim(), out var entry)
                ? entry.Descriptor
                : null;

    public Task<AiProviderResponse<JsonElement>> ExecuteTypedAsJsonAsync(
        IAiChatProvider provider,
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_entries.TryGetValue(request.AgentKey.Trim(), out var entry))
        {
            return entry.Executor(provider, request, cancellationToken);
        }

        // Unregistered/experimental agent key: fall back to dynamic JSON object mode.
        var dynamicRequest = request with { RequireJsonObject = true, RequireNativeSchema = false };
        return provider.CompleteStructuredAsync<JsonElement>(dynamicRequest, cancellationToken);
    }

    private static RegisteredAgent Register<TOutput>(
        string agentKey,
        Func<string, string, string, string, string> metadataBuilder)
        where TOutput : notnull =>
        new(
            new AiAgentContractDescriptor(agentKey, typeof(TOutput), metadataBuilder),
            static async (provider, request, ct) =>
            {
                var typedRequest = request with { RequireNativeSchema = true, RequireJsonObject = true };
                var response = await provider.CompleteStructuredAsync<TOutput>(typedRequest, ct);

                var canonicalJson = !string.IsNullOrWhiteSpace(response.RawContent)
                    ? response.RawContent
                    : response.TypedOutput is not null
                        ? JsonSerializer.Serialize(response.TypedOutput, JsonOptions)
                        : "{}";

                using var doc = JsonDocument.Parse(canonicalJson);
                return new AiProviderResponse<JsonElement>(
                    doc.RootElement.Clone(),
                    canonicalJson,
                    response.InputTokens,
                    response.OutputTokens,
                    response.ProviderName,
                    response.ModelName);
            });
}
