using LangLab.Ai.Application.Common.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class CreateAzureDeploymentCommandHandler(IAiModelManager modelManager)
{
    public Task<Outcome<AdminAiModelActionResultDto>> HandleAsync(
        CreateAzureDeploymentRequest request,
        CancellationToken cancellationToken = default) =>
        modelManager.CreateAzureDeploymentAsync(request, cancellationToken);
}
