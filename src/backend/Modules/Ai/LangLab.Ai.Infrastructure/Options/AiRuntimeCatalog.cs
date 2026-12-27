using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Infrastructure.Providers;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiRuntimeCatalog(
    IOptions<AiGatewayOptions> optionsAccessor,
    IAiProviderStrategyResolver strategyResolver) : IAiRuntimeCatalog
{
    public async Task<AdminAiRuntimeDto> GetRuntimeAsync(CancellationToken cancellationToken = default)
    {
        var options = optionsAccessor.Value;
        var activeProvider = string.IsNullOrWhiteSpace(options.Provider)
            ? string.Empty
            : options.Provider.Trim();
        var embeddingProvider = string.IsNullOrWhiteSpace(options.EmbeddingProvider)
            ? AiGatewayOptions.Disabled
            : options.EmbeddingProvider.Trim();

        var discoveries = await Task.WhenAll(
            strategyResolver.All.Select(strategy =>
                strategy.DiscoverAsync(
                    options,
                    isActive: string.Equals(activeProvider, strategy.ProviderName, StringComparison.OrdinalIgnoreCase),
                    cancellationToken)));

        var providers = new List<AdminAiProviderStatusDto>(discoveries.Length);
        var models = new Dictionary<string, AdminAiModelOptionDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var discovery in discoveries)
        {
            providers.Add(discovery.Status);
            foreach (var model in discovery.Models)
            {
                var key = $"{model.Provider.Trim()}::{model.Model.Trim()}";
                models[key] = model;
            }
        }

        var gateway = (IAiGatewayOptions)options;
        var embeddingModel = options.Embeddings?.EmbeddingModel?.Trim() ?? string.Empty;

        return new AdminAiRuntimeDto(
            ActiveProvider: activeProvider,
            DefaultModel: options.DefaultModel,
            Region: gateway.Region,
            EnforceEuResidency: options.EnforceEuResidency,
            AllowRequestModelOverride: options.AllowRequestModelOverride,
            IsLocalInference: options.IsLocalInference,
            TimeoutSeconds: options.Timeout,
            DefaultMonthlySpendCapUsd: options.DefaultMonthlySpendCapUsd,
            EmbeddingProvider: embeddingProvider,
            EmbeddingModel: embeddingModel,
            Providers: providers,
            Models: models.Values.ToArray());
    }
}
