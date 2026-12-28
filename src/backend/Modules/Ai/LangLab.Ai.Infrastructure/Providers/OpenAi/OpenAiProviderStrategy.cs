using System.ClientModel;
using System.Net.Http.Headers;
using System.Text.Json;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace LangLab.Ai.Infrastructure.Providers.OpenAi;

public sealed class OpenAiProviderStrategy(HttpClient httpClient) : IAiProviderStrategy
{
    private const int MaxListedModels = 60;

    private static readonly string[] ExcludedNonTextTokens =
    [
        "whisper", "tts", "dall-e", "moderation", "babbage", "davinci",
        "audio", "realtime", "transcribe", "sora", "gpt-image", "computer-use"
    ];

    public string ProviderName => AiProviderNames.OpenAI;
    public int DisplayOrder => 3;
    public bool IsLocal => false;
    public string? ManagementMode => null;

    public AiProviderOptions GetOptions(AiGatewayOptions gatewayOptions) => gatewayOptions.OpenAI;

    public void ValidateConnection(AiProviderOptions provider, ValidateOptionsResultBuilder errors)
    {
        if (!Uri.TryCreate(provider.Endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            errors.AddError($"AI:{ProviderName}:Endpoint must be an absolute HTTPS URL.");
        }

        if (string.IsNullOrWhiteSpace(provider.ApiKey))
        {
            errors.AddError($"AI:{ProviderName}:ApiKey is required.");
        }
    }

    public OpenAIClient CreateOpenAiClient(AiGatewayOptions gatewayOptions, AiProviderOptions provider, bool chat)
    {
        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(provider.Endpoint) };
        AiProviderTransport.ConfigureClientPipeline(clientOptions, gatewayOptions, chat);
        return new OpenAIClient(new ApiKeyCredential(provider.ApiKey!), clientOptions);
    }

    public void ConfigureChatOptions(ChatOptions chatOptions, int maxOutputTokens)
    {
        // Standard OpenAI ChatOptions require no wire overrides.
    }

    public async Task<AiProviderDiscoveryResult> DiscoverAsync(
        AiGatewayOptions gatewayOptions,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var provider = GetOptions(gatewayOptions);
        var defaultModel = gatewayOptions.GetEffectiveProviderModel(ProviderName);
        var endpointConfigured = !string.IsNullOrWhiteSpace(provider.Endpoint);
        var configured = endpointConfigured && !string.IsNullOrWhiteSpace(provider.ApiKey);
        var isEmbeddingProvider = string.Equals(
            gatewayOptions.EmbeddingProvider,
            ProviderName,
            StringComparison.OrdinalIgnoreCase);

        bool? reachable = null;
        IReadOnlyList<string> discovered = [];
        if (configured && TryBuildModelsUri(provider.Endpoint, out var modelsUri))
        {
            (reachable, discovered) = await ProbeModelsAsync(modelsUri, provider.ApiKey!, cancellationToken);
        }

        var status = new AdminAiProviderStatusDto(
            Name: ProviderName,
            IsActive: isActive,
            IsConfigured: configured && !string.IsNullOrWhiteSpace(defaultModel),
            IsLocal: IsLocal,
            DefaultModel: defaultModel,
            Region: provider.Region,
            EndpointConfigured: endpointConfigured,
            Reachable: reachable,
            CanManageModels: false,
            ManagementMode: ManagementMode);

        var models = new List<AdminAiModelOptionDto>();
        foreach (var modelName in discovered)
        {
            var isDefault = isActive && string.Equals(modelName, defaultModel, StringComparison.OrdinalIgnoreCase);
            var isConfiguredEmbedding = isEmbeddingProvider
                && string.Equals(modelName, provider.EmbeddingModel?.Trim(), StringComparison.OrdinalIgnoreCase);
            var modelKind = isConfiguredEmbedding
                ? AiModelKinds.Embedding
                : AiProviderTransport.ClassifyModelKind(modelName);

            models.Add(new AdminAiModelOptionDto(
                Provider: ProviderName,
                Model: modelName,
                Label: modelName,
                InputPricePer1kTokensUsd: 0m,
                OutputPricePer1kTokensUsd: 0m,
                IsInstalledLocally: false,
                IsConfiguredDefault: isDefault,
                IsRecommended: false,
                CanActivate: configured && modelKind == AiModelKinds.Chat && !isDefault,
                CanDelete: false,
                ModelKind: modelKind,
                IsConfiguredEmbedding: isConfiguredEmbedding));
        }

        if (discovered.Count == 0 && configured && !string.IsNullOrWhiteSpace(defaultModel))
        {
            var modelKind = AiProviderTransport.ClassifyModelKind(defaultModel);
            models.Add(new AdminAiModelOptionDto(
                Provider: ProviderName,
                Model: defaultModel,
                Label: defaultModel,
                InputPricePer1kTokensUsd: 0m,
                OutputPricePer1kTokensUsd: 0m,
                IsInstalledLocally: false,
                IsConfiguredDefault: isActive,
                IsRecommended: false,
                CanActivate: !isActive && modelKind == AiModelKinds.Chat,
                CanDelete: false,
                ModelKind: modelKind));
        }

        return new AiProviderDiscoveryResult(status, models);
    }

    internal static bool TryBuildModelsUri(string? endpoint, out Uri modelsUri)
    {
        modelsUri = default!;
        if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var baseUri))
        {
            return false;
        }

        if (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var builder = new UriBuilder(baseUri);
        var path = builder.Path.TrimEnd('/');
        builder.Path = $"{path}/models";
        builder.Query = string.Empty;
        modelsUri = builder.Uri;
        return true;
    }

    private async Task<(bool Reachable, IReadOnlyList<string> Models)> ProbeModelsAsync(
        Uri modelsUri,
        string apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(AiProviderTransport.DiscoveryProbeTimeoutSeconds));

            using var request = new HttpRequestMessage(HttpMethod.Get, modelsUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            using var response = await httpClient.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (false, []);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);
            if (!doc.RootElement.TryGetProperty("data", out var dataProp) || dataProp.ValueKind != JsonValueKind.Array)
            {
                return (true, []);
            }

            var models = new List<string>();
            foreach (var item in dataProp.EnumerateArray())
            {
                var id = item.TryGetProperty("id", out var idProp) ? idProp.GetString()?.Trim() : null;
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (ExcludedNonTextTokens.Any(token => id.Contains(token, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                models.Add(id);
            }

            return (
                true,
                models
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
                    .Take(MaxListedModels)
                    .ToArray());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, []);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return (false, []);
        }
    }
}
