using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Identity.Application.Sessions;

public sealed record UserSessionDto(
    Guid SessionId,
    Guid FamilyId,
    string DeviceSummary,
    string? MaskedIp,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastActiveAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool IsCurrent);

public sealed record RevokeAllSessionsResponse(int RevokedCount);

public sealed class UserSessionsHandler(
    ISessionRepository repository,
    IClock clock)
{
    public async Task<IReadOnlyList<UserSessionDto>> ListMySessionsAsync(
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

    public async Task<CommandOutcome> RevokeSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdAsync(sessionId, cancellationToken);
        if (session is null || session.UserId != userId)
        {
            return (DomainFailure)new NotFoundFailure(ErrorCodes.NotFound, "Session not found.");
        }

        var nowUtc = clock.UtcNow;
        var family = await repository.FindSessionsByFamilyIdAsync(session.FamilyId, cancellationToken);
        foreach (var member in family)
        {
            member.Revoke(nowUtc);
        }

        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }

    public async Task<RevokeAllSessionsResponse> RevokeAllSessionsAsync(
        Guid userId,
        Guid? exceptFamilyId,
        bool revokeCurrentToo,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var active = await repository.FindActiveSessionsByUserIdAsync(userId, cancellationToken);
        var count = 0;

        foreach (var session in active)
        {
            if (!revokeCurrentToo && exceptFamilyId.HasValue && session.FamilyId == exceptFamilyId.Value)
            {
                continue;
            }

            session.Revoke(nowUtc);
            count++;
        }

        if (revokeCurrentToo)
        {
            var user = await repository.FindUserWithAuthDataByIdAsync(userId, cancellationToken);
            user?.BumpCredentialsVersion();
        }

        if (count > 0 || revokeCurrentToo)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return new RevokeAllSessionsResponse(count);
    }
}
