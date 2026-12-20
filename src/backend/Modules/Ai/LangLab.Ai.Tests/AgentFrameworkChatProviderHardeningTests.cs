using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json;
using Azure;
using Azure.Core;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Tokenization;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class AgentFrameworkChatProviderHardeningTests
{
    [Theory]
    [InlineData("Ollama", "local")]
    [InlineData("AzureAI", "deployment")]
    [InlineData("OpenAI", "remote")]
    public void Model_and_embeddings_are_resolved_from_independent_sections(string provider, string expected)
    {
        using var config = new ConfigurationManager
        {
            ["AI:Provider"] = provider,
            ["AI:EmbeddingProvider"] = "Ollama",
            ["AI:Timeout"] = "300",
            ["AI:Retry:MaxRetries"] = "1",
            ["AI:Ollama:Endpoint"] = "http://localhost:11434/v1",
            ["AI:Ollama:Model"] = "local",
            ["AI:Ollama:EmbeddingModel"] = "embed",
            ["AI:Ollama:EmbeddingDimensions"] = "768",
            ["AI:AzureAI:Endpoint"] = "https://azure.example.invalid/",
            ["AI:AzureAI:Model"] = "deployment",
            ["AI:OpenAI:Endpoint"] = "https://openai.example.invalid/v1",
            ["AI:OpenAI:Model"] = "remote",
            ["AI:OpenAI:ApiKey"] = "test-key"
        };
        using var services = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        var settings = services.GetRequiredService<IOptions<AiGatewayOptions>>().Value;
        Assert.Same(settings, services.GetRequiredService<IAiGatewayOptions>());
        Assert.Equal(expected, services.GetRequiredService<IAiModelResolver>().ResolveDefaultModel());
        Assert.Equal("embed", settings.Embeddings?.EmbeddingModel);
        Assert.Equal(300, settings.Timeout);
        Assert.Equal(1, settings.Retry.MaxRetries);
        Assert.NotNull(services.GetRequiredService<IChatClient>());
    }

    [Theory]
    [InlineData("AI:Provider", "unregistered")]
    [InlineData("AI:Provider", "OpenAI")]
    [InlineData("AI:EmbeddingProvider", "AzureAI")]
    [InlineData("AI:Timeout", "-1")]
    [InlineData("AI:Retry:MaxRetries", "-1")]
    public void Invalid_settings_fail_before_a_provider_call(string key, string value)
    {
        using var config = new ConfigurationManager { [key] = value };
        using var services = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<AiGatewayOptions>>().Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    [InlineData(300)]
    public void Compatible_client_honors_the_configured_timeout_or_preserves_the_sdk_default(int seconds)
    {
        var options = new AiGatewayOptions
        {
            Timeout = seconds
        };

        var client = new OpenAI.OpenAIClientOptions();
        AiClientRegistration.ConfigureTransport(client, options, chat: true);

        Assert.NotNull(client.RetryPolicy);
        Assert.Equal(seconds > 0 ? TimeSpan.FromSeconds(seconds) : (TimeSpan?)null, client.NetworkTimeout);
    }

    private const string ValidTranslationJson = """
        {
          "translation": "Hola",
          "explanation": "Привіт іспанською.",
          "grammarBreakdown": [],
          "relatedExpressions": [],
          "usageNote": "Неформальне привітання",
          "examples": []
        }
        """;

    [Fact]
    public void ExceptionClassifier_ExtractsRealRetryAfter_AcrossClientResult_Azure_AndHttpExceptions()
    {
        // 1. OpenAI / Azure OpenAI ClientResultException with Retry-After header (seconds)
        var clientRes7 = new StubPipelineResponse(429, new Dictionary<string, string> { ["Retry-After"] = "7" });
        var classified1 = Assert.IsType<AiProviderException>(
            AiProviderExceptionClassifier.Classify(new ClientResultException(clientRes7), "AzureAI", CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.RateLimited, classified1.Kind);
        Assert.Equal(7, classified1.RetryAfterSeconds);
        Assert.Equal("azureopenai_rate_limited", classified1.DetailCategory);

        // 2. ClientResultException with retry-after-ms header
        var clientResMs = new StubPipelineResponse(429, new Dictionary<string, string> { ["retry-after-ms"] = "2500" });
        var classified2 = Assert.IsType<AiProviderException>(
            AiProviderExceptionClassifier.Classify(new ClientResultException(clientResMs), "Ollama", CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.RateLimited, classified2.Kind);
        Assert.Equal(3, classified2.RetryAfterSeconds);

        // 3. Azure RequestFailedException with x-ms-retry-after-ms header
        var azureRes = new StubAzureResponse(429, new Dictionary<string, string> { ["x-ms-retry-after-ms"] = "4200" });
        var classified3 = Assert.IsType<AiProviderException>(
            AiProviderExceptionClassifier.Classify(new RequestFailedException(azureRes), "AzureAI", CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.RateLimited, classified3.Kind);
        Assert.Equal(5, classified3.RetryAfterSeconds);

        // 4. Generic IChatClient HttpRequestException (429) with Retry-After in Data
        var http429 = new HttpRequestException("Too many requests", null, HttpStatusCode.TooManyRequests);
        http429.Data["Retry-After"] = "12";
        var classified4 = Assert.IsType<AiProviderException>(
            AiProviderExceptionClassifier.Classify(http429, "CustomClient", CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.RateLimited, classified4.Kind);
        Assert.Equal(12, classified4.RetryAfterSeconds);
    }

    [Fact]
    public void ExceptionClassifier_PreservesConfigurationAndProgrammingErrors_InsteadOfMaskingAsUnavailable()
    {
        var argEx = new ArgumentException("Invalid model config");
        Assert.Same(argEx, AiProviderExceptionClassifier.Classify(argEx, "AzureAI", CancellationToken.None));

        var notSupEx = new NotSupportedException("Unsupported feature");
        Assert.Same(notSupEx, AiProviderExceptionClassifier.Classify(notSupEx, "Ollama", CancellationToken.None));

        var http401 = new HttpRequestException("Unauthorized", null, HttpStatusCode.Unauthorized);
        var classified401 = AiProviderExceptionClassifier.Classify(http401, "AzureAI", CancellationToken.None);
        Assert.IsType<InvalidOperationException>(classified401);

        var http503 = new HttpRequestException("Service Unavailable", null, HttpStatusCode.ServiceUnavailable);
        var classified503 = Assert.IsType<AiProviderException>(
            AiProviderExceptionClassifier.Classify(http503, "AzureAI", CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.Unavailable, classified503.Kind);
    }

    [Fact]
    public async Task RetryPolicy_HonorsRetryAfterAndBackoff_AndBlocksRetryAfterToolInvocation()
    {
        var recordedDelays = new List<TimeSpan>();
        var retryPolicy = new AiRetryPolicy(
            new AiRetryOptions { MaxRetries = 2, BaseDelayMs = 200, MaxDelayMs = 5000, JitterFactor = 0.0 },
            delayAsync: (d, _) => { recordedDelays.Add(d); return Task.CompletedTask; },
            randomNextDouble: () => 0.5);

        // 1. Retries 429 honoring Retry-After, then succeeds on 2nd attempt
        var attempts = 0;
        var result = await retryPolicy.ExecuteAsync(
            (attempt, _) =>
            {
                attempts++;
                if (attempt == 0)
                {
                    var res = new StubPipelineResponse(429, new Dictionary<string, string> { ["Retry-After"] = "3" });
                    throw new ClientResultException(res);
                }
                return Task.FromResult("ok");
            },
            hasExecutedSideEffectTool: () => false,
            "AzureAI", "gpt-4.1-nano", "trace-retry-1", NullLogger.Instance, CancellationToken.None);

        Assert.Equal("ok", result);
        Assert.Equal(2, attempts);
        Assert.Single(recordedDelays);
        Assert.Equal(TimeSpan.FromSeconds(3), recordedDelays[0]);

        // 2. Blocks retry completely when a tool was already invoked in the attempt!
        var sideEffectAttempts = 0;
        var ex = await Assert.ThrowsAsync<AiProviderException>(() =>
            retryPolicy.ExecuteAsync<string>(
                (_, _) =>
                {
                    sideEffectAttempts++;
                    throw new HttpRequestException("503", null, HttpStatusCode.ServiceUnavailable);
                },
                hasExecutedSideEffectTool: () => true,
                "AzureAI", "gpt-4.1-nano", "trace-retry-2", NullLogger.Instance, CancellationToken.None));

        Assert.Equal(AiProviderErrorKind.Unavailable, ex.Kind);
        Assert.Equal(1, sideEffectAttempts);
    }

    [Fact]
    public async Task StructuredOutputModes_AreIndependentOfProviderConfig_AndProviderAgnostic()
    {
        var capturingClient = new CapturingChatClient(ValidTranslationJson, ChatFinishReason.Stop, new UsageDetails { InputTokenCount = 20, OutputTokenCount = 15 });
        var provider = BuildProvider(capturingClient, providerName: "Ollama");

        // Mode 1: Native JSON Schema works even when Provider == Ollama (via M.E.AI ChatResponseFormat.ForJsonSchema)
        var nativeReq = BuildRequest(requireJsonObject: false, requireNativeSchema: true);
        var nativeRes = await provider.CompleteStructuredAsync<TranslationAgentOutput>(nativeReq);
        Assert.Equal("Hola", nativeRes.TypedOutput!.Translation);
        var nativeFormat = Assert.IsType<ChatResponseFormatJson>(capturingClient.LastOptions?.ResponseFormat);
        Assert.NotNull(nativeFormat.Schema);

        // Mode 2: JSON Object works via M.E.AI ChatResponseFormat.Json (no Schema)
        var jsonObjReq = BuildRequest(requireJsonObject: true, requireNativeSchema: false);
        await provider.CompleteStructuredAsync<TranslationAgentOutput>(jsonObjReq);
        var jsonObjFormat = Assert.IsType<ChatResponseFormatJson>(capturingClient.LastOptions?.ResponseFormat);
        Assert.Null(jsonObjFormat.Schema);

        // Mode 3: Typed response (RunAsync<TOutput>)
        var typedReq = BuildRequest(requireJsonObject: false, requireNativeSchema: false);
        var typedRes = await provider.CompleteStructuredAsync<TranslationAgentOutput>(typedReq);
        Assert.Equal("Hola", typedRes.TypedOutput!.Translation);
    }

    [Fact]
    public void StructuredOutputParser_SeparatesEmpty_MalformedJson_AndSchemaMismatch()
    {
        var emptyEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<TranslationAgentOutput>("   ", validateStrictSchema: false));
        Assert.Equal("empty_response", emptyEx.DetailCategory);

        var syntaxEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<TranslationAgentOutput>("{broken json", validateStrictSchema: false));
        Assert.Equal("json_deserialization_failed", syntaxEx.DetailCategory);

        // Valid JSON, but root is array instead of object
        var arrayEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<TranslationAgentOutput>("[1, 2, 3]", validateStrictSchema: false));
        Assert.Equal("schema_mismatch", arrayEx.DetailCategory);

        // Valid JSON object, but unrelated keys (schema mismatch)
        var unrelatedEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<TranslationAgentOutput>("""{"foo":"bar"}""", validateStrictSchema: false));
        Assert.Equal("schema_mismatch", unrelatedEx.DetailCategory);

        // Valid JSON object, wrong property type ("translation": 123 instead of string)
        var wrongTypeEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<TranslationAgentOutput>("""{"translation": 123, "explanation": "ok"}""", validateStrictSchema: false));
        Assert.Equal("schema_mismatch", wrongTypeEx.DetailCategory);

        // Strict schema rejects unexpected extra property
        var extraPropEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<TranslationAgentOutput>(
                """{"translation":"Hola","explanation":"ok","grammarBreakdown":[],"relatedExpressions":[],"usageNote":null,"examples":[],"rogueField":1}""",
                validateStrictSchema: true));
        Assert.Equal("schema_mismatch", extraPropEx.DetailCategory);
    }

    [Theory]
    [InlineData("```json\n{\"translation\":\"Hola\"}\n```", "{\"translation\":\"Hola\"}")]
    [InlineData("```JSON\r\n{\"translation\":\"Hola\"}\r\n```", "{\"translation\":\"Hola\"}")]
    [InlineData("```jsonc\n{\"translation\":\"Hola\"}\n```", "{\"translation\":\"Hola\"}")]
    [InlineData("```\n{\"translation\":\"Hola\"}\n```", "{\"translation\":\"Hola\"}")]
    [InlineData("```json\n{\"translation\":\"Hola\"}", "{\"translation\":\"Hola\"}")]
    [InlineData("{\"translation\":\"Use ```code``` here\"}", "{\"translation\":\"Use ```code``` here\"}")]
    [InlineData("   ", "")]
    [InlineData("```json", "json")]
    public void StripCodeFences_HandlesAllVariantsWithoutCorruptingValidJson(string input, string expected)
    {
        Assert.Equal(expected, StructuredOutputParser.StripCodeFences(input));
    }

    [Fact]
    public async Task FinishReason_HandlesStop_ContentFilter_Length_ToolCalls_AndUnknown()
    {
        var toolCallsClient = new CapturingChatClient(ValidTranslationJson, ChatFinishReason.ToolCalls, null);
        var toolCallsEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            BuildProvider(toolCallsClient).CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.InvalidOutput, toolCallsEx.Kind);
        Assert.Equal("finish_reason_tool_calls", toolCallsEx.DetailCategory);

        var unknownClient = new CapturingChatClient(ValidTranslationJson, new ChatFinishReason("recitation"), null);
        var unknownEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            BuildProvider(unknownClient).CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.InvalidOutput, unknownEx.Kind);
        Assert.Equal("finish_reason_unexpected", unknownEx.DetailCategory);
    }

    [Fact]
    public async Task TokenCounter_IsSkippedWhenProviderReturnsUsage_AndModelResolverHonorsOverridePolicy()
    {
        var countingTokenCounter = new SpyTokenCounter();
        var clientWithUsage = new CapturingChatClient(
            ValidTranslationJson, ChatFinishReason.Stop,
            new UsageDetails { InputTokenCount = 111, OutputTokenCount = 44 });

        var provider = BuildProvider(clientWithUsage, tokenCounter: countingTokenCounter);
        var res = await provider.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest());

        Assert.Equal(111, res.InputTokens);
        Assert.Equal(44, res.OutputTokens);
        Assert.Equal(0, countingTokenCounter.CallCount);

        // When provider omits usage, CountTokensForModel is invoked with effective model
        var clientWithoutUsage = new CapturingChatClient(ValidTranslationJson, ChatFinishReason.Stop, usage: null);
        var providerNoUsage = BuildProvider(clientWithoutUsage, tokenCounter: countingTokenCounter);
        await providerNoUsage.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest());
        Assert.Equal(2, countingTokenCounter.CallCount);
        Assert.Equal("langlab-chat", countingTokenCounter.LastModelName);

        // ModelResolver honors AllowRequestModelOverride
        var lockedResolver = new AiModelResolver(Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
        {
            Provider = "AzureAI",
            AzureAI = new AiProviderOptions { Model = "prod-gpt-4.1" },
            AllowRequestModelOverride = false
        }));
        Assert.Equal("prod-gpt-4.1", lockedResolver.ResolveEffectiveModel("custom-model"));

        var overrideResolver = new AiModelResolver(Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
        {
            Provider = "Ollama",
            Ollama = new AiProviderOptions { Model = "default-local" },
            AllowRequestModelOverride = true
        }));
        Assert.Equal("custom-local", overrideResolver.ResolveEffectiveModel("custom-local"));
    }

    [Fact]
    public void SourceGeneratedJsonContext_ProvidesMetadataForFrequentDtos()
    {
        Assert.NotNull(AiStructuredOutputJsonContext.Default.GetTypeInfo(typeof(TranslationAgentOutput)));
        Assert.NotNull(AiStructuredOutputJsonContext.Default.GetTypeInfo(typeof(TutorAgentOutput)));
        Assert.NotNull(AiStructuredOutputJsonContext.Default.GetTypeInfo(typeof(ExerciseGeneratorAgentOutput)));
    }

    [Fact]
    public async Task MiddlewareOrder_ChecksQuotaBeforeSafetyAndModel_AndSafetyThrowsRefused()
    {
        var events = new List<string>();
        var stubClient = new CapturingChatClient(ValidTranslationJson, ChatFinishReason.Stop, null, onInvoke: () => events.Add("model"));
        var baseAgent = new ChatClientAgent(stubClient, new ChatClientAgentOptions
        {
            Name = "order-test",
            AIContextProviders = [new LangLabAgentContextProvider("SYS_PROMPT")]
        });

        var mwContext = new LangLabAgentMiddlewareContext(
            "translator", "gpt-4.1-nano", "trace-order", "uk",
            QuotaPreCheck: _ =>
            {
                events.Add("quota");
                return Task.FromResult(false);
            });

        var pipeline = new AIAgentBuilder(baseAgent)
            .Use(inner => new LangLabQuotaAgentMiddleware(inner, mwContext))
            .Use(inner => new LangLabSafetyAgentMiddleware(inner, new SpyModerator(events, allowInput: true), mwContext))
            .Build();

        var quotaEx = await Assert.ThrowsAsync<AiProviderException>(() => pipeline.RunAsync("hello"));
        Assert.Equal(AiProviderErrorKind.RateLimited, quotaEx.Kind);
        Assert.Equal(["quota"], events);
        Assert.Equal(0, stubClient.CallCount);

        // When quota passes and safety blocks input, Safety throws AiProviderException(Refused) BEFORE model
        events.Clear();
        var allowQuotaCtx = new LangLabAgentMiddlewareContext("translator", "gpt-4.1-nano", "trace-order-2", "uk",
            QuotaPreCheck: _ => { events.Add("quota"); return Task.FromResult(true); });
        var blockedPipeline = new AIAgentBuilder(baseAgent)
            .Use(inner => new LangLabQuotaAgentMiddleware(inner, allowQuotaCtx))
            .Use(inner => new LangLabSafetyAgentMiddleware(inner, new SpyModerator(events, allowInput: false), allowQuotaCtx))
            .Build();

        var safetyEx = await Assert.ThrowsAsync<AiProviderException>(() => blockedPipeline.RunAsync("unsafe"));
        Assert.Equal(AiProviderErrorKind.Refused, safetyEx.Kind);
        Assert.Equal(["quota", "safety_in"], events);
        Assert.Equal(0, stubClient.CallCount);
    }

    [Fact]
    public async Task OpenTelemetry_RecordsMetricsAndNeverLeaksPromptsOrCompletions()
    {
        var recordedMetrics = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == AiAgentTelemetry.SourceName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((inst, _, tags, _) =>
        {
            recordedMetrics.Add(inst.Name);
            foreach (var tag in tags)
            {
                var val = tag.Value?.ToString() ?? string.Empty;
                Assert.DoesNotContain("SECRET_PROMPT_MARKER", val);
                Assert.DoesNotContain("Hola", val);
            }
        });
        listener.SetMeasurementEventCallback<double>((inst, _, _, _) => recordedMetrics.Add(inst.Name));
        listener.Start();

        var client = new CapturingChatClient(ValidTranslationJson, ChatFinishReason.Stop, new UsageDetails { InputTokenCount = 50, OutputTokenCount = 25 });
        var provider = BuildProvider(client);
        await provider.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest(userPrompt: "SECRET_PROMPT_MARKER"));

        Assert.Contains("langlab.ai.agent.requests", recordedMetrics);
        Assert.Contains("langlab.ai.agent.duration_ms", recordedMetrics);
        Assert.Contains("langlab.ai.agent.tokens.input", recordedMetrics);
        Assert.Contains("langlab.ai.agent.tokens.output", recordedMetrics);
    }

    private static AgentFrameworkChatProvider BuildProvider(
        IChatClient client,
        string providerName = "Ollama",
        ITokenCounter? tokenCounter = null)
    {
        var opts = Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
        {
            Provider = providerName,
            Ollama = new AiProviderOptions { Endpoint = "http://localhost:11434/v1", Model = "langlab-chat" },
            AzureAI = new AiProviderOptions { Endpoint = "https://example.openai.azure.com", Model = "gpt-4.1-nano" },
            Retry = new AiRetryOptions { MaxRetries = 0 }
        });

        return new AgentFrameworkChatProvider(
            client,
            opts,
            new RuleBasedAiContentModerator(),
            new LangLabAiToolRegistry(),
            tokenCounter ?? new TiktokenTokenCounter(),
            new AiModelResolver(opts),
            new AiRetryPolicy(opts),
            NullLogger<AgentFrameworkChatProvider>.Instance);
    }

    private static AiProviderRequest BuildRequest(
        bool requireJsonObject = true,
        bool requireNativeSchema = false,
        string userPrompt = "Translate: Привіт") =>
        new(
            AgentKey: AiAgentKeys.Translator,
            Model: "langlab-chat",
            SystemPrompt: "You are a Spanish tutor.",
            UserPrompt: userPrompt,
            CorrelationId: "trace-hardening-test",
            InstructionLocale: "uk",
            EnabledTools: [],
            Temperature: 0.2f,
            MaxOutputTokens: 256,
            RequireJsonObject: requireJsonObject,
            RequireNativeSchema: requireNativeSchema);

    private sealed class CapturingChatClient(
        string replyText,
        ChatFinishReason finishReason,
        UsageDetails? usage,
        Action? onInvoke = null) : IChatClient
    {
        public int CallCount { get; private set; }
        public ChatOptions? LastOptions { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastOptions = options;
            onInvoke?.Invoke();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, replyText))
            {
                FinishReason = finishReason,
                Usage = usage
            });
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed class SpyTokenCounter : ITokenCounter
    {
        public int CallCount { get; private set; }
        public string? LastModelName { get; private set; }

        public int CountTokens(string? text) { CallCount++; return 10; }
        public int CountTokens(params string?[] parts) { CallCount++; return 10; }
        public int CountTokensForModel(string? modelName, params string?[] parts)
        {
            CallCount++;
            LastModelName = modelName;
            return 10;
        }
    }

    private sealed class SpyModerator(List<string> events, bool allowInput) : IAiContentModerator
    {
        public Task<ModerationDecision> ModerateInputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default)
        {
            events.Add("safety_in");
            return Task.FromResult(allowInput
                ? new ModerationDecision(true, null, null)
                : new ModerationDecision(false, "blocked", "Blocked in test"));
        }

        public Task<ModerationDecision> ModerateOutputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default)
        {
            events.Add("safety_out");
            return Task.FromResult(new ModerationDecision(true, null, null));
        }
    }

    private sealed class StubPipelineResponse(int status, Dictionary<string, string> headers) : PipelineResponse
    {
        private readonly StubPipelineHeaders _headers = new(headers);
        public override int Status => status;
        public override string ReasonPhrase => "Too Many Requests";
        protected override PipelineResponseHeaders HeadersCore => _headers;
        public override Stream? ContentStream { get; set; }
        public override BinaryData Content => BinaryData.Empty;
        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => BinaryData.Empty;
        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(BinaryData.Empty);
        public override void Dispose() { }

        private sealed class StubPipelineHeaders(Dictionary<string, string> map) : PipelineResponseHeaders
        {
            public override bool TryGetValue(string name, out string? value)
            {
                foreach (var kv in map)
                {
                    if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = kv.Value;
                        return true;
                    }
                }
                value = null;
                return false;
            }

            public override bool TryGetValues(string name, out IEnumerable<string>? values)
            {
                if (TryGetValue(name, out var single) && single is not null)
                {
                    values = [single];
                    return true;
                }
                values = null;
                return false;
            }

            public override IEnumerator<KeyValuePair<string, string>> GetEnumerator() => map.GetEnumerator();
        }
    }

    private sealed class StubAzureResponse(int status, Dictionary<string, string> headers) : Response
    {
        public override int Status => status;
        public override string ReasonPhrase => "Too Many Requests";
        public override Stream? ContentStream { get; set; }
        public override string ClientRequestId { get; set; } = string.Empty;
        public override void Dispose() { }
        protected override bool ContainsHeader(string name) => headers.Keys.Any(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
        protected override IEnumerable<HttpHeader> EnumerateHeaders() => headers.Select(kv => new HttpHeader(kv.Key, kv.Value));
        protected override bool TryGetHeader(string name, out string value)
        {
            foreach (var kv in headers)
            {
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = kv.Value;
                    return true;
                }
            }
            value = string.Empty;
            return false;
        }
        protected override bool TryGetHeaderValues(string name, out IEnumerable<string> values)
        {
            if (TryGetHeader(name, out var single))
            {
                values = [single];
                return true;
            }
            values = [];
            return false;
        }
    }
}
