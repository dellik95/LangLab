using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class GetRuntimeConfigQueryHandler(
    IAiRuntimeCatalog catalog)
{
    public async Task<AdminAiRuntimeDto> HandleAsync(CancellationToken cancellationToken = default)
    {
        var runtime = await catalog.GetRuntimeAsync(cancellationToken);
        return OrderModels(runtime);
    }

    internal static AdminAiRuntimeDto OrderModels(AdminAiRuntimeDto runtime)
    {
        var ordered = runtime.Models
            .OrderByDescending(m => string.Equals(m.Provider, runtime.ActiveProvider, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(m => string.Equals(m.ModelKind, AiModelKinds.Chat, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(m => m.IsConfiguredDefault)
            .ThenByDescending(m => m.IsConfiguredEmbedding)
            .ThenByDescending(m => m.IsInstalledLocally)
            .ThenBy(m => m.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Model, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return runtime with { Models = ordered };
    }
}
