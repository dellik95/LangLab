using System.ClientModel;
using Azure.AI.OpenAI;
using Azure.Identity;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Registers the provider-specific <see cref="IChatClient"/> in DI (AzureOpenAI or OpenAiCompatible)
/// using <see cref="AiModelResolver"/> as the single source of truth for default model/deployment names.
/// </summary>
internal static class AiClientRegistration
{
    private const string DefaultLocalApiKey = "ollama";

    internal static bool TryAddConfiguredChatClient(IServiceCollection services, AiGatewayOptions options)
    {
        var modelResolver = new AiModelResolver(options);
        var defaultModel = modelResolver.ResolveDefaultModel();

        if (string.Equals(options.Provider, "AzureOpenAI", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(options.AzureOpenAi.Endpoint))
        {
            var endpointUri = new Uri(options.AzureOpenAi.Endpoint);

            services.AddSingleton<IChatClient>(_ =>
            {
                var azureClient = !string.IsNullOrWhiteSpace(options.AzureOpenAi.ApiKey)
                    ? new AzureOpenAIClient(endpointUri, new ApiKeyCredential(options.AzureOpenAi.ApiKey))
                    : new AzureOpenAIClient(endpointUri, new DefaultAzureCredential());
                return azureClient.GetChatClient(defaultModel).AsIChatClient();
            });
            return true;
        }

        if (string.Equals(options.Provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(options.OpenAiCompatible.Endpoint))
        {
            var endpointUri = new Uri(options.OpenAiCompatible.Endpoint);
            var apiKey = string.IsNullOrWhiteSpace(options.OpenAiCompatible.ApiKey)
                ? DefaultLocalApiKey
                : options.OpenAiCompatible.ApiKey;

            services.AddSingleton<IChatClient>(_ =>
            {
                var openAiClient = new OpenAIClient(
                    new ApiKeyCredential(apiKey),
                    new OpenAIClientOptions { Endpoint = endpointUri });
                return openAiClient.GetChatClient(defaultModel).AsIChatClient();
            });
            return true;
        }

        return false;
    }
}
