using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Profile;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class ProfileHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PatchProfile_SavesPartialOnboarding_RejectsInvalidValues_AndEnforcesVersionConflict()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"profile-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var user = User.Register(Email.FromTrusted("onboard@langlab.eu"), "h", "Olena", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        user.ConfirmEmail(FixedNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var handler = new UpdateProfileCommandHandler(new ProfileRepository(db), new SpanishOnlyRegistry(), new FixedClock(FixedNow));

        var invalidZone = await handler.HandleAsync(user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 1, Timezone: "Invalid/Zone"));
        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(invalidZone.Value).Value);
        Assert.Empty(user.LanguageProfiles);

        // Partial step 1 save
        var step1 = Assert.IsType<UserProfileDto>((await handler.HandleAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 1, Goals: ["travel"], OnboardingStep: OnboardingStep.Goals))).Value);
        Assert.Equal(2, step1.Version);
        Assert.Equal(OnboardingStep.Goals, step1.ActiveLanguageProfile.OnboardingStep);
        Assert.Null(step1.ActiveLanguageProfile.CompletedAtUtc);

        // Stale version returns 409 Conflict
        var stale = Assert.IsType<DomainFailure>((await handler.HandleAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 1, DailyGoalPoints: 50))).Value);
        Assert.Equal(IdentityErrorCodes.ProfileVersionConflict, Assert.IsType<ConflictFailure>(stale.Value).Code);

        // Invalid dailyGoalPoints & CEFR level return 400 validation errors
        var invalid = Assert.IsType<DomainFailure>((await handler.HandleAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 2, DailyGoalPoints: 99, LevelCode: "Z9"))).Value);
        var vf = Assert.IsType<ValidationFailure>(invalid.Value);
        Assert.Contains("dailyGoalPoints", vf.FieldErrors.Keys);
        Assert.Contains(FieldNames.LevelCode, vf.FieldErrors.Keys);

        // Complete onboarding sets CompletedAtUtc
        var completed = Assert.IsType<UserProfileDto>((await handler.HandleAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 2, LevelCode: "A2", DailyGoalPoints: 100, CompleteOnboarding: true))).Value);
        Assert.Equal(FixedNow, completed.ActiveLanguageProfile.CompletedAtUtc);
        Assert.Equal(OnboardingStep.Completed, completed.ActiveLanguageProfile.OnboardingStep);
    }

    [Fact]
    public async Task PatchProfile_KeepsLanguageProfilesIsolatedPerTargetLanguage()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"profile-multilang-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var user = User.Register(Email.FromTrusted("polyglot@langlab.eu"), "h", "Polyglot", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        user.ConfirmEmail(FixedNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var repo = new ProfileRepository(db);
        var updateProfileCommand = new UpdateProfileCommandHandler(repo, new MultiLanguageRegistry(), new FixedClock(FixedNow));
        var getProfileQuery = new GetProfileQueryHandler(repo, new MultiLanguageRegistry());
        Assert.IsType<DomainFailure>((await getProfileQuery.HandleAsync(user.Id, "unknown!")).Value);
        Assert.IsType<UserProfileDto>((await getProfileQuery.HandleAsync(user.Id, " ES ")).Value);
        Assert.Empty(await db.Set<UserLanguageProfile>().AsNoTracking().ToListAsync());

        var esUpdated = Assert.IsType<UserProfileDto>((await updateProfileCommand.HandleAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 1, ActiveTargetLanguage: "es", LevelCode: "B1", DailyGoalPoints: 100))).Value);

        var enUpdated = Assert.IsType<UserProfileDto>((await updateProfileCommand.HandleAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: esUpdated.Version, ActiveTargetLanguage: "en", LevelCode: "A1", DailyGoalPoints: 30))).Value);

        Assert.Equal("en", enUpdated.ActiveTargetLanguage);
        Assert.Equal("A1", enUpdated.ActiveLanguageProfile.LevelCode);
        Assert.Equal(30, enUpdated.ActiveLanguageProfile.DailyGoalPoints);

        var esReloaded = Assert.IsType<UserProfileDto>((await getProfileQuery.HandleAsync(user.Id, "es")).Value);
        Assert.Equal("B1", esReloaded.ActiveLanguageProfile.LevelCode);
        Assert.Equal(100, esReloaded.ActiveLanguageProfile.DailyGoalPoints);

        // Simulate legacy duplicates which predate the uniqueness constraint.
        db.UserLanguageProfiles.Add(UserLanguageProfile.Create(user.Id, LanguageCode.FromTrusted("es"), DefaultLocales.CefrScale));
        await db.SaveChangesAsync();
        var ambiguous = await getProfileQuery.HandleAsync(user.Id, " ES ");
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(ambiguous.Value).Value);
        var rejected = await updateProfileCommand.HandleAsync(user.Id,
            new PatchUserProfileRequest(ExpectedVersion: enUpdated.Version, ActiveTargetLanguage: "es", DailyGoalPoints: 30));
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(rejected.Value).Value);
        Assert.Equal("en", user.Profile!.ActiveTargetLanguage);
        Assert.False(db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task UpdateUiLocale_PersistsLocale_InvalidatesSessionCache_AndRejectsUnsupportedLocale()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"profile-locale-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var user = User.Register(
            Email.FromTrusted("locale-sync@langlab.app"),
            "hash",
            "Locale User",
            DefaultLocales.Ukrainian,
            DefaultLocales.Spanish);
        user.ConfirmEmail(FixedNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var repo = new ProfileRepository(db);
        var cacheSpy = new RecordingSessionProfileReader();
        var handler = new UpdateUiLocaleCommandHandler(repo, cacheSpy);

        var okOutcome = await handler.HandleAsync(user.Id, new UpdateUiLocaleRequest("en"));
        var ok = Assert.IsType<UpdateUiLocaleResponse>(okOutcome.Value);
        Assert.Equal("en", ok.UiLocale);
        Assert.Contains(user.Id, cacheSpy.InvalidatedUserIds);

        var reloaded = await repo.FindUserWithProfilesAsync(user.Id);
        Assert.Equal("en", reloaded!.Profile!.UiLocale);

        var badOutcome = await handler.HandleAsync(user.Id, new UpdateUiLocaleRequest("fr"));
        Assert.IsType<DomainFailure>(badOutcome.Value);
    }

    private sealed class RecordingSessionProfileReader : IUserSessionProfileReader
    {
        public List<Guid> InvalidatedUserIds { get; } = [];
        public Task<UserSessionProfileSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserSessionProfileSnapshot?>(null);
        public Task InvalidateCacheAsync(Guid userId)
        {
            InvalidatedUserIds.Add(userId);
            return Task.CompletedTask;
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class SpanishOnlyRegistry : ILanguageRegistryReader
    {
        private static readonly LanguageProfileDto Spanish = new(
            "es", "es-ES", "Español",
            new Dictionary<string, string> { ["uk"] = "Іспанська", ["en"] = "Spanish" },
            true, "CEFR", "ltr", "#F5A623", ["ñ"], "es-ES-ElviraNeural", "es-ES", "es-default");

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LanguageProfileDto>>([Spanish]);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult<LanguageProfileDto?>(string.Equals(code, "es", StringComparison.OrdinalIgnoreCase) ? Spanish : null);
    }

    private sealed class MultiLanguageRegistry : ILanguageRegistryReader
    {
        private static readonly LanguageProfileDto[] All =
        [
            new("es", "es-ES", "Español", new Dictionary<string, string> { ["uk"] = "Іспанська" }, true, "CEFR", "ltr", "#F5A623", ["ñ"], "es-ES-ElviraNeural", "es-ES", "es-default"),
            new("en", "en-GB", "English", new Dictionary<string, string> { ["uk"] = "Англійська" }, true, "CEFR", "ltr", "#2563EB", [], "en-GB-SoniaNeural", "en-GB", "en-default")
        ];

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LanguageProfileDto>>(All);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)));
    }
}
