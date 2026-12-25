using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed class RevokeAllSessionsCommandHandler(
    ISessionRepository repository,
    IClock clock)
{
    public async Task<RevokeAllSessionsResponse> HandleAsync(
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
