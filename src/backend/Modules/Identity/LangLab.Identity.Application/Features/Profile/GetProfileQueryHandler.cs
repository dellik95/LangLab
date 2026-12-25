using LangLab.Content.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Entities;
using static LangLab.Identity.Application.Features.Profile.ProfileMapping;

namespace LangLab.Identity.Application.Features.Profile;

public sealed class GetProfileQueryHandler(IProfileRepository repository, ILanguageRegistryReader languageRegistry)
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

        var matches = MatchingProfiles(user, targetLang);
        if (matches.Length > 1)
            return (DomainFailure)new ConflictFailure(IdentityErrorCodes.ProfileVersionConflict,
                "Multiple profiles for one language require review.");
        var langProfile = matches.SingleOrDefault();

        if (langProfile is null)
        {
            var language = await languageRegistry.FindActiveByCodeAsync(targetLang, cancellationToken);
            if (language is not { IsEnabled: true })
                return (DomainFailure)ValidationFailure.ForField("targetLanguage", "Target language is not available.");

            // Return onboarding defaults without implicitly enrolling the learner on GET.
            langProfile = UserLanguageProfile.Create(user.Id, LanguageCode.FromTrusted(language.Code), language.LevelScale);
        }

        return MapDto(user, user.Profile, langProfile);
    }
}
