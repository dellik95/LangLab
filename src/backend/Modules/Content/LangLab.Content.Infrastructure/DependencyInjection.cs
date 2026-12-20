using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Options;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Application.Cms;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Gamification;
using LangLab.Content.Application.Grammar;
using LangLab.Content.Application.Leaderboards;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Offline;
using LangLab.Content.Application.Placement;
using LangLab.Content.Application.Progress;
using LangLab.Content.Application.Speech;
using LangLab.Content.Application.Taxonomy;
using LangLab.Content.Application.Teams;
using LangLab.Content.Application.Vocabulary;
using LangLab.Content.Application.Vocabulary.LearningPaths;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Application.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Catalog;
using LangLab.Content.Infrastructure.Cms;
using LangLab.Content.Infrastructure.Exercises;
using LangLab.Content.Infrastructure.Ingestion;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Leaderboards;
using LangLab.Content.Infrastructure.Offline;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Repositories;
using LangLab.Content.Infrastructure.Retention;
using LangLab.Content.Infrastructure.Speech;
using LangLab.Content.Infrastructure.Taxonomy;
using LangLab.Content.Infrastructure.Teams;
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
        services.AddOptionsWithValidateOnStart<SpeechOptions, ValidateSpeechOptions>()
            .Bind(configuration.GetSection(SpeechOptions.SectionName))
            .Configure(options =>
            {
                options.BlobConnectionString = configuration.GetConnectionString("SpeechBlobs");
                options.StorageAccountName = configuration["Storage:AccountName"];
            });
        services.AddHttpClient(SpeechAudioProvider.HttpClientName, (sp, client) =>
            client.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<SpeechOptions>>().Value.TimeoutSeconds));
        services.AddSingleton<ISpeechAvailabilityCache, SpeechAvailabilityCache>();
        services.AddScoped<ISpeechAudioProvider, SpeechAudioProvider>();
        services.AddScoped<ISpeechCatalogReader, SpeechCatalogReader>();
        services.AddContentApplication();
        services.AddScoped<ILanguageRegistryReader, LanguageRegistryReader>();
        services.AddOptionsWithValidateOnStart<CatalogCacheOptions, ValidateRedisGenerationOptions<CatalogCacheOptions>>()
            .Bind(configuration.GetSection(CatalogCacheOptions.SectionName))
            .Configure(o => o.ConnectionString = configuration.GetConnectionString("Redis"));
        services.AddSingleton<CatalogCache>();
        services.AddScoped<IPrivatePracticeSessionLauncher, PrivatePracticeSessionLauncher>();
        services.AddSingleton<ISpeechBlobStore, AzureSpeechBlobStore>();
        services.AddScoped<ISpeechAudioCacheStore, EfSpeechAudioCacheStore>();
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
        services.AddScoped<ILearningPathRepository, LearningPathRepository>();
        services.AddScoped<IGrammarRepository, GrammarRepository>();
        services.AddScoped<IGamificationRepository, GamificationRepository>();
        services.AddScoped<IPlacementRepository, PlacementRepository>();
        services.AddScoped<ICmsRepository, CmsRepository>();
        services.AddScoped<ILessonEditor>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<IMediaLibrary>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<ICoursePackages>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<IContentIssues>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<IBlockTemplates>(sp => sp.GetRequiredService<ICmsRepository>());
        services.AddScoped<ITaxonomyRepository, EfTaxonomyRepository>();
        services.AddScoped<ITeamRepository, EfTeamRepository>();
        services.AddScoped<ILeaderboardRepository, EfLeaderboardRepository>();
        services.AddScoped<IOfflineSyncRepository, EfOfflineSyncRepository>();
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
