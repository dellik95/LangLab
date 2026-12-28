using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class UnlinkExternalLoginCommandHandler(
    IExternalLoginRepository repository,
    IClock clock)
{
    public async Task<Outcome<bool>> HandleAsync(
        Guid userId,
        Guid externalLoginId,
        string traceId,
        CancellationToken ct = default)
    {
        var link = await repository.FindExternalLoginByIdAsync(externalLoginId, ct);
        if (link is null || link.UserId != userId)
        {
            return (DomainFailure)new NotFoundFailure("ExternalLogin", externalLoginId.ToString());
        }

        repository.RemoveExternalLogin(link);
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(userId, userId, AuditAction.ExternalLoginUnlinked, $"{{\"provider\":\"{link.Issuer}\"}}", null, traceId, clock.UtcNow),
            ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }
}
