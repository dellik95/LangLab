using System.Diagnostics;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Safety;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Infrastructure.AgentFramework;

public sealed record LangLabAgentMiddlewareContext(
    string AgentKey,
    string ModelName,
    string CorrelationId,
    string InstructionLocale,
    Func<CancellationToken, Task<bool>>? QuotaPreCheck = null);

/// <summary>
/// Agent Framework middleware for safe, privacy-preserving execution logging (model, duration, tokens, traceId;
/// never logs raw student text) + OpenTelemetry wrapping with sensitive data disabled.
/// </summary>
public sealed class LangLabTelemetryAgentMiddleware(
    AIAgent innerAgent,
    LangLabAgentMiddlewareContext context,
    ILogger logger) : DelegatingAIAgent(innerAgent)
{
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var response = await InnerAgent.RunAsync(messages, session, options, cancellationToken);
            sw.Stop();
            logger.LogInformation(
                "AgentFramework run completed: agent={AgentKey} model={Model} durationMs={DurationMs} inputTokens={InputTokens} outputTokens={OutputTokens} traceId={TraceId}",
                context.AgentKey,
                context.ModelName,
                (int)sw.ElapsedMilliseconds,
                response.Usage?.InputTokenCount ?? 0,
                response.Usage?.OutputTokenCount ?? 0,
                context.CorrelationId);
            return response;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sw.Stop();
            logger.LogWarning(
                "AgentFramework run failed: agent={AgentKey} model={Model} durationMs={DurationMs} errorType={ErrorType} traceId={TraceId}",
                context.AgentKey,
                context.ModelName,
                (int)sw.ElapsedMilliseconds,
                ex.GetType().Name,
                context.CorrelationId);
            throw;
        }
    }
}

/// <summary>
/// Agent Framework middleware enforcing quota pre-check before model invocation.
/// </summary>
public sealed class LangLabQuotaAgentMiddleware(
    AIAgent innerAgent,
    LangLabAgentMiddlewareContext context) : DelegatingAIAgent(innerAgent)
{
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (context.QuotaPreCheck is not null && !await context.QuotaPreCheck(cancellationToken))
        {
            throw new AiProviderException(
                AiProviderErrorKind.RateLimited,
                "AI quota check rejected invocation in Agent Framework middleware.",
                retryAfterSeconds: 60);
        }

        return await InnerAgent.RunAsync(messages, session, options, cancellationToken);
    }
}

/// <summary>
/// Agent Framework middleware enforcing input/output moderation and system-prompt leak protection.
/// </summary>
public sealed class LangLabSafetyAgentMiddleware(
    AIAgent innerAgent,
    IAiContentModerator moderator,
    LangLabAgentMiddlewareContext context) : DelegatingAIAgent(innerAgent)
{
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
        var userCombined = string.Join('\n', messageList.Where(m => m.Role == ChatRole.User).Select(m => m.Text));

        var inputDecision = await moderator.ModerateInputAsync(userCombined, context.InstructionLocale, cancellationToken);
        if (!inputDecision.IsAllowed)
        {
            throw new InvalidOperationException(inputDecision.UserFriendlyMessage ?? "Blocked by Agent Framework input safety middleware.");
        }

        var response = await InnerAgent.RunAsync(messageList, session, options, cancellationToken);
        var outputText = response.Text ?? string.Empty;

        if (PromptInjectionGuard.ContainsSystemPromptLeak(outputText))
        {
            throw new InvalidOperationException("Blocked by Agent Framework system-prompt leak guard.");
        }

        var outputDecision = await moderator.ModerateOutputAsync(outputText, context.InstructionLocale, cancellationToken);
        if (!outputDecision.IsAllowed)
        {
            throw new InvalidOperationException(outputDecision.UserFriendlyMessage ?? "Blocked by Agent Framework output safety middleware.");
        }

        return response;
    }
}
