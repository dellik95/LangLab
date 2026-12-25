using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class FindOidcStateQueryHandler(IExternalLoginRepository repository)
{
    public Task<OidcAuthState?> HandleAsync(string state, CancellationToken ct = default) =>
        repository.FindOidcStateAsync(state, ct);
}
