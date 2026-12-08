using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Profile;

public interface IProfileRepository
{
    Task<User?> FindUserWithProfilesAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddLanguageProfileAsync(UserLanguageProfile languageProfile, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class ProfileHandler(
    IProfileRepository repository,
    ILanguageRegistryReader languageRegistry,
    IClock clock)
{
    public async Task<Outcome<UserProfileDto>> GetAsync(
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

    public async Task<Outcome<UserProfileDto>> PatchAsync(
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
                "Profile was updated in another session. Reload and retry.");
        }

        var effectiveTargetLanguage = request.ActiveTargetLanguage is not null
            ? request.ActiveTargetLanguage.Trim().ToLowerInvariant()
            : user.Profile.ActiveTargetLanguage;

        var activeLanguageMeta = await languageRegistry.FindActiveByCodeAsync(effectiveTargetLanguage, cancellationToken);
        var validation = ProfileUpdateValidator.Validate(request, effectiveTargetLanguage, activeLanguageMeta?.IsEnabled == true);
        if (validation is not null)
            return (DomainFailure)validation;

        var normalizedUiLocale = request.UiLocale?.Trim().ToLowerInvariant();
        var normalizedNative = request.NativeLanguage?.Trim().ToLowerInvariant();

        user.Profile.Update(
            request.DisplayName,
            normalizedUiLocale,
            normalizedNative,
            request.Timezone,
            request.Theme,
            request.ActiveTargetLanguage is not null ? effectiveTargetLanguage : null);

        var langProfile = user.LanguageProfiles.FirstOrDefault(lp =>
            string.Equals(lp.TargetLanguage.Value, effectiveTargetLanguage, StringComparison.OrdinalIgnoreCase));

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
            request.DailyMinutes,
            request.OnboardingStep,
            goalsJson,
            interestsJson,
            request.CompleteOnboarding,
            clock.UtcNow);

        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(user, user.Profile, langProfile);
    }

    private static UserProfileDto MapDto(User user, UserProfile profile, UserLanguageProfile langProfile)
    {
        var goals = JsonSerializer.Deserialize<List<string>>(langProfile.GoalsJson) ?? [];
        var interests = JsonSerializer.Deserialize<List<string>>(langProfile.InterestsJson) ?? [];

        return new UserProfileDto(
            user.Id,
            user.Email,
            profile.DisplayName,
            profile.UiLocale,
            profile.NativeLanguage,
            profile.Timezone,
            profile.Theme,
            profile.ActiveTargetLanguage,
            profile.Version,
            new UserLanguageProfileDto(
                langProfile.TargetLanguage.Value,
                langProfile.LevelScale,
                langProfile.LevelCode,
                langProfile.DailyMinutes,
                langProfile.OnboardingStep,
                langProfile.CompletedAtUtc,
                goals,
                interests,
                langProfile.Version));
    }
}
