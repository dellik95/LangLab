using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Identity;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Providers.AzureAi;

public sealed partial class AzureAiModelManager : IAzureAiModelManager
{
    private const string StatusDeployed = "deployed";

    private readonly IOptions<AiGatewayOptions> _optionsAccessor;
    private readonly IAiAvailabilityChecker _availabilityChecker;
    private readonly HttpClient _httpClient;
    private readonly TokenCredential? _credentialOverride;

    [ActivatorUtilitiesConstructor]
    public AzureAiModelManager(
        IOptions<AiGatewayOptions> optionsAccessor,
        IAiAvailabilityChecker availabilityChecker,
        HttpClient httpClient)
        : this(optionsAccessor, availabilityChecker, httpClient, credentialOverride: null)
    {
    }

    internal AzureAiModelManager(
        IOptions<AiGatewayOptions> optionsAccessor,
        IAiAvailabilityChecker availabilityChecker,
        HttpClient httpClient,
        TokenCredential? credentialOverride)
    {
        _optionsAccessor = optionsAccessor;
        _availabilityChecker = availabilityChecker;
        _httpClient = httpClient;
        _credentialOverride = credentialOverride;
    }

    public async Task<Outcome<AdminAiModelActionResultDto>> CreateDeploymentAsync(
        CreateAzureDeploymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var deploymentName = request.DeploymentName?.Trim() ?? string.Empty;
        var modelName = request.ModelName?.Trim() ?? string.Empty;
        var modelVersion = string.IsNullOrWhiteSpace(request.ModelVersion) ? null : request.ModelVersion.Trim();
        var skuName = string.IsNullOrWhiteSpace(request.SkuName)
            ? AiModelManagementLimits.DefaultAzureSkuName
            : request.SkuName.Trim();

        var fieldErrors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(deploymentName) || !DeploymentNameRegex().IsMatch(deploymentName))
        {
            fieldErrors["deploymentName"] = ["Deployment name must be 2-64 alphanumeric characters, dots, hyphens, or underscores."];
        }

        if (string.IsNullOrWhiteSpace(modelName) || !ModelNameRegex().IsMatch(modelName))
        {
            fieldErrors["modelName"] = ["Specify a valid Azure model name (for example, gpt-4o-mini or gpt-4.1-mini)."];
        }

        if (!AiModelManagementLimits.AllowedAzureSkuNames.Contains(skuName, StringComparer.OrdinalIgnoreCase))
        {
            fieldErrors["skuName"] = [$"SKU must be one of: {string.Join(", ", AiModelManagementLimits.AllowedAzureSkuNames)}."];
        }

        if (request.SkuCapacity < AiModelManagementLimits.MinAzureSkuCapacity
            || request.SkuCapacity > AiModelManagementLimits.MaxAzureSkuCapacity)
        {
            fieldErrors["skuCapacity"] = [$"SKU capacity must be between {AiModelManagementLimits.MinAzureSkuCapacity} and {AiModelManagementLimits.MaxAzureSkuCapacity}."];
        }

        if (fieldErrors.Count > 0)
        {
            return new DomainFailure(ValidationFailure.FromFields(
                fieldErrors,
                AiErrorCodes.ModelValidationFailed,
                "Invalid Azure AI deployment parameters."));
        }

        var options = _optionsAccessor.Value;
        if (!options.AzureAI.HasAzureManagementConfig)
        {
            return new DomainFailure(ValidationFailure.ForField(
                "azureManagement",
                "Azure AI management settings (AI:AzureAI:SubscriptionId, ResourceGroup, AccountName) must be configured on the server to create deployments.",
                AiErrorCodes.ProviderNotConfigured));
        }

        AccessToken token;
        try
        {
            var credential = _credentialOverride ?? new DefaultAzureCredential();
            token = await credential.GetTokenAsync(
                new TokenRequestContext([AiProviderTransport.AzureManagementScope]),
                cancellationToken);
        }
        catch (Exception ex) when (ex is AuthenticationFailedException or CredentialUnavailableException)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderUnavailable,
                $"Azure management credentials are unavailable on this host: {ex.Message}",
                UpstreamErrorKind.ServiceUnavailable));
        }

        var normalizedSku = AiModelManagementLimits.AllowedAzureSkuNames
            .First(s => string.Equals(s, skuName, StringComparison.OrdinalIgnoreCase));

        var modelObject = new Dictionary<string, object?>
        {
            ["format"] = AiModelManagementLimits.DefaultAzureModelFormat,
            ["name"] = modelName
        };
        if (modelVersion is not null)
        {
            modelObject["version"] = modelVersion;
        }

        var armBody = new Dictionary<string, object?>
        {
            ["sku"] = new { name = normalizedSku, capacity = request.SkuCapacity },
            ["properties"] = new { model = modelObject }
        };

        try
        {
            var armUri = AzureAiProviderStrategy.BuildDeploymentsUri(options.AzureAI, deploymentName);
            using var httpRequest = new HttpRequestMessage(HttpMethod.Put, armUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(armBody), Encoding.UTF8, "application/json")
            };
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var azureError = AiProviderTransport.TryExtractErrorMessage(payload)
                    ?? $"Azure ARM deployment failed with HTTP {(int)response.StatusCode}.";
                if (response.StatusCode == HttpStatusCode.BadRequest)
                {
                    return new DomainFailure(ValidationFailure.ForField(
                        "deploymentName",
                        azureError,
                        AiErrorCodes.ModelValidationFailed));
                }

                return new DomainFailure(new UnexpectedFailure(
                    AiErrorCodes.ModelOperationFailed,
                    azureError,
                    UpstreamErrorKind.BadGateway));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                "Timed out while creating the Azure AI deployment.",
                UpstreamErrorKind.GatewayTimeout));
        }
        catch (HttpRequestException ex)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderUnavailable,
                $"Azure management API is unreachable: {ex.Message}",
                UpstreamErrorKind.ServiceUnavailable));
        }

        var activated = false;
        if (request.SetAsDefault && string.Equals(options.Provider, AiProviderNames.AzureAI, StringComparison.OrdinalIgnoreCase))
        {
            options.SetRuntimeModel(AiProviderNames.AzureAI, deploymentName);
            activated = true;
        }

        _availabilityChecker.InvalidateCache();

        var message = activated
            ? $"Created Azure AI deployment '{deploymentName}' ({modelName}) and activated it as the default model."
            : $"Created Azure AI deployment '{deploymentName}' ({modelName}).";

        return new AdminAiModelActionResultDto(
            Provider: AiProviderNames.AzureAI,
            Model: deploymentName,
            Activated: activated,
            Status: StatusDeployed,
            Message: message);
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{1,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex DeploymentNameRegex();

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{1,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex ModelNameRegex();
}
