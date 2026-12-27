using LangLab.Ai.Application.Common.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class PullOllamaModelCommandHandler(IAiModelManager modelManager)
{
    public Task<Outcome<AdminAiModelActionResultDto>> HandleAsync(
        PullOllamaModelRequest request,
        CancellationToken cancellationToken = default) =>
        modelManager.PullOllamaModelAsync(request, cancellationToken);
}

public sealed class DeleteOllamaModelCommandHandler(IAiModelManager modelManager)
{
    public Task<Outcome<AdminAiModelActionResultDto>> HandleAsync(
        string model,
        CancellationToken cancellationToken = default) =>
        modelManager.DeleteOllamaModelAsync(model, cancellationToken);
}

public sealed class CreateAzureDeploymentCommandHandler(IAiModelManager modelManager)
{
    public Task<Outcome<AdminAiModelActionResultDto>> HandleAsync(
        CreateAzureDeploymentRequest request,
        CancellationToken cancellationToken = default) =>
        modelManager.CreateAzureDeploymentAsync(request, cancellationToken);
}

public sealed class SetDefaultAiModelCommandHandler(IAiModelManager modelManager)
{
    public async Task<Outcome<AdminAiRuntimeDto>> HandleAsync(
        SetDefaultAiModelRequest request,
        CancellationToken cancellationToken = default)
    {
        var outcome = await modelManager.SetDefaultModelAsync(request, cancellationToken);
        if (outcome.Value is AdminAiRuntimeDto runtime)
        {
            return GetRuntimeConfigQueryHandler.OrderModels(runtime);
        }

        return outcome;
    }
}
