using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Providers;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiModelManager(
    IOptions<AiGatewayOptions> optionsAccessor,
    IAiProviderStrategyResolver strategyResolver,
    IOllamaModelManager ollamaModelManager,
    IAzureAiModelManager azureAiModelManager,
    IAiRuntimeCatalog runtimeCatalog,
    IAiAvailabilityChecker availabilityChecker) : IAiModelManager
{
    public Task<Outcome<AdminAiModelActionResultDto>> PullOllamaModelAsync(
        PullOllamaModelRequest request,
        CancellationToken cancellationToken = default) =>
        ollamaModelManager.PullModelAsync(request, cancellationToken);

    public Task<Outcome<AdminAiModelActionResultDto>> DeleteOllamaModelAsync(
        string model,
        CancellationToken cancellationToken = default) =>
        ollamaModelManager.DeleteModelAsync(model, cancellationToken);

    public Task<Outcome<AdminAiModelActionResultDto>> CreateAzureDeploymentAsync(
        CreateAzureDeploymentRequest request,
        CancellationToken cancellationToken = default) =>
        azureAiModelManager.CreateDeploymentAsync(request, cancellationToken);

    public async Task<Outcome<AdminAiRuntimeDto>> SetDefaultModelAsync(
        SetDefaultAiModelRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = request.Provider?.Trim() ?? string.Empty;
        var model = request.Model?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(model))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "model",
                "Both provider and model must be specified.",
                AiErrorCodes.ModelValidationFailed));
        }

        var options = optionsAccessor.Value;
        var strategy = strategyResolver.TryResolve(provider);
        if (strategy is null)
        {
            return new DomainFailure(ValidationFailure.ForField(
                "provider",
                $"Unsupported AI provider '{provider}'.",
                AiErrorCodes.ModelValidationFailed));
        }

        if (!string.Equals(options.Provider, strategy.ProviderName, StringComparison.OrdinalIgnoreCase))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "provider",
                $"Active AI provider is '{options.Provider}'. Switch the active provider in server configuration first.",
                AiErrorCodes.ProviderNotActive));
        }

        var discovery = await strategy.DiscoverAsync(options, isActive: true, cancellationToken);
        var discovered = discovery.Models.FirstOrDefault(m =>
            string.Equals(m.Model, model, StringComparison.OrdinalIgnoreCase));

        if (discovered is null)
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.ModelNotFound,
                $"Model '{model}' was not found in the live catalog for provider '{strategy.ProviderName}'."));
        }

        options.SetRuntimeModel(strategy.ProviderName, discovered.Model);
        availabilityChecker.InvalidateCache();

        return await runtimeCatalog.GetRuntimeAsync(cancellationToken);
    }
}
