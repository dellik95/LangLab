using System.ClientModel.Primitives;
using System.Collections.Concurrent;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

internal static class AiClientRegistration
{
    internal static IChatClient CreateChatClient(
        IOptions<AiGatewayOptions> settings,
        IAiProviderStrategyResolver strategyResolver)
    {
        var options = settings.Value;
        var strategy = strategyResolver.ResolveRequired(options.Provider);
        var rootClient = strategy.CreateOpenAiClient(options, strategy.GetOptions(options), chat: true);
        return new DynamicModelChatClient(rootClient, options);
    }

    internal static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(
        IOptions<AiGatewayOptions> settings,
        IAiProviderStrategyResolver strategyResolver)
    {
        var options = settings.Value;
        var strategy = strategyResolver.ResolveRequired(options.EmbeddingProvider);
        var provider = strategy.GetOptions(options);
        return strategy.CreateOpenAiClient(options, provider, chat: false)
            .GetEmbeddingClient(provider.EmbeddingModel)
            .AsIEmbeddingGenerator();
    }

    internal static void ConfigureTransport(ClientPipelineOptions client, AiGatewayOptions options, bool chat) =>
        AiProviderTransport.ConfigureClientPipeline(client, options, chat);

    private sealed class DynamicModelChatClient(
        OpenAIClient rootClient,
        AiGatewayOptions options) : IChatClient
    {
        private readonly ConcurrentDictionary<string, IChatClient> _clients = new(StringComparer.OrdinalIgnoreCase);

        private IChatClient ResolveClient(ChatOptions? chatOptions)
        {
            var model = !string.IsNullOrWhiteSpace(chatOptions?.ModelId)
                ? chatOptions.ModelId.Trim()
                : options.DefaultModel;
            return _clients.GetOrAdd(model, m => rootClient.GetChatClient(m).AsIChatClient());
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? chatOptions = null,
            CancellationToken cancellationToken = default) =>
            ResolveClient(chatOptions).GetResponseAsync(messages, chatOptions, cancellationToken);

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? chatOptions = null,
            CancellationToken cancellationToken = default) =>
            ResolveClient(chatOptions).GetStreamingResponseAsync(messages, chatOptions, cancellationToken);

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            ResolveClient(null).GetService(serviceType, serviceKey);

        public void Dispose()
        {
            foreach (var client in _clients.Values)
            {
                client.Dispose();
            }

            _clients.Clear();
        }
    }
}
