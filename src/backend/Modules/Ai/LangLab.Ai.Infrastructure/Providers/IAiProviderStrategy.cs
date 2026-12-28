using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Infrastructure.Options;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace LangLab.Ai.Infrastructure.Providers;

public sealed record AiProviderDiscoveryResult(
    AdminAiProviderStatusDto Status,
    IReadOnlyList<AdminAiModelOptionDto> Models);

public interface IAiProviderStrategy
{
    string ProviderName { get; }
    int DisplayOrder { get; }
    bool IsLocal { get; }
    string? ManagementMode { get; }

    AiProviderOptions GetOptions(AiGatewayOptions gatewayOptions);

    void ValidateConnection(AiProviderOptions provider, ValidateOptionsResultBuilder errors);

    OpenAIClient CreateOpenAiClient(AiGatewayOptions gatewayOptions, AiProviderOptions provider, bool chat);

    void ConfigureChatOptions(ChatOptions chatOptions, int maxOutputTokens);

    Task<AiProviderDiscoveryResult> DiscoverAsync(
        AiGatewayOptions gatewayOptions,
        bool isActive,
        CancellationToken cancellationToken = default);
}

public interface IAiProviderStrategyResolver
{
    IReadOnlyList<IAiProviderStrategy> All { get; }

    IAiProviderStrategy? TryResolve(string? providerName);

    IAiProviderStrategy ResolveRequired(string providerName);
}

public interface IOllamaModelManager
{
    Task<Outcome<AdminAiModelActionResultDto>> PullModelAsync(
        PullOllamaModelRequest request,
        CancellationToken cancellationToken = default);

    Task<Outcome<AdminAiModelActionResultDto>> DeleteModelAsync(
        string model,
        CancellationToken cancellationToken = default);
}

public interface IAzureAiModelManager
{
    Task<Outcome<AdminAiModelActionResultDto>> CreateDeploymentAsync(
        CreateAzureDeploymentRequest request,
        CancellationToken cancellationToken = default);
}
