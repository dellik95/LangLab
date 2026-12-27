using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Providers.Ollama;

public sealed partial class OllamaModelManager(
    IOptions<AiGatewayOptions> optionsAccessor,
    IAiAvailabilityChecker availabilityChecker,
    HttpClient httpClient) : IOllamaModelManager
{
    private const string PullApiPath = "/api/pull";
    private const string DeleteApiPath = "/api/delete";
    private const string StatusPulled = "pulled";
    private const string StatusDeleted = "deleted";

    public async Task<Outcome<AdminAiModelActionResultDto>> PullModelAsync(
        PullOllamaModelRequest request,
        CancellationToken cancellationToken = default)
    {
        var model = request.Model?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model) || !ModelTagRegex().IsMatch(model))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "model",
                "Specify a valid Ollama model tag (for example, qwen2.5:7b-instruct or llama3.2:3b).",
                AiErrorCodes.ModelValidationFailed));
        }

        var options = optionsAccessor.Value;
        if (!OllamaAiProviderStrategy.TryBuildApiUri(options.Ollama.Endpoint, PullApiPath, out var pullUri))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "endpoint",
                "Ollama endpoint is not configured on the server.",
                AiErrorCodes.ProviderNotConfigured));
        }

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                pullUri,
                new { name = model, stream = false },
                cancellationToken);

            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            var ollamaError = AiProviderTransport.TryExtractErrorMessage(payload);

            if (!response.IsSuccessStatusCode || !string.IsNullOrWhiteSpace(ollamaError))
            {
                return new DomainFailure(new UnexpectedFailure(
                    AiErrorCodes.ModelOperationFailed,
                    ollamaError ?? $"Ollama pull failed with HTTP {(int)response.StatusCode}.",
                    UpstreamErrorKind.BadGateway));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                "Timed out while pulling the model from Ollama.",
                UpstreamErrorKind.GatewayTimeout));
        }
        catch (HttpRequestException ex)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderUnavailable,
                $"Ollama endpoint is unreachable: {ex.Message}",
                UpstreamErrorKind.ServiceUnavailable));
        }

        var activated = false;
        if (request.SetAsDefault)
        {
            options.SetRuntimeProviderAndModel(AiProviderNames.Ollama, model);
            activated = true;
        }

        availabilityChecker.InvalidateCache();

        var message = activated
            ? $"Pulled Ollama model '{model}' and activated it as the default model."
            : $"Pulled Ollama model '{model}'.";

        return new AdminAiModelActionResultDto(
            Provider: AiProviderNames.Ollama,
            Model: model,
            Activated: activated,
            Status: StatusPulled,
            Message: message);
    }

    public async Task<Outcome<AdminAiModelActionResultDto>> DeleteModelAsync(
        string model,
        CancellationToken cancellationToken = default)
    {
        var normalizedModel = Uri.UnescapeDataString(model ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedModel) || !ModelTagRegex().IsMatch(normalizedModel))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "model",
                "Specify a valid Ollama model tag to delete.",
                AiErrorCodes.ModelValidationFailed));
        }

        var options = optionsAccessor.Value;
        if (!OllamaAiProviderStrategy.TryBuildApiUri(options.Ollama.Endpoint, DeleteApiPath, out var deleteUri))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "endpoint",
                "Ollama endpoint is not configured on the server.",
                AiErrorCodes.ProviderNotConfigured));
        }

        var activeDefault = options.GetEffectiveProviderModel(AiProviderNames.Ollama);
        if (string.Equals(options.EffectiveProvider, AiProviderNames.Ollama, StringComparison.OrdinalIgnoreCase)
            && AiProviderTransport.IsModelTagMatch(activeDefault, normalizedModel))
        {
            return new DomainFailure(new ConflictFailure(
                AiErrorCodes.ModelInUse,
                $"Cannot delete active default Ollama model '{normalizedModel}'. Activate another model first."));
        }

        if (string.Equals(options.EmbeddingProvider, AiProviderNames.Ollama, StringComparison.OrdinalIgnoreCase)
            && AiProviderTransport.IsModelTagMatch(options.Ollama.EmbeddingModel, normalizedModel))
        {
            return new DomainFailure(new ConflictFailure(
                AiErrorCodes.ModelInUse,
                $"Cannot delete Ollama model '{normalizedModel}' because it is configured for embeddings."));
        }

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Delete, deleteUri)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { name = normalizedModel }),
                    Encoding.UTF8,
                    "application/json")
            };

            using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new DomainFailure(new NotFoundFailure(
                    AiErrorCodes.ModelNotFound,
                    $"Ollama model '{normalizedModel}' was not found."));
            }

            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            var ollamaError = AiProviderTransport.TryExtractErrorMessage(payload);
            if (!response.IsSuccessStatusCode || !string.IsNullOrWhiteSpace(ollamaError))
            {
                return new DomainFailure(new UnexpectedFailure(
                    AiErrorCodes.ModelOperationFailed,
                    ollamaError ?? $"Ollama delete failed with HTTP {(int)response.StatusCode}.",
                    UpstreamErrorKind.BadGateway));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                "Timed out while deleting the model from Ollama.",
                UpstreamErrorKind.GatewayTimeout));
        }
        catch (HttpRequestException ex)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderUnavailable,
                $"Ollama endpoint is unreachable: {ex.Message}",
                UpstreamErrorKind.ServiceUnavailable));
        }

        availabilityChecker.InvalidateCache();

        return new AdminAiModelActionResultDto(
            Provider: AiProviderNames.Ollama,
            Model: normalizedModel,
            Activated: false,
            Status: StatusDeleted,
            Message: $"Deleted Ollama model '{normalizedModel}'.");
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._:/-]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex ModelTagRegex();
}
