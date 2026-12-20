using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.Content.Contracts;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Domain.Constants;

namespace LangLab.Api.Endpoints;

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

public static class LanguageEndpoints
{
    public const string LanguagesRoute = "/api/languages";

    public const string OptionsRoute = LanguagesRoute + "/options";

    public static IEndpointRouteBuilder MapLanguageEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(LanguagesRoute, async (ILanguageRegistryReader reader, CancellationToken ct) =>
        {
            var languages = await reader.GetActiveLanguagesAsync(ct);
            return Results.Ok(languages);
        })
        .WithName("GetActiveLanguages")
        .WithTags(ApiTags.Languages)
        .Produces<IReadOnlyList<LanguageProfileDto>>(StatusCodes.Status200OK);

        app.MapGet(OptionsRoute, async (ILanguageRegistryReader reader, IPublishedProgramReader programs, CancellationToken ct) =>
            TypedResults.Ok(new LearningOptionsDto(
                await reader.GetActiveLanguagesAsync(ct),
                await programs.GetPublishedProgramsAsync(ct),
                ProficiencyLevels.Cefr,
                DefaultLocales.CefrScale,
                AiLearningDefaults.Level,
                AiLearningDefaults.TutorModes,
                AiLearningDefaults.WritingTypes,
                AiLearningDefaults.ExerciseTypes,
                AiLimits.ExerciseMinCount,
                AiLimits.ExerciseMaxCount,
                AiLearningDefaults.ExerciseCount,
                OnboardingConstants.SuggestedGoals,
                OnboardingConstants.SuggestedInterests,
                OnboardingConstants.AllowedDailyGoalPoints,
                IdentityLimits.DefaultDailyGoalPoints,
                [DefaultLocales.Ukrainian, DefaultLocales.English])))
            .WithName("GetLearningOptions")
            .WithTags(ApiTags.Languages)
            .AllowAnonymous();

        return app;
    }
}
