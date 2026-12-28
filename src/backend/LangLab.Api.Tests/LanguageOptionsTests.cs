using System.Net.Http.Json;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Contracts;
using LangLab.Identity.Domain.Constants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class LanguageOptionsTests
{
    [Fact]
    public async Task PublicOptionsUseTheActiveRegistryAndTheProfileValidationRules()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IPublishedProgramReader>(new Registry());
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<ILanguageRegistryReader>(new Registry());
        await using var app = builder.Build();
        new LanguageEndpoints().MapEndpoint(app);
        await app.StartAsync();
        using var client = app.GetTestClient();

        var options = await client.GetFromJsonAsync<LearningOptionsDto>(LanguageEndpoints.OptionsRoute);
        Assert.NotNull(options);
        Assert.Equal("de", Assert.Single(options.Languages).Code);
        Assert.Equal("Travel", Assert.Single(options.Programs));
        Assert.Equal(ProficiencyLevels.Cefr, options.Levels);
        Assert.Contains(options.DefaultAiLevel, options.Levels);
        Assert.Equal(AiLearningDefaults.TutorMode, options.TutorModes[0]);
        Assert.Equal(AiLearningDefaults.WritingType, options.WritingTypes[0]);
        Assert.Equal(AiLearningDefaults.ExerciseType, options.ExerciseTypes[0]);
        Assert.InRange(options.DefaultExerciseCount, options.ExerciseMinCount, options.ExerciseMaxCount);
        Assert.Equal(OnboardingConstants.SuggestedGoals, options.Goals);
        Assert.Equal(OnboardingConstants.SuggestedInterests, options.Interests);
        Assert.Equal(OnboardingConstants.AllowedDailyGoalPoints, options.DailyGoalPoints);
        Assert.Contains(options.DefaultDailyGoalPoints, options.DailyGoalPoints);
        Assert.Contains(DefaultLocales.Ukrainian, options.InstructionLocales);
        var original = await client.GetFromJsonAsync<LanguageProfileDto[]>(LanguageEndpoints.LanguagesRoute);
        Assert.Equal("de", Assert.Single(original!).Code);
    }

    private sealed class Registry : ILanguageRegistryReader, IPublishedProgramReader
    {
        public Task<string[]> GetPublishedProgramsAsync(CancellationToken cancellationToken, string? locale = null)
            => Task.FromResult<string[]>(["Travel"]);

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<LanguageProfileDto>>([
                new("de", "de-DE", "Deutsch", new Dictionary<string, string>(), true,
                    DefaultLocales.CefrScale, "ltr", "#123456", ["ß"], "", "de-DE", "de")
            ]);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
