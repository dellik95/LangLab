using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Application.Common.Abstractions;

/// <summary>
/// Single source of truth for resolving effective AI provider call timeouts across
/// production AgentRunner, Admin Playground, and Golden Eval pipelines.
/// </summary>
public static class AiTimeoutPolicy
{
    public const int MinimumTimeoutSeconds = 5;

    public static int ResolveSeconds(IAiGatewayOptions? options, int? versionTimeoutSeconds)
    {
        var configured = options is { Timeout: > 0 }
            ? options.Timeout
            : versionTimeoutSeconds ?? AiLimits.DefaultTimeoutSeconds;

        return Math.Max(MinimumTimeoutSeconds, configured);
    }
}
