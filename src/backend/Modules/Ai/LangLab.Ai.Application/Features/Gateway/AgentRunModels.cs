using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Application.Features.Gateway;

public sealed record AgentRunRequest(
    Guid UserId,
    string AgentKey,
    string RequestId,
    string CorrelationId,
    PromptRenderParameters PromptParameters,
    string UserInputLabel,
    string UntrustedUserText,
    string? ExtraPromptMetadata = null,
    int EstimatedTokens = 800,
    int MaxOutputTokens = 700,
    bool RequireNativeSchema = false);
public sealed record AgentRunResult<TOutput>(
    TOutput Output,
    string Model,
    string Provider,
    string PromptVersion,
    string LanguageOverrideKey,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd,
    string TraceId,
    bool FromIdempotentCache)
    where TOutput : notnull;
