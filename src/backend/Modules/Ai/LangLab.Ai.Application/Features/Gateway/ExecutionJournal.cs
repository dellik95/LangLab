using System.Diagnostics;
using System.Diagnostics.Metrics;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Application.Features.Gateway;

internal sealed class ExecutionJournal(IExecutionJournal journal, IAiChatProvider provider, ILogger logger)
{
    private static readonly Meter AiMeter = new("LangLab.Ai.Gateway", "1.0.0");
    private static readonly Counter<long> RequestCounter = AiMeter.CreateCounter<long>("langlab.ai.requests");
    private static readonly Histogram<double> DurationHistogram = AiMeter.CreateHistogram<double>("langlab.ai.duration_ms", "ms");
    private static readonly Counter<long> TokenCounter = AiMeter.CreateCounter<long>("langlab.ai.tokens");

    public async Task LogExecutionAsync(
        AgentRunRequest request,
        AgentVersion agent,
        PromptRenderParameters parameters,
        int inputTokens,
        int outputTokens,
        decimal costUsd,
        int durationMs,
        AiExecutionStatus status,
        string? errorCode,
        string traceId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var log = AiExecutionLog.Create(
            request.UserId,
            request.RequestId,
            agent.AgentKey,
            agent.Id,
            provider.ProviderName,
            agent.Model,
            agent.PromptVersion,
            parameters.TargetLanguage,
            parameters.InstructionLocale,
            parameters.LevelCode,
            inputTokens,
            outputTokens,
            costUsd,
            durationMs,
            status,
            errorCode,
            traceId,
            nowUtc);

        try
        {
            await journal.AddExecutionLogAsync(log, cancellationToken);
        }
        catch (Exception ex)
        {
            // Diagnostics must not invalidate an already committed usage receipt.
            logger.LogWarning("AI journal unavailable. Trace={TraceId} Error={ErrorType}", traceId, ex.GetType().Name);
            RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "journal_error", durationMs, 0);
        }
    }

    public static void RecordMetric(string agentKey, string model, string providerName, string status, double durationMs, int tokens)
    {
        var tags = new TagList
        {
            { "agent", agentKey },
            { "model", model },
            { "provider", providerName },
            { "status", status }
        };

        RequestCounter.Add(1, tags);
        DurationHistogram.Record(durationMs, tags);
        if (tokens > 0)
        {
            TokenCounter.Add(tokens, tags);
        }
    }
}
