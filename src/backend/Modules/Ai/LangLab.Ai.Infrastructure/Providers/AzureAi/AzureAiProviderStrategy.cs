using System.ClientModel;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenAI;

namespace LangLab.Ai.Infrastructure.Providers.AzureAi;

public sealed class AzureAiProviderStrategy : IAiProviderStrategy
{
    private const string DataPlaneDeploymentsApiVersion = "2023-03-15-preview";
    private const string DataPlaneModelsApiVersion = "2024-10-21";

    private readonly HttpClient _httpClient;
    private readonly TokenCredential? _credentialOverride;

    [ActivatorUtilitiesConstructor]
    public AzureAiProviderStrategy(HttpClient httpClient)
        : this(httpClient, credentialOverride: null)
    {
    }

    internal AzureAiProviderStrategy(HttpClient httpClient, TokenCredential? credentialOverride)
    {
        _httpClient = httpClient;
        _credentialOverride = credentialOverride;
    }

    public string ProviderName => AiProviderNames.AzureAI;
    public int DisplayOrder => 2;
    public bool IsLocal => false;
    public string? ManagementMode => AiProviderManagementModes.AzureDeployment;

    public AiProviderOptions GetOptions(AiGatewayOptions gatewayOptions) => gatewayOptions.AzureAI;

    public void ValidateConnection(AiProviderOptions provider, ValidateOptionsResultBuilder errors)
    {
        if (!Uri.TryCreate(provider.Endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            errors.AddError($"AI:{ProviderName}:Endpoint must be an absolute HTTPS URL.");
        }
    }

    public OpenAIClient CreateOpenAiClient(AiGatewayOptions gatewayOptions, AiProviderOptions provider, bool chat)
    {
        var endpoint = new Uri(provider.Endpoint);
        var azureOptions = new AzureOpenAIClientOptions();
        AiProviderTransport.ConfigureClientPipeline(azureOptions, gatewayOptions, chat);

        return string.IsNullOrWhiteSpace(provider.ApiKey)
            ? new AzureOpenAIClient(endpoint, _credentialOverride ?? new DefaultAzureCredential(), azureOptions)
            : new AzureOpenAIClient(endpoint, new ApiKeyCredential(provider.ApiKey), azureOptions);
    }

    public void ConfigureChatOptions(ChatOptions chatOptions, int maxOutputTokens)
    {
        // Standard Azure OpenAI ChatOptions require no wire overrides.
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
        IReadOnlyList<DiscoveredAzureDeployment> deployments = [];

        if (provider.HasAzureManagementConfig)
        {
            (reachable, deployments) = await ProbeArmDeploymentsAsync(provider, cancellationToken);
        }

        if (deployments.Count == 0 && endpointConfigured)
        {
            var (dataPlaneReachable, dataPlaneDeployments) = await ProbeDataPlaneAsync(provider, cancellationToken);
            if (dataPlaneReachable || reachable is null)
            {
                reachable = dataPlaneReachable;
            }

            if (dataPlaneDeployments.Count > 0)
            {
                deployments = dataPlaneDeployments;
            }
        }

        var status = new AdminAiProviderStatusDto(
            Name: ProviderName,
            IsActive: isActive,
            IsConfigured: endpointConfigured && !string.IsNullOrWhiteSpace(defaultModel),
            IsLocal: IsLocal,
            DefaultModel: defaultModel,
            Region: string.IsNullOrWhiteSpace(provider.Region) ? gatewayOptions.Region : provider.Region,
            EndpointConfigured: endpointConfigured,
            Reachable: reachable,
            CanManageModels: provider.HasAzureManagementConfig,
            ManagementMode: ManagementMode);

        var models = new List<AdminAiModelOptionDto>();
        foreach (var dep in deployments)
        {
            var isDefault = isActive && string.Equals(dep.DeploymentName, defaultModel, StringComparison.OrdinalIgnoreCase);
            var isConfiguredEmbedding = isEmbeddingProvider
                && string.Equals(dep.DeploymentName, provider.EmbeddingModel?.Trim(), StringComparison.OrdinalIgnoreCase);
            var modelKind = isConfiguredEmbedding
                ? AiModelKinds.Embedding
                : AiProviderTransport.ClassifyModelKind(dep.BaseModelName ?? dep.DeploymentName);

            models.Add(new AdminAiModelOptionDto(
                Provider: ProviderName,
                Model: dep.DeploymentName,
                Label: string.IsNullOrWhiteSpace(dep.BaseModelName) || string.Equals(dep.BaseModelName, dep.DeploymentName, StringComparison.OrdinalIgnoreCase)
                    ? dep.DeploymentName
                    : $"{dep.DeploymentName} ({dep.BaseModelName})",
                InputPricePer1kTokensUsd: 0m,
                OutputPricePer1kTokensUsd: 0m,
                IsInstalledLocally: false,
                IsConfiguredDefault: isDefault,
                IsRecommended: false,
                SizeLabel: dep.SkuCapacity > 0 ? $"{dep.SkuCapacity}K TPM" : null,
                Details: BuildDetails(dep),
                CanActivate: endpointConfigured && modelKind == AiModelKinds.Chat && !isDefault,
                CanDelete: false,
                ModelKind: modelKind,
                IsConfiguredEmbedding: isConfiguredEmbedding));
        }

        if (deployments.Count == 0 && endpointConfigured && !string.IsNullOrWhiteSpace(defaultModel))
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

    internal static Uri BuildDeploymentsUri(AiProviderOptions azure, string? deploymentName = null)
    {
        var basePath =
            $"https://management.azure.com/subscriptions/{Uri.EscapeDataString(azure.SubscriptionId!.Trim())}" +
            $"/resourceGroups/{Uri.EscapeDataString(azure.ResourceGroup!.Trim())}" +
            $"/providers/Microsoft.CognitiveServices/accounts/{Uri.EscapeDataString(azure.AccountName!.Trim())}" +
            "/deployments";
        var fullPath = string.IsNullOrWhiteSpace(deploymentName)
            ? basePath
            : $"{basePath}/{Uri.EscapeDataString(deploymentName.Trim())}";
        return new Uri($"{fullPath}?api-version={Uri.EscapeDataString(azure.EffectiveManagementApiVersion)}");
    }

    internal static bool TryBuildDataPlaneUri(string? endpoint, string relativePath, string apiVersion, out Uri uri)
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
        if (path.EndsWith("/openai", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^7];
        }

        builder.Path = $"{path}/{relativePath.TrimStart('/')}";
        builder.Query = $"api-version={Uri.EscapeDataString(apiVersion)}";
        uri = builder.Uri;
        return true;
    }

    private async Task<(bool Reachable, IReadOnlyList<DiscoveredAzureDeployment> Deployments)> ProbeArmDeploymentsAsync(
        AiProviderOptions azure,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(AiProviderTransport.DiscoveryProbeTimeoutSeconds));

            var credential = _credentialOverride ?? new DefaultAzureCredential();
            var token = await credential.GetTokenAsync(
                new TokenRequestContext([AiProviderTransport.AzureManagementScope]),
                timeoutCts.Token);

            using var request = new HttpRequestMessage(HttpMethod.Get, BuildDeploymentsUri(azure));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            using var response = await _httpClient.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (false, []);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);
            if (!doc.RootElement.TryGetProperty("value", out var valueProp) || valueProp.ValueKind != JsonValueKind.Array)
            {
                return (true, []);
            }

            var deployments = new List<DiscoveredAzureDeployment>();
            foreach (var item in valueProp.EnumerateArray())
            {
                var name = item.TryGetProperty("name", out var nameProp) ? nameProp.GetString()?.Trim() : null;
                if (string.IsNullOrWhiteSpace(name)) continue;

                string? modelName = null;
                string? modelVersion = null;
                string? provisioningState = null;
                if (item.TryGetProperty("properties", out var props) && props.ValueKind == JsonValueKind.Object)
                {
                    if (props.TryGetProperty("model", out var modelObj) && modelObj.ValueKind == JsonValueKind.Object)
                    {
                        modelName = modelObj.TryGetProperty("name", out var mn) ? mn.GetString()?.Trim() : null;
                        modelVersion = modelObj.TryGetProperty("version", out var mv) ? mv.GetString()?.Trim() : null;
                    }

                    provisioningState = props.TryGetProperty("provisioningState", out var ps) ? ps.GetString()?.Trim() : null;
                }

                string? skuName = null;
                var skuCapacity = 0;
                if (item.TryGetProperty("sku", out var sku) && sku.ValueKind == JsonValueKind.Object)
                {
                    skuName = sku.TryGetProperty("name", out var sn) ? sn.GetString()?.Trim() : null;
                    if (sku.TryGetProperty("capacity", out var sc) && sc.TryGetInt32(out var cap))
                    {
                        skuCapacity = cap;
                    }
                }

                deployments.Add(new DiscoveredAzureDeployment(name, modelName, modelVersion, skuName, skuCapacity, provisioningState));
            }

            return (true, deployments);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, []);
        }
        catch (Exception)
        {
            return (false, []);
        }
    }

    private async Task<(bool Reachable, IReadOnlyList<DiscoveredAzureDeployment> Deployments)> ProbeDataPlaneAsync(
        AiProviderOptions azure,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(AiProviderTransport.DiscoveryProbeTimeoutSeconds));

            string? bearerToken = null;
            if (string.IsNullOrWhiteSpace(azure.ApiKey))
            {
                var credential = _credentialOverride ?? new DefaultAzureCredential();
                var token = await credential.GetTokenAsync(
                    new TokenRequestContext([AiProviderTransport.AzureCognitiveServicesScope]),
                    timeoutCts.Token);
                bearerToken = token.Token;
            }

            if (TryBuildDataPlaneUri(azure.Endpoint, "/openai/deployments", DataPlaneDeploymentsApiVersion, out var deploymentsUri))
            {
                var (ok, items) = await FetchDataPlaneListAsync(deploymentsUri, azure.ApiKey, bearerToken, timeoutCts.Token);
                if (ok && items.Count > 0)
                {
                    return (true, items);
                }

                if (ok)
                {
                    return (true, []);
                }
            }

            if (TryBuildDataPlaneUri(azure.Endpoint, "/openai/models", DataPlaneModelsApiVersion, out var modelsUri))
            {
                return await FetchDataPlaneListAsync(modelsUri, azure.ApiKey, bearerToken, timeoutCts.Token);
            }

            return (false, []);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, []);
        }
        catch (Exception)
        {
            return (false, []);
        }
    }

    private async Task<(bool Reachable, IReadOnlyList<DiscoveredAzureDeployment> Deployments)> FetchDataPlaneListAsync(
        Uri uri,
        string? apiKey,
        string? bearerToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Add("api-key", apiKey.Trim());
        }
        else if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return (false, []);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!doc.RootElement.TryGetProperty("data", out var dataProp) || dataProp.ValueKind != JsonValueKind.Array)
        {
            return (true, []);
        }

        var deployments = new List<DiscoveredAzureDeployment>();
        foreach (var item in dataProp.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var idProp) ? idProp.GetString()?.Trim() : null;
            if (string.IsNullOrWhiteSpace(id)) continue;

            var modelName = item.TryGetProperty("model", out var modelProp) && modelProp.ValueKind == JsonValueKind.String
                ? modelProp.GetString()?.Trim()
                : null;
            var status = item.TryGetProperty("status", out var statusProp) && statusProp.ValueKind == JsonValueKind.String
                ? statusProp.GetString()?.Trim()
                : null;

            deployments.Add(new DiscoveredAzureDeployment(id, modelName, null, null, 0, status));
        }

        return (true, deployments);
    }

    private static string? BuildDetails(DiscoveredAzureDeployment dep)
    {
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(dep.ModelVersion)) parts.Add($"v{dep.ModelVersion}");
        if (!string.IsNullOrWhiteSpace(dep.SkuName)) parts.Add(dep.SkuName);
        if (!string.IsNullOrWhiteSpace(dep.ProvisioningState)) parts.Add(dep.ProvisioningState);
        return parts.Count > 0 ? string.Join(" · ", parts) : null;
    }

    private sealed record DiscoveredAzureDeployment(
        string DeploymentName,
        string? BaseModelName,
        string? ModelVersion,
        string? SkuName,
        int SkuCapacity,
        string? ProvisioningState);
}
