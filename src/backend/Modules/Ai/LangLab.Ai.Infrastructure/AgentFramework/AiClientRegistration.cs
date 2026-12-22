using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.AI.OpenAI;
using Azure.Identity;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

internal static class AiClientRegistration
{
    internal static IChatClient CreateChatClient(IOptions<AiGatewayOptions> settings)
    {
        var options = settings.Value;
        return CreateClient(options, options.Chat!, chat: true)
            .GetChatClient(options.DefaultModel).AsIChatClient();
    }

    internal static OpenAI.Chat.ChatCompletionOptions OllamaCompletionOptions(int limit)
    {
        // Ollama 0.40.22 ignores the SDK's max_completion_tokens. Send the same cap as max_tokens.
        var request = new OpenAI.Chat.ChatCompletionOptions();
#pragma warning disable SCME0001 // OpenAI SDK exposes additional wire properties only through JsonPatch.
        request.Patch.Set("$.max_tokens"u8, limit);
#pragma warning restore SCME0001
        return request;
    }

    internal static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(IOptions<AiGatewayOptions> settings)
    {
        var options = settings.Value;
        var provider = options.Embeddings!;
        return CreateClient(options, provider, chat: false)
            .GetEmbeddingClient(provider.EmbeddingModel).AsIEmbeddingGenerator();
    }

    private static OpenAIClient CreateClient(AiGatewayOptions options, AiProviderOptions provider, bool chat)
    {
        var endpoint = new Uri(provider.Endpoint);
        if (provider == options.AzureAI)
        {
            var azure = new AzureOpenAIClientOptions();
            ConfigureTransport(azure, options, chat);
            return string.IsNullOrWhiteSpace(provider.ApiKey)
                ? new AzureOpenAIClient(endpoint, new DefaultAzureCredential(), azure)
                : new AzureOpenAIClient(endpoint, new ApiKeyCredential(provider.ApiKey), azure);
        }

        var client = new OpenAIClientOptions { Endpoint = endpoint };
        ConfigureTransport(client, options, chat);
        // Ollama allows unauthenticated local requests. The SDK still requires a credential.
        var key = provider == options.Ollama && string.IsNullOrWhiteSpace(provider.ApiKey)
            ? nameof(options.Ollama) : provider.ApiKey!;
        return new OpenAIClient(new ApiKeyCredential(key), client);
    }

    internal static void ConfigureTransport(ClientPipelineOptions client, AiGatewayOptions options, bool chat)
    {
        if (options.Timeout > 0) client.NetworkTimeout = TimeSpan.FromSeconds(options.Timeout);
        // The chat policy checks tool side effects before retrying. Do not retry below that guard.
        client.RetryPolicy = new ClientRetryPolicy(chat ? 0 : options.Retry.MaxRetries);
    }
}
