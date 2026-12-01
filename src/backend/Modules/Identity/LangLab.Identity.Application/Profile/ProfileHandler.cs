using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Profile;

public sealed record UserLanguageProfileDto(
    string TargetLanguage,
    string LevelScale,
    string? LevelCode,
    int DailyMinutes,
    OnboardingStep OnboardingStep,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<string> Goals,
    IReadOnlyList<string> Interests,
    int Version);

public sealed record UserProfileDto(
    Guid UserId,
    string Email,
    string DisplayName,
    string UiLocale,
    string NativeLanguage,
    string Timezone,
    UiTheme Theme,
    string ActiveTargetLanguage,
    int Version,
    UserLanguageProfileDto ActiveLanguageProfile);

public sealed record PatchUserProfileRequest(
    int ExpectedVersion,
    string? DisplayName = null,
    string? UiLocale = null,
    string? NativeLanguage = null,
    string? Timezone = null,
    UiTheme? Theme = null,
    string? ActiveTargetLanguage = null,
    string? LevelCode = null,
    int? DailyMinutes = null,
    OnboardingStep? OnboardingStep = null,
    IReadOnlyList<string>? Goals = null,
    IReadOnlyList<string>? Interests = null,
    bool CompleteOnboarding = false);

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

        var fieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (request.DisplayName is not null &&
            (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > ValidationLimits.DisplayNameMaxLength))
        {
            fieldErrors[FieldNames.DisplayName] = [$"Display name must be between 1 and {ValidationLimits.DisplayNameMaxLength} characters."];
        }

        if (request.UiLocale is not null &&
            !string.Equals(request.UiLocale, DefaultLocales.Ukrainian, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(request.UiLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase))
        {
            fieldErrors[FieldNames.UiLocale] = ["UI locale must be 'uk' or 'en'."];
        }

        if (request.DailyMinutes.HasValue && !OnboardingConstants.AllowedDailyMinutes.Contains(request.DailyMinutes.Value))
        {
            fieldErrors["dailyMinutes"] = [$"Daily minutes must be one of: {string.Join(", ", OnboardingConstants.AllowedDailyMinutes)}."];
        }

        if (request.LevelCode is not null &&
            !OnboardingConstants.AllowedCefrLevels.Contains(request.LevelCode.Trim().ToUpperInvariant()))
        {
            fieldErrors[FieldNames.LevelCode] = [$"Level code must be one of: {string.Join(", ", OnboardingConstants.AllowedCefrLevels)}."];
        }

        var effectiveTargetLanguage = request.ActiveTargetLanguage is not null
            ? request.ActiveTargetLanguage.Trim().ToLowerInvariant()
            : user.Profile.ActiveTargetLanguage;

        var activeLanguageMeta = await languageRegistry.FindActiveByCodeAsync(effectiveTargetLanguage, cancellationToken);
        if (activeLanguageMeta is null || !activeLanguageMeta.IsEnabled)
        {
            fieldErrors[FieldNames.TargetLanguage] = [$"Target language '{effectiveTargetLanguage}' is not available."];
        }

        if (fieldErrors.Count > 0)
        {
            return (DomainFailure)ValidationFailure.FromFields(fieldErrors);
        }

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
