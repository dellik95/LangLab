using System.Data.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Infrastructure.Health;

public sealed class TranslationDependencyHealthProbe(
    ITranslationOperations? operations = null) : IModuleDependencyHealthProbe
{
    public async Task<IReadOnlyList<ModuleDependencyHealth>> ProbeAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (operations is null)
        {
            return [];
        }

        try
        {
            var providers = await operations.GetProviderStatusesAsync(ct);
            return providers.Select(TranslationStatus).ToArray();
        }
        catch (Exception ex) when (ex is DbException or TimeoutException or InvalidOperationException)
        {
            return [new("Translation", HealthStatusValues.Unavailable, 0, "Provider status unavailable")];
        }
    }

    private static ModuleDependencyHealth TranslationStatus(TranslationProviderStatus provider)
    {
        var state = provider switch
        {
            { Enabled: false } => HealthStatusValues.Disabled,
            { Configured: false } => HealthStatusValues.Unconfigured,
            { LastStatus: null or TranslationAttemptStatus.Pending } => HealthStatusValues.Configured,
            { LastStatus: TranslationAttemptStatus.Success } => HealthStatusValues.Healthy,
            _ => HealthStatusValues.Degraded
        };
        return new($"Translation · {provider.Name}", state, 0, state);
    }
}
