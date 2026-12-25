using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed class RevokeSessionCommandHandler(
    ISessionRepository repository,
    IClock clock)
{
    public async Task<CommandOutcome> HandleAsync(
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
}
