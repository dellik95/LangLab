using LangLab.Ai.Application.Features.Admin;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiModelManager
{
    Task<Outcome<AdminAiModelActionResultDto>> PullOllamaModelAsync(
        PullOllamaModelRequest request,
        CancellationToken cancellationToken = default);

    Task<Outcome<AdminAiModelActionResultDto>> DeleteOllamaModelAsync(
        string model,
        CancellationToken cancellationToken = default);

    Task<Outcome<AdminAiModelActionResultDto>> CreateAzureDeploymentAsync(
        CreateAzureDeploymentRequest request,
        CancellationToken cancellationToken = default);

    Task<Outcome<AdminAiRuntimeDto>> SetDefaultModelAsync(
        SetDefaultAiModelRequest request,
        CancellationToken cancellationToken = default);
}
