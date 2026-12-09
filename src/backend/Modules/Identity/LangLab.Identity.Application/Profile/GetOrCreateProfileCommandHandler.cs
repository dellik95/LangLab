using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Entities;
using static LangLab.Identity.Application.Profile.ProfileMapping;

namespace LangLab.Identity.Application.Profile;

public sealed class GetOrCreateProfileCommandHandler(IProfileRepository repository)
{
    public async Task<Outcome<UserProfileDto>> HandleAsync(
        Guid userId,
        string? requestedTargetLanguage,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithProfilesAsync(userId, cancellationToken);
        if (user?.Profile is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "Profile not found.");
        }

        var targetLang = string.IsNullOrWhiteSpace(requestedTargetLanguage)
            ? user.Profile.ActiveTargetLanguage
            : requestedTargetLanguage.Trim().ToLowerInvariant();

        var langProfile = user.LanguageProfiles.FirstOrDefault(lp =>
            string.Equals(lp.TargetLanguage.Value, targetLang, StringComparison.OrdinalIgnoreCase));

        if (langProfile is null)
        {
            langProfile = UserLanguageProfile.Create(user.Id, LanguageCode.FromTrusted(targetLang), DefaultLocales.CefrScale);
            await repository.AddLanguageProfileAsync(langProfile, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        return MapDto(user, user.Profile, langProfile);
    }
}
