
namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class ListExternalLoginsQueryHandler(IExternalLoginRepository repository)
{
    public async Task<IReadOnlyList<ExternalLoginDto>> HandleAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await repository.ListExternalLoginsAsync(userId, ct);
        return list.Select(x => new ExternalLoginDto(x.Id, x.Issuer, x.Email, x.LinkedAtUtc)).ToList();
    }
}
