using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed class ListMySessionsQueryHandler(
    ISessionRepository repository,
    IClock clock)
{
    public async Task<IReadOnlyList<UserSessionDto>> HandleAsync(
        Guid userId,
        Guid? currentFamilyId,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var active = await repository.FindActiveSessionsByUserIdAsync(userId, cancellationToken);

        return active
            .Where(s => !s.IsRevoked && !s.IsExpired(nowUtc))
            .OrderByDescending(s => currentFamilyId.HasValue && s.FamilyId == currentFamilyId.Value)
            .ThenByDescending(s => s.LastActiveAtUtc)
            .Select(s => new UserSessionDto(
                s.Id,
                s.FamilyId,
                string.IsNullOrWhiteSpace(s.DeviceSummary) ? Domain.Entities.RefreshSession.SummarizeDevice(s.DeviceInfo) : s.DeviceSummary,
                s.MaskedIp,
                s.CreatedAtUtc,
                s.LastActiveAtUtc == default ? s.CreatedAtUtc : s.LastActiveAtUtc,
                s.ExpiresAtUtc,
                IsCurrent: currentFamilyId.HasValue && s.FamilyId == currentFamilyId.Value))
            .ToArray();
    }
}
