using static LangLab.Identity.Application.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.SystemOps;

public sealed class ListFeatureFlagsCommandHandler(
    ISystemOpsRepository repository,
    SystemDefaults systemDefaults)
{
    public async Task<IReadOnlyList<FeatureFlagDto>> HandleAsync(CancellationToken ct = default)
    {
        await systemDefaults.EnsureDefaultOperationalSeedsAsync(ct);
        var flags = await repository.ListFeatureFlagsAsync(ct);
        return flags.Select(ToFlagDto).ToList();
    }
}
