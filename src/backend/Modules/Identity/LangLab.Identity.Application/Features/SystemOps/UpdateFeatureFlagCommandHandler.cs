using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using static LangLab.Identity.Application.Features.SystemOps.SystemDefaults;

namespace LangLab.Identity.Application.Features.SystemOps;

public sealed class UpdateFeatureFlagCommandHandler(
    ISystemOpsRepository repository,
    IClock clock)
{
    public async Task<Outcome<FeatureFlagDto>> HandleAsync(
        string key,
        UpdateFeatureFlagRequest request,
        Guid actorId,
        string traceId,
        CancellationToken ct = default)
    {
        if (request.Description?.Length > FeatureFlag.DescriptionMaxLength)
            return (DomainFailure)ValidationFailure.ForField("description", "Feature flag description is too long.");

        if (!IsSupportedFlag(key.Trim()))
            return (DomainFailure)ValidationFailure.ForField("key", "Unsupported feature flag.");
        var flag = await repository.FindFeatureFlagAsync(key.Trim(), ct);
        if (flag is null)
        {
            return (DomainFailure)new NotFoundFailure("FeatureFlag", key);
        }

        if (flag.Version != request.ExpectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                "FLAG_VERSION_CONFLICT",
                $"Feature flag '{flag.Key}' version mismatch (expected v{request.ExpectedVersion}, actual v{flag.Version}).");
        }

        var now = clock.UtcNow;
        var oldJson = JsonSerializer.Serialize(new { flag.Key, flag.Enabled, flag.Version });
        flag.Toggle(request.Enabled, request.Description, actorId, now);
        var newJson = JsonSerializer.Serialize(new { flag.Key, flag.Enabled, flag.Version });

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actorId, null, AuditAction.FeatureFlagChanged, oldJson, newJson, traceId, now),
            ct);
        if (!await repository.TrySaveChangesAsync(ct))
            return (DomainFailure)new ConflictFailure("FLAG_VERSION_CONFLICT", "Reload the feature flag before editing it.");
        return ToFlagDto(flag);
    }
}
