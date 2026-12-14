using System.Diagnostics;
using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Unified Microsoft Agent Framework chat provider backed strictly by DI-injected <see cref="IChatClient"/>.
/// Supports 3 provider-agnostic structured output modes (NativeJsonSchema, JsonObject, TypedResponse),
/// controlled transient retries with tool-side-effect guard, model-aware tokenization fallback,
/// strict safety/quota middleware ordering, and PII-safe OpenTelemetry observability.
/// </summary>
public sealed class AgentFrameworkChatProvider : IAiChatProvider
{
    private readonly IChatClient _chatClient;
    private readonly AiGatewayOptions _options;
    private readonly IAiContentModerator _moderator;
    private readonly ILangLabAiToolRegistry _toolRegistry;
    private readonly ITokenCounter _tokenCounter;
    private readonly IAiModelResolver _modelResolver;
    private readonly AiRetryPolicy _retryPolicy;
    private readonly ILogger<AgentFrameworkChatProvider> _logger;

    public AgentFrameworkChatProvider(
        IChatClient chatClient,
        IOptions<AiGatewayOptions> options,
        IAiContentModerator moderator,
        ILangLabAiToolRegistry toolRegistry,
        ITokenCounter tokenCounter,
        IAiModelResolver modelResolver,
        AiRetryPolicy retryPolicy,
        ILogger<AgentFrameworkChatProvider> logger)
    {
        _chatClient = chatClient;
        _options = options.Value;
        _moderator = moderator;
        _toolRegistry = toolRegistry;
        _tokenCounter = tokenCounter;
        _modelResolver = modelResolver;
        _retryPolicy = retryPolicy;
        _logger = logger;
    }

    /// <summary>
    /// Convenience constructor for tests constructing the provider directly without DI.
    /// </summary>
    public AgentFrameworkChatProvider(
        IChatClient chatClient,
        IOptions<AiGatewayOptions> options,
        IAiContentModerator moderator,
        ILangLabAiToolRegistry toolRegistry,
        ITokenCounter tokenCounter,
        ILogger<AgentFrameworkChatProvider> logger)
        : this(
            chatClient,
            options,
            moderator,
            toolRegistry,
            tokenCounter,
            new AiModelResolver(options),
            new AiRetryPolicy(options),
            logger)
    {
    }

    public string ProviderName => string.IsNullOrWhiteSpace(_options.Provider) ? "ChatClient" : _options.Provider;

    internal static StructuredOutputMode ResolveOutputMode(AiProviderRequest request)
    {
        if (request.RequireNativeSchema)
        {
            return StructuredOutputMode.NativeJsonSchema;
        }

        if (request.RequireJsonObject)
        {
            return StructuredOutputMode.JsonObject;
        }

        return StructuredOutputMode.TypedResponse;
    }

    public async Task<AiProviderResponse<TOutput>> CompleteStructuredAsync<TOutput>(
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
        where TOutput : notnull
    {
        ArgumentNullException.ThrowIfNull(request);

        var effectiveModel = _modelResolver.ResolveEffectiveModel(request.Model);
        var outputMode = ResolveOutputMode(request);
        var outputModeLabel = outputMode.ToString();
        var enabledTools = _toolRegistry.ResolveTools(request.EnabledTools);

        var overallStopwatch = Stopwatch.StartNew();
        using var activity = AiAgentTelemetry.StartExecutionActivity(
            request.AgentKey, ProviderName, effectiveModel, outputModeLabel, request.CorrelationId);

        var middlewareContext = new LangLabAgentMiddlewareContext(
            request.AgentKey,
            effectiveModel,
            request.CorrelationId,
            request.InstructionLocale);

        // Per-request isolated agent pipeline: SystemPrompt, tools, and middleware context are request-scoped
        // so they are never shared or leaked across concurrent requests, users, or agents.
        var agent = BuildRequestAgent(request, enabledTools, middlewareContext);

        try
        {
            var result = await _retryPolicy.ExecuteAsync(
                async (_, ct) =>
                {
                    middlewareContext.ResetAttemptState();
                    return await ExecuteSingleAttemptAsync<TOutput>(
                        agent, request, effectiveModel, outputMode, ct);
                },
                hasExecutedSideEffectTool: () => middlewareContext.HasInvokedTool,
                providerName: ProviderName,
                modelName: effectiveModel,
                correlationId: request.CorrelationId,
                logger: _logger,
                cancellationToken: cancellationToken);

            overallStopwatch.Stop();
            AiAgentTelemetry.RecordSuccess(
                request.AgentKey,
                ProviderName,
                effectiveModel,
                outputModeLabel,
                overallStopwatch.Elapsed.TotalMilliseconds,
                result.InputTokens,
                result.OutputTokens);

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            overallStopwatch.Stop();
            var errorCategory = ex is AiProviderException aiEx
                ? aiEx.DetailCategory ?? aiEx.Kind.ToString().ToLowerInvariant()
                : ex.GetType().Name;

            activity?.SetStatus(ActivityStatusCode.Error, errorCategory);
            AiAgentTelemetry.RecordError(
                request.AgentKey,
                ProviderName,
                effectiveModel,
                outputModeLabel,
                errorCategory,
                overallStopwatch.Elapsed.TotalMilliseconds);

            if (ex is not AiProviderException)
            {
                _logger.LogError(
                    ex,
                    "AI provider non-transient/configuration error: provider={Provider} model={Model} errorType={ErrorType} traceId={TraceId}",
                    ProviderName, effectiveModel, ex.GetType().Name, request.CorrelationId);
            }

            throw;
        }
    }

    private AIAgent BuildRequestAgent(
        AiProviderRequest request,
        IReadOnlyList<AITool> enabledTools,
        LangLabAgentMiddlewareContext middlewareContext)
    {
        // Static agent configuration only in ChatClientAgentOptions (no duplicate ChatOptions here).
        // SystemPrompt & tools are injected strictly through LangLabAgentContextProvider.
        var baseAgent = new ChatClientAgent(
            _chatClient,
            new ChatClientAgentOptions
            {
                Name = $"langlab-{request.AgentKey}",
                AIContextProviders = [new LangLabAgentContextProvider(request.SystemPrompt, enabledTools)]
            });

        // Middleware execution order (outermost -> innermost):
        // 1. OpenTelemetryAgent (EnableSensitiveData = false)
        // 2. LangLabTelemetryAgentMiddleware (privacy-preserving execution logging)
        // 3. LangLabQuotaAgentMiddleware (pre-check BEFORE safety/model/tools)
        // 4. LangLabSafetyAgentMiddleware (input moderation BEFORE model/tools; output & leak check AFTER)
        // 5. Tool invocation middleware (try/finally safe logging, metrics, side-effect flag, leak guard)
        // 6. baseAgent
        return new AIAgentBuilder(baseAgent)
            .Use(inner => new OpenTelemetryAgent(inner, sourceName: AiAgentTelemetry.SourceName)
            {
                EnableSensitiveData = false
            })
            .Use(inner => new LangLabTelemetryAgentMiddleware(inner, middlewareContext, _logger))
            .Use(inner => new LangLabQuotaAgentMiddleware(inner, middlewareContext))
            .Use(inner => new LangLabSafetyAgentMiddleware(inner, _moderator, middlewareContext))
            .Use(async (_, functionContext, next, ct) =>
                await InvokeToolSafelyAsync(request.AgentKey, middlewareContext, functionContext, next, ct))
            .Build();
    }

    private async ValueTask<object?> InvokeToolSafelyAsync(
        string agentKey,
        LangLabAgentMiddlewareContext middlewareContext,
        FunctionInvocationContext functionContext,
        Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
        CancellationToken ct)
    {
        var toolName = functionContext.Function.Name;
        var sw = Stopwatch.StartNew();
        var outcome = "failed";
        string? errorType = null;

        middlewareContext.MarkToolInvoked();

        try
        {
            var result = await next(functionContext, ct);

            // Guard tool results against accidental prompt-leak payloads without logging raw tool values.
            if (result is string textResult && PromptInjectionGuard.ContainsSystemPromptLeak(textResult))
            {
                outcome = "blocked";
                throw new AiProviderException(
                    AiProviderErrorKind.Refused,
                    $"Tool '{toolName}' output blocked by safety policy.",
                    detailCategory: "tool_safety_blocked");
            }

            outcome = "succeeded";
            return result;
        }
        catch (OperationCanceledException)
        {
            outcome = "cancelled";
            errorType = nameof(OperationCanceledException);
            throw;
        }
        catch (Exception ex)
        {
            errorType = ex.GetType().Name;
            throw;
        }
        finally
        {
            sw.Stop();
            AiAgentTelemetry.RecordToolInvocation(agentKey, toolName, outcome, sw.Elapsed.TotalMilliseconds);

            if (errorType is null)
            {
                _logger.LogInformation(
                    "AgentFramework tool invocation completed: agent={AgentKey} tool={ToolName} outcome={Outcome} durationMs={DurationMs} traceId={TraceId}",
                    agentKey, toolName, outcome, (int)sw.ElapsedMilliseconds, middlewareContext.CorrelationId);
            }
            else
            {
                _logger.LogWarning(
                    "AgentFramework tool invocation ended with error: agent={AgentKey} tool={ToolName} outcome={Outcome} errorType={ErrorType} durationMs={DurationMs} traceId={TraceId}",
                    agentKey, toolName, outcome, errorType, (int)sw.ElapsedMilliseconds, middlewareContext.CorrelationId);
            }
        }
    }

    private async Task<AiProviderResponse<TOutput>> ExecuteSingleAttemptAsync<TOutput>(
        AIAgent agent,
        AiProviderRequest request,
        string effectiveModel,
        StructuredOutputMode mode,
        CancellationToken cancellationToken)
        where TOutput : notnull
    {
        var runOptions = BuildRunOptions<TOutput>(request, effectiveModel, mode);

        if (mode == StructuredOutputMode.TypedResponse)
        {
            var typedResponse = await agent.RunAsync<TOutput>(
                message: request.UserPrompt,
                options: runOptions,
                serializerOptions: AiStructuredOutputJsonContext.CombinedOptions,
                cancellationToken: cancellationToken);

            EnsureFinishReasonValid(typedResponse.FinishReason, request.CorrelationId, effectiveModel);
            StructuredOutputParser.ValidateTypedResult(typedResponse.Result, typedResponse.Text);

            var resultObj = typedResponse.Result!;
            var rawText = !string.IsNullOrWhiteSpace(typedResponse.Text)
                ? typedResponse.Text
                : JsonSerializer.Serialize(resultObj, AiStructuredOutputJsonContext.CombinedOptions);

            var (inputTokens, outputTokens) = ResolveUsageTokens(
                typedResponse.Usage, effectiveModel, request.SystemPrompt, request.UserPrompt, rawText);

            return new AiProviderResponse<TOutput>(
                resultObj,
                rawText,
                inputTokens,
                outputTokens,
                ProviderName,
                effectiveModel);
        }

        var response = await agent.RunAsync(request.UserPrompt, options: runOptions, cancellationToken: cancellationToken);
        EnsureFinishReasonValid(response.FinishReason, request.CorrelationId, effectiveModel);

        var (parsed, cleanedJson) = StructuredOutputParser.ParseAndValidate<TOutput>(
            response.Text,
            validateStrictSchema: mode == StructuredOutputMode.NativeJsonSchema);

        var (inTokens, outTokens) = ResolveUsageTokens(
            response.Usage, effectiveModel, request.SystemPrompt, request.UserPrompt, cleanedJson);

        return new AiProviderResponse<TOutput>(
            parsed,
            cleanedJson,
            inTokens,
            outTokens,
            ProviderName,
            effectiveModel);
    }

    private static ChatClientAgentRunOptions BuildRunOptions<TOutput>(
        AiProviderRequest request,
        string effectiveModel,
        StructuredOutputMode mode)
    {
        // Request-specific options only (never duplicated on ChatClientAgentOptions, zero OpenAI SDK coupling).
        var chatOptions = new ChatOptions
        {
            ModelId = string.IsNullOrWhiteSpace(effectiveModel) ? null : effectiveModel,
            MaxOutputTokens = request.MaxOutputTokens,
            Temperature = request.Temperature,
            ResponseFormat = mode switch
            {
                StructuredOutputMode.NativeJsonSchema => ChatResponseFormat.ForJsonSchema(
                    AzureStructuredOutputSchema<TOutput>.Element,
                    schemaName: typeof(TOutput).Name),
                StructuredOutputMode.JsonObject => ChatResponseFormat.Json,
                _ => null
            }
        };

        return new ChatClientAgentRunOptions(chatOptions);
    }

    private void EnsureFinishReasonValid(ChatFinishReason? finishReason, string traceId, string effectiveModel)
    {
        if (finishReason is null || finishReason == ChatFinishReason.Stop)
        {
            return;
        }

        if (finishReason == ChatFinishReason.ContentFilter)
        {
            _logger.LogWarning(
                "AI provider refused response (ContentFilter): provider={Provider} model={Model} traceId={TraceId}",
                ProviderName, effectiveModel, traceId);
            throw new AiProviderException(
                AiProviderErrorKind.Refused,
                "AI provider refused to answer due to safety/content filters.",
                detailCategory: "finish_reason_content_filter");
        }

        if (finishReason == ChatFinishReason.Length)
        {
            _logger.LogWarning(
                "AI provider truncated response (Length): provider={Provider} model={Model} traceId={TraceId}",
                ProviderName, effectiveModel, traceId);
            throw new AiProviderException(
                AiProviderErrorKind.Truncated,
                "AI provider response was truncated due to max output token limit.",
                detailCategory: "finish_reason_length");
        }

        if (finishReason == ChatFinishReason.ToolCalls)
        {
            _logger.LogWarning(
                "AI provider terminated with unresolved ToolCalls finish reason: provider={Provider} model={Model} traceId={TraceId}",
                ProviderName, effectiveModel, traceId);
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                "AI provider stopped at tool_calls without producing a final structured response.",
                detailCategory: "finish_reason_tool_calls");
        }

        _logger.LogWarning(
            "AI provider returned unrecognized FinishReason '{FinishReason}': provider={Provider} model={Model} traceId={TraceId}",
            finishReason.Value.Value, ProviderName, effectiveModel, traceId);
        throw new AiProviderException(
            AiProviderErrorKind.InvalidOutput,
            $"AI provider terminated with unexpected finish reason '{finishReason.Value.Value}'.",
            detailCategory: "finish_reason_unexpected");
    }

    private (int InputTokens, int OutputTokens) ResolveUsageTokens(
        UsageDetails? usage,
        string effectiveModel,
        string systemPrompt,
        string userPrompt,
        string outputText)
    {
        var inputTokens = usage?.InputTokenCount is > 0
            ? (int)usage.InputTokenCount.Value
            : Math.Max(1, _tokenCounter.CountTokensForModel(effectiveModel, systemPrompt, userPrompt));

        var outputTokens = usage?.OutputTokenCount is > 0
            ? (int)usage.OutputTokenCount.Value
            : Math.Max(1, _tokenCounter.CountTokensForModel(effectiveModel, outputText));

        return (inputTokens, outputTokens);
    }
}
