using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Microsoft Agent Framework <see cref="AIContextProvider"/> that dynamically supplies
/// parameterized pedagogical instructions AND the configurable per-agent tool set (<see cref="AITool"/>).
/// </summary>
public sealed class LangLabAgentContextProvider(
    string renderedIsolatedInstructions,
    IReadOnlyList<AITool>? tools = null) : AIContextProvider
{
    protected override ValueTask<AIContext> ProvideAIContextAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        return ValueTask.FromResult(new AIContext
        {
            Instructions = renderedIsolatedInstructions,
            Tools = tools is { Count: > 0 } ? [.. tools] : null
        });
    }
}
