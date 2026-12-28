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
