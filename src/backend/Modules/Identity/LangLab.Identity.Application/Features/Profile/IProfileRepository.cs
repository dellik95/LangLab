using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Profile;

public interface IProfileRepository
{
    Task<User?> FindUserWithProfilesAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddLanguageProfileAsync(UserLanguageProfile languageProfile, CancellationToken cancellationToken = default);
    Task<bool> TrySaveProfileAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
