using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using static LangLab.Identity.Application.Features.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.Features.SystemOps;

public sealed class UpdateSettingCommandHandler(
    EditableSettingsOptions settings,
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

        key = key.Trim();
        if (key.Length > SystemSetting.KeyMaxLength)
            return (DomainFailure)ValidationFailure.ForField("key", "Setting key is too long.");
        if (request.Category?.Trim().Length > SystemSetting.CategoryMaxLength)
            return (DomainFailure)ValidationFailure.ForField("category", "Setting category is too long.");
        if (request.Value?.Length > SystemSetting.TypedValueMaxLength)
            return (DomainFailure)ValidationFailure.ForField("value", "Setting value is too long.");

        if (!settings.Contains(key))
            return (DomainFailure)ValidationFailure.ForField("key", "This setting is managed by deployment configuration.");
        var now = clock.UtcNow;
        var existing = await repository.FindSettingAsync(key, ct);
        if (existing is null)
        {
            if (request.ExpectedVersion != 0)
                return (DomainFailure)new ConflictFailure("SETTING_VERSION_CONFLICT", "The setting no longer exists.");
            if (request.IsSecret == true && (string.IsNullOrWhiteSpace(request.Value) || request.Value == MaskedSecretValue))
                return (DomainFailure)ValidationFailure.ForField("value", "Enter a new secret value.");

            var created = SystemSetting.Create(key, request.Category ?? "General", request.Value ?? string.Empty, request.IsSecret ?? false, now, actorId);
            await repository.AddSettingAsync(created, ct);
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(actorId, null, AuditAction.SystemSettingChanged, null, SerializeAuditValue(created.Key, created.IsSecret ? MaskedSecretValue : created.TypedValue, created.Version), traceId, now),
                ct);
            if (!await repository.TrySaveChangesAsync(ct))
                return (DomainFailure)new ConflictFailure("SETTING_VERSION_CONFLICT", "Another admin created this setting.");
            return ToDto(created);
        }

        if (existing.Version != request.ExpectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                "SETTING_VERSION_CONFLICT",
                $"Setting '{existing.Key}' was modified by another admin (expected v{request.ExpectedVersion}, actual v{existing.Version}). Reload and retry.");
        }

        if (existing.IsSecret && (string.IsNullOrWhiteSpace(request.Value) || request.Value == MaskedSecretValue))
            return (DomainFailure)ValidationFailure.ForField("value", "Enter a new secret value.");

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
        if (!await repository.TrySaveChangesAsync(ct))
            return (DomainFailure)new ConflictFailure("SETTING_VERSION_CONFLICT", "Reload the setting before editing it.");
        return ToDto(existing);
    }

    private static string SerializeAuditValue(string key, string value, int version) =>
        JsonSerializer.Serialize(new { key, value, version });
}
