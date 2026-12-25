using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.Content.Contracts;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Content.Application.Features.Curriculum.Languages;

public sealed record LearningOptionsDto(
    IReadOnlyList<LanguageProfileDto> Languages,
    IReadOnlyList<string> Programs,
    IReadOnlyList<string> Levels,
    string LevelScale,
    string DefaultAiLevel,
    IReadOnlyList<string> TutorModes,
    IReadOnlyList<string> WritingTypes,
    IReadOnlyList<string> ExerciseTypes,
    int ExerciseMinCount,
    int ExerciseMaxCount,
    int DefaultExerciseCount,
    IReadOnlyList<string> Goals,
    IReadOnlyList<string> Interests,
    IReadOnlyList<int> DailyGoalPoints,
    int DefaultDailyGoalPoints,
    IReadOnlyList<string> InstructionLocales);

public sealed class LanguageEndpoints : IEndpoint
{
    public const string LanguagesRoute = "/api/languages";

    public const string OptionsRoute = LanguagesRoute + "/options";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapLanguageEndpoints(app);

    private static IEndpointRouteBuilder MapLanguageEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(LanguagesRoute, async (ILanguageRegistryReader reader, CancellationToken ct) =>
        {
            var languages = await reader.GetActiveLanguagesAsync(ct);
            return Results.Ok(languages);
        })
        .WithName("GetActiveLanguages")
        .WithTags(ApiTags.Languages)
        .Produces<IReadOnlyList<LanguageProfileDto>>(StatusCodes.Status200OK);

        app.MapGet(OptionsRoute, async (
            ILanguageRegistryReader reader,
            IPublishedProgramReader programs,
            HttpContext httpContext,
            CancellationToken ct) =>
            TypedResults.Ok(new LearningOptionsDto(
                await reader.GetActiveLanguagesAsync(ct),
                await programs.GetPublishedProgramsAsync(
                    ct,
                    httpContext.RequestServices.GetService<IUserSessionAccessor>()?.Current.UiLocale),
                ProficiencyLevels.Cefr,
                DefaultLocales.CefrScale,
                AiLearningOptionsContract.DefaultLevel,
                AiLearningOptionsContract.TutorModes,
                AiLearningOptionsContract.WritingTypes,
                AiLearningOptionsContract.ExerciseTypes,
                AiLearningOptionsContract.ExerciseMinCount,
                AiLearningOptionsContract.ExerciseMaxCount,
                AiLearningOptionsContract.DefaultExerciseCount,
                IdentityOnboardingDefaults.SuggestedGoals,
                IdentityOnboardingDefaults.SuggestedInterests,
                IdentityOnboardingDefaults.AllowedDailyGoalPoints,
                IdentityOnboardingDefaults.DefaultDailyGoalPoints,
                DefaultLocales.InstructionLocales)))
            .WithName("GetLearningOptions")
            .WithTags(ApiTags.Languages)
            .AllowAnonymous();

        return app;
    }
}

