using static LangLab.Identity.Application.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.SystemOps;

public sealed class ListSettingsCommandHandler(
    ISystemOpsRepository repository,
    SystemDefaults systemDefaults)
{
    public async Task<IReadOnlyList<SystemSettingDto>> HandleAsync(CancellationToken ct = default)
    {
        await systemDefaults.EnsureDefaultOperationalSeedsAsync(ct);
        var items = await repository.ListSettingsAsync(ct);
        return items.Select(ToDto).ToList();
    }
}
