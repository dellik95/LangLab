using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.AdminUsers;

public sealed class RevokeUserSessionsCommandHandler(
    IAdminUserRepository repository,
    IClock clock)
{
    public async Task<Outcome<int>> HandleAsync(
        Guid targetUserId,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithRolesAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        var nowUtc = clock.UtcNow;
        var count = await repository.RevokeAllActiveSessionsAsync(user.Id, nowUtc, cancellationToken);
        user.BumpCredentialsVersion();

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                user.Id,
                AuditAction.UserSessionsRevoked,
                oldValueJson: null,
                newValueJson: JsonSerializer.Serialize(new { revokedSessions = count }),
                traceId,
                nowUtc),
            cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return count;
    }
}
