using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Privacy-preserving OpenTelemetry metrics and activity correlation for Microsoft Agent Framework executions.
/// Never records prompts, completions, user text, or tool arguments/results.
/// </summary>
public static class AiAgentTelemetry
{
    public const string SourceName = "LangLab.Ai.AgentFramework";

    public static readonly ActivitySource ActivitySource = new(SourceName, "1.0.0");
    public static readonly Meter Meter = new(SourceName, "1.0.0");

    private static readonly Counter<long> RequestsCounter = Meter.CreateCounter<long>(
        "langlab.ai.agent.requests",
        unit: "{request}",
        description: "Total AI agent executions by outcome.");

    private static readonly Counter<long> ErrorsCounter = Meter.CreateCounter<long>(
        "langlab.ai.agent.errors",
        unit: "{error}",
        description: "AI agent execution errors categorized by error kind/category.");

    private static readonly Histogram<double> DurationHistogram = Meter.CreateHistogram<double>(
        "langlab.ai.agent.duration_ms",
        unit: "ms",
        description: "End-to-end AI agent execution duration in milliseconds.");

    private static readonly Counter<long> InputTokensCounter = Meter.CreateCounter<long>(
        "langlab.ai.agent.tokens.input",
        unit: "{token}",
        description: "Total input tokens consumed by AI agent executions.");

    private static readonly Counter<long> OutputTokensCounter = Meter.CreateCounter<long>(
        "langlab.ai.agent.tokens.output",
        unit: "{token}",
        description: "Total output tokens produced by AI agent executions.");

    private static readonly Counter<long> ToolInvocationsCounter = Meter.CreateCounter<long>(
        "langlab.ai.agent.tool_invocations",
        unit: "{invocation}",
        description: "Total AI tool invocations by tool name and outcome.");

    private static readonly Histogram<double> ToolDurationHistogram = Meter.CreateHistogram<double>(
        "langlab.ai.agent.tool_duration_ms",
        unit: "ms",
        description: "AI tool invocation duration in milliseconds.");

    public static Activity? StartExecutionActivity(
        string agentKey,
        string providerName,
        string modelName,
        string outputMode,
        string correlationId)
    {
        var activity = ActivitySource.StartActivity("ai.agent.execute", ActivityKind.Client);
        if (activity is not null)
        {
            activity.SetTag("langlab.agent.key", agentKey);
            activity.SetTag("langlab.ai.provider", providerName);
            activity.SetTag("langlab.ai.model", modelName);
            activity.SetTag("langlab.ai.output_mode", outputMode);
            activity.SetTag("langlab.correlation_id", correlationId);
        }
        else
        {
            Activity.Current?.SetTag("langlab.correlation_id", correlationId);
        }

        return activity;
    }

    public static void RecordSuccess(
        string agentKey,
        string providerName,
        string modelName,
        string outputMode,
        double durationMs,
        int inputTokens,
        int outputTokens)
    {
        var tags = new TagList
        {
            { "agent", agentKey },
            { "provider", providerName },
            { "model", modelName },
            { "output_mode", outputMode },
            { "outcome", "succeeded" }
        };

        RequestsCounter.Add(1, tags);
        DurationHistogram.Record(durationMs, tags);

        var tokenTags = new TagList
        {
            { "agent", agentKey },
            { "provider", providerName },
            { "model", modelName }
        };

        if (inputTokens > 0)
        {
            InputTokensCounter.Add(inputTokens, tokenTags);
        }

        if (outputTokens > 0)
        {
            OutputTokensCounter.Add(outputTokens, tokenTags);
        }
    }

    public static void RecordError(
        string agentKey,
        string providerName,
        string modelName,
        string outputMode,
        string errorCategory,
        double durationMs)
    {
        var reqTags = new TagList
        {
            { "agent", agentKey },
            { "provider", providerName },
            { "model", modelName },
            { "output_mode", outputMode },
            { "outcome", "failed" }
        };

        RequestsCounter.Add(1, reqTags);
        DurationHistogram.Record(durationMs, reqTags);

        var errTags = new TagList
        {
            { "agent", agentKey },
            { "provider", providerName },
            { "model", modelName },
            { "error_category", errorCategory }
        };

        ErrorsCounter.Add(1, errTags);
    }

    public static void RecordToolInvocation(
        string agentKey,
        string toolName,
        string outcome,
        double durationMs)
    {
        var tags = new TagList
        {
            { "agent", agentKey },
            { "tool", toolName },
            { "outcome", outcome }
        };

        ToolInvocationsCounter.Add(1, tags);
        ToolDurationHistogram.Record(durationMs, tags);
    }
}
