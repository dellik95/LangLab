using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Tokenization;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class StructuredChatOutputTests
{
    [Fact]
    public async Task AgentFrameworkChatProvider_DistinguishesTypedOutput_Refusal_Truncation_AndMalformedJson()
    {
        var tokenCounter = new TiktokenTokenCounter();
        Assert.True(tokenCounter.CountTokens("Hola, ¿cómo estás? Привіт, як справи?") > 5);

        var validJson = """
            {
              "translation": "Hola, ¿cómo estás?",
              "explanation": "Привіт, як справи? — базове дружнє привітання.",
              "examples": [],
              "grammarNotes": [],
              "pronunciationHint": "ола комо естас",
              "warnings": []
            }
            """;

        var okProvider = BuildProvider(new FakeOutcomeChatClient(validJson, ChatFinishReason.Stop, usage: null), tokenCounter);
        var okResult = await okProvider.CompleteStructuredAsync<AiTranslationAgentOutput>(BuildRequest());
        Assert.NotNull(okResult.TypedOutput);
        Assert.Equal("Hola, ¿cómo estás?", okResult.TypedOutput!.Translation);
        Assert.True(okResult.InputTokens > 0);
        Assert.True(okResult.OutputTokens > 0);

        var refusedProvider = BuildProvider(new FakeOutcomeChatClient("", ChatFinishReason.ContentFilter, usage: null), tokenCounter);
        var refusedEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            refusedProvider.CompleteStructuredAsync<AiTranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.Refused, refusedEx.Kind);

        var truncatedProvider = BuildProvider(new FakeOutcomeChatClient("{\"translation\":\"Ho", ChatFinishReason.Length, usage: null), tokenCounter);
        var truncatedEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            truncatedProvider.CompleteStructuredAsync<AiTranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.Truncated, truncatedEx.Kind);

        var badJsonProvider = BuildProvider(new FakeOutcomeChatClient("not valid json at all", ChatFinishReason.Stop, usage: null), tokenCounter);
        var badJsonEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            badJsonProvider.CompleteStructuredAsync<AiTranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.InvalidOutput, badJsonEx.Kind);
    }

    [Fact]
    public async Task AgentFrameworkChatProvider_SupportsDynamicJsonElementOutputForPlayground()
    {
        var tokenCounter = new TiktokenTokenCounter();
        var playgroundJson = """
            {
              "translation": "¡Hola! ¿Cómo llego a la estación central?",
              "notes": "Polite travel phrase."
            }
            """;

        var provider = BuildProvider(new FakeOutcomeChatClient(playgroundJson, ChatFinishReason.Stop, usage: null), tokenCounter);
        var result = await provider.CompleteStructuredAsync<JsonElement>(BuildRequest());

        Assert.Equal(JsonValueKind.Object, result.TypedOutput.ValueKind);
        Assert.Equal(
            "¡Hola! ¿Cómo llego a la estación central?",
            result.TypedOutput.GetProperty("translation").GetString());
        Assert.True(result.InputTokens > 0);
        Assert.True(result.OutputTokens > 0);

        // Strict schema mode (NativeJsonSchema) must also handle JsonElement safely without TypeInitializationException.
        var (parsedStrict, _) = StructuredOutputParser.ParseAndValidate<JsonElement>(playgroundJson, validateStrictSchema: true);
        Assert.Equal(JsonValueKind.Object, parsedStrict.ValueKind);

        var arrayEx = Assert.Throws<AiProviderException>(() =>
            StructuredOutputParser.ParseAndValidate<JsonElement>("[1, 2, 3]", validateStrictSchema: false));
        Assert.Equal(AiProviderErrorKind.InvalidOutput, arrayEx.Kind);
    }

    private static AgentFrameworkChatProvider BuildProvider(IChatClient client, ITokenCounter tokenCounter)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
        {
            Provider = "Ollama",
            Ollama = new AiProviderOptions { Endpoint = "http://localhost:11434/v1", Model = "langlab-chat" }
        });
        return new AgentFrameworkChatProvider(client, options, new RuleBasedAiContentModerator(),
            new LangLabAiToolRegistry(), tokenCounter, new AiRetryPolicy(options),
            NullLogger<AgentFrameworkChatProvider>.Instance);
    }

    private static AiProviderRequest BuildRequest() =>
        new(
            AgentKey: AiAgentKeys.Translator,
            Model: "langlab-chat",
            SystemPrompt: "You are a Spanish tutor.",
            UserPrompt: "Translate: Привіт",
            CorrelationId: "trace-typed-test",
            InstructionLocale: "uk",
            EnabledTools: [],
            Temperature: 0.2f,
            MaxOutputTokens: 256,
            RequireJsonObject: true);

    private sealed class FakeOutcomeChatClient(string replyText, ChatFinishReason finishReason, UsageDetails? usage) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, replyText))
            {
                FinishReason = finishReason,
                Usage = usage
            };
            return Task.FromResult(response);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
