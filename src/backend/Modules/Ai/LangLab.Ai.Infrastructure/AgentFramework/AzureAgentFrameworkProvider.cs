using System.ClientModel;
using System.Diagnostics;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.AgentFramework;

public sealed class AzureAgentFrameworkProvider : IAiChatProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IChatClient _chatClient;
    private readonly AiGatewayOptions _options;
    private readonly IAiContentModerator _moderator;
    private readonly ILangLabAiToolRegistry _toolRegistry;
    private readonly ILogger<AzureAgentFrameworkProvider> _logger;

    public string ProviderName => "AzureOpenAI";

    public AzureAgentFrameworkProvider(
        IOptions<AiGatewayOptions> options,
        IAiContentModerator moderator,
        ILangLabAiToolRegistry toolRegistry,
        ILogger<AzureAgentFrameworkProvider> logger)
    {
        _options = options.Value;
        _moderator = moderator;
        _toolRegistry = toolRegistry;
        _logger = logger;

        if (string.IsNullOrWhiteSpace(_options.AzureOpenAi.Endpoint))
        {
            throw new InvalidOperationException("Ai:AzureOpenAi:Endpoint must be configured when Ai:Provider is AzureOpenAI.");
        }

        var endpointUri = new Uri(_options.AzureOpenAi.Endpoint);
        var deploymentName = string.IsNullOrWhiteSpace(_options.AzureOpenAi.DeploymentName)
            ? _options.DefaultModel
            : _options.AzureOpenAi.DeploymentName;

        // Supports both key-based secrets (dotnet user-secrets / Key Vault) and Entra ID (az login / Managed Identity).
        AzureOpenAIClient azureClient = !string.IsNullOrWhiteSpace(_options.AzureOpenAi.ApiKey)
            ? new AzureOpenAIClient(endpointUri, new ApiKeyCredential(_options.AzureOpenAi.ApiKey))
            : new AzureOpenAIClient(endpointUri, new DefaultAzureCredential());

        _chatClient = azureClient.GetChatClient(deploymentName).AsIChatClient();
    }

    public async Task<AiProviderResponse<TOutput>> CompleteStructuredAsync<TOutput>(
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
        where TOutput : notnull
    {
        var deploymentName = string.IsNullOrWhiteSpace(_options.AzureOpenAi.DeploymentName)
            ? request.Model
            : _options.AzureOpenAi.DeploymentName;

        // Resolve configurable per-agent tool set from registry
        var enabledTools = _toolRegistry.ResolveTools(request.EnabledTools);

        // 1. Create ChatClientAgent with AIContextProvider supplying configurable instructions & tools
        var baseAgent = new ChatClientAgent(
            _chatClient,
            new ChatClientAgentOptions
            {
                Name = $"langlab-{request.AgentKey}",
                AIContextProviders = [new LangLabAgentContextProvider(request.SystemPrompt, enabledTools)],
                ChatOptions = new ChatOptions
                {
                    MaxOutputTokens = request.MaxOutputTokens,
                    Temperature = request.Temperature
                }
            });

        // 2. Compose Agent Framework middleware pipeline:
        //    OpenTelemetry (no sensitive data) -> Safe Telemetry -> Function Invocation Audit -> Quota Guard -> Safety
        var middlewareContext = new LangLabAgentMiddlewareContext(
            request.AgentKey,
            deploymentName,
            request.CorrelationId,
            request.InstructionLocale);

        var agent = new AIAgentBuilder(baseAgent)
            .Use(inner =>
            {
                var otel = new OpenTelemetryAgent(inner, sourceName: "LangLab.Ai.AgentFramework")
                {
                    EnableSensitiveData = false
                };
                return otel;
            })
            .Use(inner => new LangLabTelemetryAgentMiddleware(inner, middlewareContext, _logger))
            .Use(async (currentAgent, functionContext, next, ct) =>
            {
                var sw = Stopwatch.StartNew();
                var result = await next(functionContext, ct);
                sw.Stop();
                _logger.LogInformation(
                    "AgentFramework tool invoked: agent={AgentKey} tool={ToolName} durationMs={DurationMs} traceId={TraceId}",
                    request.AgentKey,
                    functionContext.Function.Name,
                    (int)sw.ElapsedMilliseconds,
                    request.CorrelationId);
                return result;
            })
            .Use(inner => new LangLabQuotaAgentMiddleware(inner, middlewareContext))
            .Use(inner => new LangLabSafetyAgentMiddleware(inner, _moderator, middlewareContext))
            .Build();

        try
        {
            if (request.RequireNativeSchema)
            {
                var schemaOptions = new ChatClientAgentRunOptions
                {
                    ChatOptions = new ChatOptions
                    {
                        RawRepresentationFactory = _ => new OpenAI.Chat.ChatCompletionOptions
                        {
                            ResponseFormat = OpenAI.Chat.ChatResponseFormat.CreateJsonSchemaFormat(
                                typeof(TOutput).Name, AzureStructuredOutputSchema<TOutput>.Json, jsonSchemaIsStrict: true)
                        },
                        MaxOutputTokens = request.MaxOutputTokens,
                        Temperature = request.Temperature
                    }
                };
                var responseWithSchema = await agent.RunAsync(request.UserPrompt, options: schemaOptions, cancellationToken: cancellationToken);
                var json = responseWithSchema.Text;
                return new(JsonSerializer.Deserialize<TOutput>(json, JsonOptions), json,
                    (int)(responseWithSchema.Usage?.InputTokenCount ?? EstimateTokens(request.UserPrompt)),
                    (int)(responseWithSchema.Usage?.OutputTokenCount ?? EstimateTokens(json)), ProviderName, deploymentName);
            }

            // 3. Native Microsoft Agent Framework structured typed output: agent.RunAsync<TOutput>(...)
            var response = await agent.RunAsync<TOutput>(
                message: request.UserPrompt,
                serializerOptions: JsonOptions,
                cancellationToken: cancellationToken);

            var typedResult = response.Result;
            var rawContent = !string.IsNullOrWhiteSpace(response.Text)
                ? response.Text
                : typedResult is not null
                    ? JsonSerializer.Serialize(typedResult, JsonOptions)
                    : string.Empty;

            var inputTokens = (int)(response.Usage?.InputTokenCount ?? EstimateTokens(request.SystemPrompt, request.UserPrompt));
            var outputTokens = (int)(response.Usage?.OutputTokenCount ?? EstimateTokens(rawContent));

            return new AiProviderResponse<TOutput>(
                typedResult,
                rawContent,
                inputTokens,
                outputTokens,
                ProviderName,
                deploymentName);
        }
        catch (ClientResultException ex) when (ex.Status == 429)
        {
            _logger.LogWarning("Azure OpenAI rate limit (429): deployment={Deployment} traceId={TraceId}", deploymentName, request.CorrelationId);
            throw new AiProviderException(AiProviderErrorKind.RateLimited, "Azure OpenAI rate limit exceeded.", retryAfterSeconds: 30, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiProviderException(AiProviderErrorKind.TimedOut, "Azure OpenAI request timed out.", innerException: ex);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AiProviderException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError("Azure OpenAI execution failed: deployment={Deployment} errorType={ErrorType} traceId={TraceId}", deploymentName, ex.GetType().Name, request.CorrelationId);
            throw new AiProviderException(AiProviderErrorKind.Unavailable, "Azure OpenAI provider call failed.", innerException: ex);
        }
    }

    private static int EstimateTokens(params string[] parts)
    {
        var chars = parts.Sum(p => p?.Length ?? 0);
        return Math.Max(1, chars / 4);
    }
}
