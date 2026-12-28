using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Options;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Application.Features.Curriculum.Catalog;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Application.Features.Learning.Gamification;
using LangLab.Content.Application.Features.Curriculum.Grammar;
using LangLab.Content.Application.Features.Learning.Mistakes;
using LangLab.Content.Application.Features.Learning.Offline;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Application.Features.Curriculum.Taxonomy;
using LangLab.Content.Application.Features.Learning.Vocabulary;
using LangLab.Content.Application.Features.Learning.Vocabulary.Decks;
using LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;
using LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Catalog;
using LangLab.Content.Infrastructure.Cms;
using LangLab.Content.Infrastructure.Exercises;
using LangLab.Content.Infrastructure.Ingestion;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Offline;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Repositories;
using LangLab.Content.Infrastructure.Retention;
using LangLab.Content.Infrastructure.Speech;
using LangLab.Content.Infrastructure.Taxonomy;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Content.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddContentModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<LangLab.Content.Contracts.IContentAnalyticsReader, LangLab.Content.Infrastructure.Persistence.ContentAnalyticsReader>();
        services.AddScoped<IPublicDemoReader, CatalogOperations>();
        services.AddScoped<ICatalogStatistics, CatalogOperations>();
        services.AddScoped<ILessonIndexSource, CatalogOperations>();
        services.AddOptionsWithValidateOnStart<MediaOptions, ValidateMediaOptions>()
            .Bind(configuration.GetSection(MediaOptions.SectionName));
        services.AddScoped<ISpeechSourceCatalogReader, SpeechCatalogReader>();
        services.AddContentApplication();
        services.AddScoped<ILanguageRegistryReader, LanguageRegistryReader>();
        services.AddOptionsWithValidateOnStart<CatalogCacheOptions, ValidateRedisGenerationOptions<CatalogCacheOptions>>()
            .Bind(configuration.GetSection(CatalogCacheOptions.SectionName))
            .Configure(o => o.ConnectionString = configuration.GetConnectionString("Redis"));
        services.AddSingleton<CatalogCache>();
        services.AddScoped<IPrivatePracticeSessionLauncher, PrivatePracticeSessionLauncher>();
        services.AddScoped<IPublishedLessonCatalogReader, PublishedLessonCatalogReader>();
        services.AddScoped<IAdminContentRepository, AdminContentRepository>();
        services.AddScoped<IPublicCatalogRepository, PublicCatalogRepository>();
        services.AddScoped<IPublishedProgramReader, PublicCatalogRepository>();
        services.AddScoped<ILessonPlayerRepository, PublicCatalogRepository>();
        services.AddScoped<IStudentProgressRepository, StudentProgressRepository>();
        services.AddScoped<IExerciseRepository, ExerciseRepository>();
        services.AddScoped<IMistakeRepository, MistakeRepository>();
        services.AddScoped<IVocabularyReviewRepository, VocabularyReviewRepository>();
        services.AddScoped<ILexemeLookupRepository, LexemeLookupRepository>();
        services.AddScoped<ILexemeCatalogRepository, LexemeCatalogRepository>();
        services.AddScoped<IPersonalDictionaryRepository, PersonalDictionaryRepository>();
        services.AddScoped<IVocabularyDeckRepository, VocabularyDeckRepository>();
        services.AddScoped<ILearningPathRepository, LearningPathRepository>();
        services.AddScoped<IGrammarRepository, GrammarRepository>();
        services.AddScoped<IGamificationRepository, GamificationRepository>();
        services.AddScoped<ICmsRepository, CmsRepository>();
        services.AddScoped<ILessonEditor>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<IMediaLibrary>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<ICoursePackages>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<IContentIssues>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<IBlockTemplates>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<ITaxonomyRepository, TaxonomyRepository>();
        services.AddScoped<ILearningMetricsReader, LearningMetricsReader>();
        services.AddScoped<IOfflineSyncRepository, OfflineSyncRepository>();
        services.AddSingleton<IMediaStorageService, LocalMediaStorageService>();
        services.AddSingleton<ISourceDocumentExtractor, PptxDocumentExtractor>();
        services.AddSingleton<ISourceDocumentExtractor, DocxDocumentExtractor>();
        services.AddSingleton<ISourceDocumentExtractor, PdfDocumentExtractor>();
        services.AddSingleton<ISourceDocumentExtractor, PlainTextDocumentExtractor>();
        services.AddSingleton<ISourceDocumentExtractorRegistry, SourceDocumentExtractorRegistry>();
        services.AddScoped<IDataRetentionHandler, ContentDataRetentionHandler>();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<ContentDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
