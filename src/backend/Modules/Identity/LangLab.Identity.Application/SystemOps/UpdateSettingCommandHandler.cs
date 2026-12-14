using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using static LangLab.Identity.Application.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.SystemOps;

public sealed class UpdateSettingCommandHandler(
    ISystemOpsRepository repository,
    IClock clock)
{
    public async Task<Outcome<SystemSettingDto>> HandleAsync(
        string key,
        UpdateSystemSettingRequest request,
        Guid actorId,
        string traceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return (DomainFailure)ValidationFailure.ForField("key", "Setting key is required.");
        }

        if (IsLegacySetting(key))
            return (DomainFailure)ValidationFailure.ForField("key", "This setting is managed by deployment configuration.");
        var now = clock.UtcNow;
        var existing = await repository.FindSettingAsync(key.Trim(), ct);
        if (existing is null)
        {
            var created = SystemSetting.Create(key.Trim(), request.Category ?? "General", request.Value ?? string.Empty, request.IsSecret ?? false, now, actorId);
            await repository.AddSettingAsync(created, ct);
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(actorId, null, AuditAction.SystemSettingChanged, null, SerializeAuditValue(created.Key, created.IsSecret ? MaskedSecretValue : created.TypedValue, created.Version), traceId, now),
                ct);
            await repository.SaveChangesAsync(ct);
            return ToDto(created);
        }

        if (existing.Version != request.ExpectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                "SETTING_VERSION_CONFLICT",
                $"Setting '{existing.Key}' was modified by another admin (expected v{request.ExpectedVersion}, actual v{existing.Version}). Reload and retry.");
        }

        var oldSafe = existing.IsSecret ? MaskedSecretValue : existing.TypedValue;
        var oldVersion = existing.Version;
        existing.UpdateValue(request.Value ?? string.Empty, actorId, now);
        var newSafe = existing.IsSecret ? MaskedSecretValue : existing.TypedValue;

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                null,
                AuditAction.SystemSettingChanged,
                SerializeAuditValue(existing.Key, oldSafe, oldVersion),
                SerializeAuditValue(existing.Key, newSafe, existing.Version),
                traceId,
                now),
            ct);
        await repository.SaveChangesAsync(ct);
        return ToDto(existing);
    }

    private static string SerializeAuditValue(string key, string value, int version) =>
        JsonSerializer.Serialize(new { key, value, version });
}
