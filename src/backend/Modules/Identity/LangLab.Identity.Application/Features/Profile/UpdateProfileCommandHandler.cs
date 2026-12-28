using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using static LangLab.Identity.Application.Features.Profile.ProfileMapping;

namespace LangLab.Identity.Application.Features.Profile;

public sealed class UpdateProfileCommandHandler(
    IProfileRepository repository,
    ILanguageRegistryReader languageRegistry,
    IClock clock,
    IUserSessionProfileReader? sessionProfileReader = null)
{
    private const string VersionConflictMessage = "Profile was updated in another session. Reload and retry.";

    public async Task<Outcome<UserProfileDto>> HandleAsync(
        Guid userId,
        PatchUserProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithProfilesAsync(userId, cancellationToken);
        if (user?.Profile is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "Profile not found.");
        }

        if (user.Profile.Version != request.ExpectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                IdentityErrorCodes.ProfileVersionConflict,
                VersionConflictMessage);
        }

        var effectiveTargetLanguage = request.ActiveTargetLanguage is not null
            ? request.ActiveTargetLanguage.Trim().ToLowerInvariant()
            : user.Profile.ActiveTargetLanguage;

        var activeLanguageMeta = await languageRegistry.FindActiveByCodeAsync(effectiveTargetLanguage, cancellationToken);
        var validation = ProfileUpdateValidator.Validate(request, effectiveTargetLanguage, activeLanguageMeta?.IsEnabled == true);
        if (validation is not null)
            return (DomainFailure)validation;

        var matches = MatchingProfiles(user, effectiveTargetLanguage);
        if (matches.Length > 1)
            return (DomainFailure)new ConflictFailure(IdentityErrorCodes.ProfileVersionConflict,
                "Multiple profiles for one language require review.");

        var normalizedUiLocale = request.UiLocale?.Trim().ToLowerInvariant();
        var normalizedNative = request.NativeLanguage?.Trim().ToLowerInvariant();

        user.Profile.Update(
            request.DisplayName,
            normalizedUiLocale,
            normalizedNative,
            request.Timezone,
            request.Theme,
            request.ActiveTargetLanguage is not null ? effectiveTargetLanguage : null);

        var langProfile = matches.SingleOrDefault();
        if (langProfile is null)
        {
            langProfile = UserLanguageProfile.Create(
                user.Id,
                LanguageCode.FromTrusted(effectiveTargetLanguage),
                activeLanguageMeta!.LevelScale);
            await repository.AddLanguageProfileAsync(langProfile, cancellationToken);
        }

        var goalsJson = request.Goals is not null ? JsonSerializer.Serialize(request.Goals) : null;
        var interestsJson = request.Interests is not null ? JsonSerializer.Serialize(request.Interests) : null;

        langProfile.ApplyUpdate(
            activeLanguageMeta!.LevelScale,
            request.LevelCode?.Trim().ToUpperInvariant(),
            request.DailyGoalPoints,
            request.OnboardingStep,
            goalsJson,
            interestsJson,
            request.CompleteOnboarding,
            clock.UtcNow);

        if (!await repository.TrySaveProfileAsync(cancellationToken))
            return (DomainFailure)new ConflictFailure(IdentityErrorCodes.ProfileVersionConflict, VersionConflictMessage);
        if (sessionProfileReader is not null) await sessionProfileReader.InvalidateCacheAsync(userId);

        return MapDto(user, user.Profile, langProfile);
    }
}
