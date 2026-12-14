using static LangLab.Identity.Application.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.SystemOps;

public sealed class ListFeatureFlagsCommandHandler(
    ISystemOpsRepository repository)
{
    public async Task<IReadOnlyList<FeatureFlagDto>> HandleAsync(CancellationToken ct = default)
    {
        var flags = await repository.ListFeatureFlagsAsync(ct);
        return flags.Where(f => IsSupportedFlag(f.Key)).Select(ToFlagDto).ToList();
    }
}
