using System.Text.Json;

namespace LangLab.Ai.Application.Common.Abstractions;

/// <summary>
/// Describes the strongly-typed structured output contract and default playground metadata for a built-in AI agent.
/// </summary>
public sealed record AiAgentContractDescriptor(
    string AgentKey,
    Type OutputType,
    Func<string, string, string, string, string> BuildPlaygroundMetadata);

/// <summary>
/// Registry mapping agent keys to their strongly-typed C# output contracts so Admin Playground,
/// Golden Eval, and runtime gateways share the exact same typed JSON schemas as production.
/// </summary>
public interface IAiAgentContractRegistry
{
    AiAgentContractDescriptor? TryResolve(string agentKey);

    IReadOnlyCollection<AiAgentContractDescriptor> All { get; }

    /// <summary>
    /// Executes the provider call using the agent's registered strongly-typed output contract
    /// (enforcing its native JSON Schema), returning the response with canonical <see cref="JsonElement"/> payload.
    /// Falls back to untyped <see cref="JsonElement"/> only for unregistered custom agent keys.
    /// </summary>
    Task<AiProviderResponse<JsonElement>> ExecuteTypedAsJsonAsync(
        IAiChatProvider provider,
        AiProviderRequest request,
        CancellationToken cancellationToken = default);
}
