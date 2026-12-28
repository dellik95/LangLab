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
        // Validate initial provider eagerly at startup so misconfiguration fails fast.
        var initialStrategy = strategyResolver.ResolveRequired(options.EffectiveProvider);
        var initialClient = initialStrategy.CreateOpenAiClient(options, initialStrategy.GetOptions(options), chat: true);
        return new DynamicProviderChatClient(strategyResolver, options, initialStrategy.ProviderName, initialClient);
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

    private sealed class DynamicProviderChatClient : IChatClient
    {
        private readonly IAiProviderStrategyResolver _strategyResolver;
        private readonly AiGatewayOptions _options;
        private readonly ConcurrentDictionary<string, OpenAIClient> _rootClients = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, IChatClient> _chatClients = new(StringComparer.OrdinalIgnoreCase);

        public DynamicProviderChatClient(
            IAiProviderStrategyResolver strategyResolver,
            AiGatewayOptions options,
            string initialProviderName,
            OpenAIClient initialRootClient)
        {
            _strategyResolver = strategyResolver;
            _options = options;
            _rootClients[initialProviderName] = initialRootClient;
        }

        private IChatClient ResolveClient(ChatOptions? chatOptions)
        {
            var providerName = _options.EffectiveProvider;
            var model = !string.IsNullOrWhiteSpace(chatOptions?.ModelId)
                ? chatOptions.ModelId.Trim()
                : _options.DefaultModel;

            var cacheKey = $"{providerName}::{model}";
            return _chatClients.GetOrAdd(cacheKey, _ =>
            {
                var rootClient = _rootClients.GetOrAdd(providerName, name =>
                {
                    var strategy = _strategyResolver.ResolveRequired(name);
                    return strategy.CreateOpenAiClient(_options, strategy.GetOptions(_options), chat: true);
                });
                return rootClient.GetChatClient(model).AsIChatClient();
            });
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
            foreach (var client in _chatClients.Values)
            {
                client.Dispose();
            }

            _chatClients.Clear();
            _rootClients.Clear();
        }
    }
}
