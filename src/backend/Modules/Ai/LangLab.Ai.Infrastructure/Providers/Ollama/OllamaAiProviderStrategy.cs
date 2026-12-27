using System.ClientModel;
using System.Globalization;
using System.Text.Json;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace LangLab.Ai.Infrastructure.Providers.Ollama;

public sealed class OllamaAiProviderStrategy(HttpClient httpClient) : IAiProviderStrategy
{
    internal const string TagsApiPath = "/api/tags";
    private const string DefaultLocalRegion = "local";

    public string ProviderName => AiProviderNames.Ollama;
    public int DisplayOrder => 1;
    public bool IsLocal => true;
    public string? ManagementMode => AiProviderManagementModes.OllamaPull;

    public AiProviderOptions GetOptions(AiGatewayOptions gatewayOptions) => gatewayOptions.Ollama;

    public void ValidateConnection(AiProviderOptions provider, ValidateOptionsResultBuilder errors)
    {
        if (!Uri.TryCreate(provider.Endpoint, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errors.AddError($"AI:{ProviderName}:Endpoint must be an absolute HTTP or HTTPS URL.");
        }
    }

    public OpenAIClient CreateOpenAiClient(AiGatewayOptions gatewayOptions, AiProviderOptions provider, bool chat)
    {
        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(provider.Endpoint) };
        AiProviderTransport.ConfigureClientPipeline(clientOptions, gatewayOptions, chat);

        // Ollama allows unauthenticated local requests; the OpenAI SDK still requires a non-empty credential.
        var key = string.IsNullOrWhiteSpace(provider.ApiKey) ? ProviderName : provider.ApiKey;
        return new OpenAIClient(new ApiKeyCredential(key), clientOptions);
    }

    public void ConfigureChatOptions(ChatOptions chatOptions, int maxOutputTokens)
    {
        chatOptions.RawRepresentationFactory = _ => CreateCompletionOptions(maxOutputTokens);
    }

    internal static OpenAI.Chat.ChatCompletionOptions CreateCompletionOptions(int limit)
    {
        // Ollama 0.40.22 ignores the SDK's max_completion_tokens. Send the same cap as max_tokens.
        var request = new OpenAI.Chat.ChatCompletionOptions();
#pragma warning disable SCME0001 // OpenAI SDK exposes additional wire properties only through JsonPatch.
        request.Patch.Set("$.max_tokens"u8, limit);
#pragma warning restore SCME0001
        return request;
    }

    public async Task<AiProviderDiscoveryResult> DiscoverAsync(
        AiGatewayOptions gatewayOptions,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var provider = GetOptions(gatewayOptions);
        var defaultModel = gatewayOptions.GetEffectiveProviderModel(ProviderName);
        var endpointConfigured = !string.IsNullOrWhiteSpace(provider.Endpoint);
        var isEmbeddingProvider = string.Equals(
            gatewayOptions.EmbeddingProvider,
            ProviderName,
            StringComparison.OrdinalIgnoreCase);

        bool? reachable = null;
        IReadOnlyList<DiscoveredOllamaModel> discovered = [];
        if (endpointConfigured && TryBuildApiUri(provider.Endpoint, TagsApiPath, out var tagsUri))
        {
            (reachable, discovered) = await ProbeTagsAsync(tagsUri, cancellationToken);
        }

        var status = new AdminAiProviderStatusDto(
            Name: ProviderName,
            IsActive: isActive,
            IsConfigured: endpointConfigured && !string.IsNullOrWhiteSpace(defaultModel),
            IsLocal: IsLocal,
            DefaultModel: defaultModel,
            Region: string.IsNullOrWhiteSpace(provider.Region) ? DefaultLocalRegion : provider.Region,
            EndpointConfigured: endpointConfigured,
            Reachable: reachable,
            CanManageModels: endpointConfigured && reachable == true,
            ManagementMode: endpointConfigured ? ManagementMode : null);

        var models = discovered.Select(local =>
        {
            var isDefault = isActive && AiProviderTransport.IsModelTagMatch(defaultModel, local.Name);
            var isConfiguredEmbedding = isEmbeddingProvider
                && AiProviderTransport.IsModelTagMatch(provider.EmbeddingModel, local.Name);
            var modelKind = isConfiguredEmbedding
                ? AiModelKinds.Embedding
                : AiProviderTransport.ClassifyModelKind(local.Name, local.Families);

            return new AdminAiModelOptionDto(
                Provider: ProviderName,
                Model: local.Name,
                Label: local.Name,
                InputPricePer1kTokensUsd: 0m,
                OutputPricePer1kTokensUsd: 0m,
                IsInstalledLocally: true,
                IsConfiguredDefault: isDefault,
                IsRecommended: false,
                SizeLabel: local.SizeBytes > 0 ? FormatBytes(local.SizeBytes) : null,
                Details: local.Details,
                CanActivate: endpointConfigured && modelKind == AiModelKinds.Chat && !isDefault,
                CanDelete: !isDefault && !isConfiguredEmbedding,
                ModelKind: modelKind,
                IsConfiguredEmbedding: isConfiguredEmbedding);
        }).ToArray();

        return new AiProviderDiscoveryResult(status, models);
    }

    internal static bool TryBuildApiUri(string? endpoint, string relativeApiPath, out Uri uri)
    {
        uri = default!;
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
        if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^3];
        }

        builder.Path = $"{path}/{relativeApiPath.TrimStart('/')}";
        builder.Query = string.Empty;
        uri = builder.Uri;
        return true;
    }

    private async Task<(bool Reachable, IReadOnlyList<DiscoveredOllamaModel> Models)> ProbeTagsAsync(
        Uri tagsUri,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(AiProviderTransport.DiscoveryProbeTimeoutSeconds));

            using var response = await httpClient.GetAsync(tagsUri, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (false, []);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);
            if (!doc.RootElement.TryGetProperty("models", out var modelsProp) || modelsProp.ValueKind != JsonValueKind.Array)
            {
                return (true, []);
            }

            var items = new List<DiscoveredOllamaModel>();
            foreach (var item in modelsProp.EnumerateArray())
            {
                if (!item.TryGetProperty("name", out var nameProp) || nameProp.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var name = nameProp.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var size = item.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out var parsedSize)
                    ? parsedSize
                    : 0L;

                string? details = null;
                var families = new List<string>();
                if (item.TryGetProperty("details", out var detailsProp) && detailsProp.ValueKind == JsonValueKind.Object)
                {
                    var parts = new List<string>(2);
                    if (detailsProp.TryGetProperty("parameter_size", out var paramSize) && paramSize.ValueKind == JsonValueKind.String)
                    {
                        var val = paramSize.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(val)) parts.Add(val);
                    }

                    if (detailsProp.TryGetProperty("quantization_level", out var quant) && quant.ValueKind == JsonValueKind.String)
                    {
                        var val = quant.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(val)) parts.Add(val);
                    }

                    if (detailsProp.TryGetProperty("family", out var familyProp) && familyProp.ValueKind == JsonValueKind.String)
                    {
                        var val = familyProp.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(val)) families.Add(val);
                    }

                    if (detailsProp.TryGetProperty("families", out var familiesProp) && familiesProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var fam in familiesProp.EnumerateArray())
                        {
                            var val = fam.ValueKind == JsonValueKind.String ? fam.GetString()?.Trim() : null;
                            if (!string.IsNullOrWhiteSpace(val)) families.Add(val);
                        }
                    }

                    if (parts.Count > 0) details = string.Join(" · ", parts);
                }

                items.Add(new DiscoveredOllamaModel(name, size, details, families));
            }

            return (true, items);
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

    private static string FormatBytes(long bytes)
    {
        const double GiB = 1024d * 1024d * 1024d;
        const double MiB = 1024d * 1024d;
        if (bytes >= GiB)
        {
            return $"{(bytes / GiB).ToString("0.0", CultureInfo.InvariantCulture)} GB";
        }

        return $"{(bytes / MiB).ToString("0", CultureInfo.InvariantCulture)} MB";
    }

    private sealed record DiscoveredOllamaModel(
        string Name,
        long SizeBytes,
        string? Details,
        IReadOnlyList<string> Families);
}
