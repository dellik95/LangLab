using LangLab.Ai.Application.Common.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Admin;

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
