using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Identity.Application.Features.Profile;

public sealed class UpdateUiLocaleCommandHandler(
    IProfileRepository repository,
    IUserSessionProfileReader? sessionProfileReader = null)
{
    public async Task<Outcome<UpdateUiLocaleResponse>> HandleAsync(
        Guid userId,
        UpdateUiLocaleRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalized = (request.UiLocale ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized is not (DefaultLocales.Ukrainian or DefaultLocales.English))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.UiLocale,
                "UI locale must be 'uk' or 'en'.");
        }

        var user = await repository.FindUserWithProfilesAsync(userId, cancellationToken);
        if (user?.Profile is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "Profile not found.");
        }

        var profile = user.Profile;
        if (!string.Equals(profile.UiLocale, normalized, StringComparison.OrdinalIgnoreCase))
        {
            profile.Update(
                displayName: null,
                uiLocale: normalized,
                nativeLanguage: null,
                timezone: null,
                theme: null,
                activeTargetLanguage: null);
            await repository.SaveChangesAsync(cancellationToken);
        }

        if (sessionProfileReader is not null) await sessionProfileReader.InvalidateCacheAsync(userId);
        return new UpdateUiLocaleResponse(profile.UiLocale, profile.Version);
    }
}
