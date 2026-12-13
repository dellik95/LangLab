using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Per-request Microsoft Agent Framework <see cref="AIContextProvider"/> that dynamically supplies
/// parameterized pedagogical instructions AND the isolated per-request tool set (<see cref="AITool"/>).
/// Snapshots its inputs defensively and avoids duplicating instructions if already present in the context.
/// </summary>
public sealed class LangLabAgentContextProvider : AIContextProvider
{
    private readonly string _instructions;
    private readonly IReadOnlyList<AITool>? _tools;

    public LangLabAgentContextProvider(
        string renderedIsolatedInstructions,
        IReadOnlyList<AITool>? tools = null)
    {
        _instructions = renderedIsolatedInstructions ?? string.Empty;
        _tools = tools is { Count: > 0 } ? [.. tools] : null;
    }

    protected override ValueTask<AIContext> ProvideAIContextAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        var existingInstructions = context.AIContext?.Instructions;
        var shouldSupplyInstructions = !string.IsNullOrWhiteSpace(_instructions)
            && (string.IsNullOrWhiteSpace(existingInstructions)
                || !existingInstructions.Contains(_instructions, StringComparison.Ordinal));

        return ValueTask.FromResult(new AIContext
        {
            Instructions = shouldSupplyInstructions ? _instructions : null,
            Tools = _tools is { Count: > 0 } ? [.. _tools] : null
        });
    }
}
