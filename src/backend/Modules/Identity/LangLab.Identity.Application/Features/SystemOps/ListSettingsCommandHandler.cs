using static LangLab.Identity.Application.Features.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.Features.SystemOps;

public sealed class ListSettingsCommandHandler(
    EditableSettingsOptions settings,
    ISystemOpsRepository repository)
{
    public async Task<IReadOnlyList<SystemSettingDto>> HandleAsync(CancellationToken ct = default)
    {
        var items = await repository.ListSettingsAsync(ct);
        return items.Where(s => settings.Contains(s.Key)).Select(ToDto).ToList();
    }
}
