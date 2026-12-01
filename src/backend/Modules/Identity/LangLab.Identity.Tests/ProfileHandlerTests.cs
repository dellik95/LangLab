using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Profile;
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

        var handler = new ProfileHandler(new ProfileRepository(db), new SpanishOnlyRegistry(), new FixedClock(FixedNow));

        // Partial step 1 save
        var step1 = Assert.IsType<UserProfileDto>((await handler.PatchAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 1, Goals: ["travel"], OnboardingStep: OnboardingStep.Goals))).Value);
        Assert.Equal(2, step1.Version);
        Assert.Equal(OnboardingStep.Goals, step1.ActiveLanguageProfile.OnboardingStep);
        Assert.Null(step1.ActiveLanguageProfile.CompletedAtUtc);

        // Stale version returns 409 Conflict
        var stale = Assert.IsType<DomainFailure>((await handler.PatchAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 1, DailyMinutes: 15))).Value);
        Assert.Equal(IdentityErrorCodes.ProfileVersionConflict, Assert.IsType<ConflictFailure>(stale.Value).Code);

        // Invalid dailyMinutes & CEFR level return 400 validation errors
        var invalid = Assert.IsType<DomainFailure>((await handler.PatchAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 2, DailyMinutes: 99, LevelCode: "Z9"))).Value);
        var vf = Assert.IsType<ValidationFailure>(invalid.Value);
        Assert.Contains("dailyMinutes", vf.FieldErrors.Keys);
        Assert.Contains(FieldNames.LevelCode, vf.FieldErrors.Keys);

        // Complete onboarding sets CompletedAtUtc
        var completed = Assert.IsType<UserProfileDto>((await handler.PatchAsync(
            user.Id,
            new PatchUserProfileRequest(ExpectedVersion: 2, LevelCode: "A2", DailyMinutes: 20, CompleteOnboarding: true))).Value);
        Assert.Equal(FixedNow, completed.ActiveLanguageProfile.CompletedAtUtc);
        Assert.Equal(OnboardingStep.Completed, completed.ActiveLanguageProfile.OnboardingStep);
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
}
