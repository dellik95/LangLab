using LangLab.Ai.Application.Common.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class DeleteOllamaModelCommandHandler(IAiModelManager modelManager)
{
    public Task<Outcome<AdminAiModelActionResultDto>> HandleAsync(
        string model,
        CancellationToken cancellationToken = default) =>
        modelManager.DeleteOllamaModelAsync(model, cancellationToken);
}
