namespace LangLab.Identity.Contracts;

public sealed record UserSessionProfileSnapshot(
    string UiLocale,
    string ActiveTargetLanguage,
    string Timezone);

/// <summary>
/// Fast, cached reader of a user's core session preferences (UI locale, active target language, timezone)
/// consumed by UserSessionMiddleware to hydrate <see cref="LangLab.BuildingBlocks.Application.Abstractions.IUserSessionAccessor"/>.
/// </summary>
public interface IUserSessionProfileReader
{
    Task<UserSessionProfileSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken = default);
    Task InvalidateCacheAsync(Guid userId);
}
