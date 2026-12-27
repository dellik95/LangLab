using LangLab.Ai.Application.Common.Abstractions;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class GetRuntimeConfigQueryHandler(
    IAiRuntimeCatalog catalog)
{
    public async Task<AdminAiRuntimeDto> HandleAsync(CancellationToken cancellationToken = default)
    {
        var runtime = await catalog.GetRuntimeAsync(cancellationToken);

        var ordered = runtime.Models
            .OrderByDescending(m => string.Equals(m.Provider, runtime.ActiveProvider, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(m => m.IsConfiguredDefault)
            .ThenByDescending(m => m.IsInstalledLocally)
            .ThenBy(m => m.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Model, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return runtime with { Models = ordered };
    }
}
