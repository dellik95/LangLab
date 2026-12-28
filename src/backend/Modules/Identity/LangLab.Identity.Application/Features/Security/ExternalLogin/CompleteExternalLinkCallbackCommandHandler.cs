using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class CompleteExternalLinkCallbackCommandHandler(
    IExternalLoginRepository repository,
    IClock clock)
{
    public async Task<Outcome<ExternalLoginDto>> HandleAsync(
        string provider,
        Guid actingUserId,
        OidcCallbackRequest request,
        string traceId,
        CancellationToken ct = default)
    {
        var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
        var now = clock.UtcNow;
        var storedState = await repository.FindOidcStateAsync(request.State?.Trim() ?? string.Empty, ct);
        if (storedState is null
            || !storedState.IsValidAt(now)
            || !string.Equals(storedState.Provider, normalized, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(storedState.Nonce, request.Nonce?.Trim(), StringComparison.Ordinal)
            || (storedState.InitiatingUserId.HasValue && storedState.InitiatingUserId.Value != actingUserId))
        {
            return (DomainFailure)ValidationFailure.ForField("state", "OIDC state or nonce validation failed. No account was linked.");
        }

        if (!ExternalLoginValidator.HasClaims(request.Subject, request.Email))
        {
            return (DomainFailure)ValidationFailure.ForField("subject", "OIDC subject and email claims are required.");
        }

        var existingBinding = await repository.FindExternalLoginByIssuerSubjectAsync(normalized, request.Subject.Trim(), ct);
        if (existingBinding is not null)
        {
            return (DomainFailure)new ConflictFailure("EXTERNAL_LOGIN_DUPLICATE", "This external account is already linked to a user.");
        }

        storedState.Consume(now);
        var link = ExternalLogin.Create(actingUserId, normalized, request.Subject, request.Email, now);
        await repository.AddExternalLoginAsync(link, ct);
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actingUserId, actingUserId, AuditAction.ExternalLoginLinked, null, $"{{\"provider\":\"{normalized}\",\"email\":\"{link.Email}\"}}", traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);

        return new ExternalLoginDto(link.Id, link.Issuer, link.Email, link.LinkedAtUtc);
    }
}
