using LangLab.Content.Application.Vocabulary.LearningPaths;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Application.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.Content.Application.Speech;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Application.Cms;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Gamification;
using LangLab.Content.Application.Grammar;
using LangLab.Content.Application.Languages;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Placement;
using LangLab.Content.Application.Progress;
using LangLab.Content.Application.Leaderboards;
using LangLab.Content.Application.Offline;
using LangLab.Content.Application.Taxonomy;
using LangLab.Content.Application.Teams;
using LangLab.Content.Application.Vocabulary;
using LangLab.Content.Domain.Normalization;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Content.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddContentApplication(this IServiceCollection services)
    {
        services.AddScoped<SpeechSynthesisService>();
        services.AddSingleton<ITextNormalizer, SpanishTextNormalizer>();
        services.AddSingleton<LanguageNormalizerRegistry>();
        services.AddSingleton<ExerciseGradingService>();
        services.AddScoped<TargetLanguageValidator>();
        services.AddScoped<AdminCoursesHandler>();
        services.AddScoped<AdminModulesHandler>();
        services.AddScoped<AdminLessonsHandler>();
        services.AddScoped<AdminExercisesHandler>();
        services.AddScoped<PublicCatalogHandler>();
        services.AddScoped<LessonPlayerHandler>();
        services.AddScoped<StudentProgressHandler>();
        services.AddScoped<PracticeSessionHandler>();
        services.AddScoped<SmartMistakesHandler>();
        services.AddScoped<LearningPathHandler>();
        services.AddScoped<LexemeLookupHandler>();
        services.AddScoped<PersonalDictionaryHandler>();
        services.AddScoped<VocabularyReviewHandler>();
        services.AddScoped<LexemeCatalogHandler>();
        services.AddScoped<GrammarHandler>();
        services.AddScoped<GamificationHandler>();
        services.AddScoped<PlacementPersistenceHandler>();
        services.AddScoped<LessonCmsHandler>();
        services.AddScoped<MediaLibraryHandler>();
        services.AddScoped<ContentImportExportHandler>();
        services.AddScoped<ContentIssuesHandler>();
        services.AddScoped<CourseStudioHandler>();
        services.AddScoped<TaxonomyLocalizationHandler>();
        services.AddScoped<TeamsHandler>();
        services.AddScoped<LeaderboardsHandler>();
        services.AddScoped<OfflineSyncHandler>();
        return services;
    }
}
