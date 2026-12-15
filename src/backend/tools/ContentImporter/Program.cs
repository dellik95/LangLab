using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.ContentImporter;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

const string ToolServiceName = "LangLab.ContentImporter";
const string SqlAccessTokenEnvVar = "LANGLAB_SQL_ACCESS_TOKEN";

var options = ParseArgs(args);
if (string.IsNullOrWhiteSpace(options.SourcePath))
{
    Console.Error.WriteLine("Usage: LangLab.ContentImporter --source <path> [--target-language es] [--level A1|A2|B1|all] [--dry-run] [--publish] [--connection <conn>]");
    return 1;
}

var configData = new Dictionary<string, string?>();
if (!string.IsNullOrWhiteSpace(options.ConnectionString))
{
    configData[$"ConnectionStrings:{DatabaseConfiguration.DefaultConnectionName}"] = options.ConnectionString;
}

var configuration = new ConfigurationBuilder()
    .AddEnvironmentVariables()
    .AddInMemoryCollection(configData)
    .Build();

var services = new ServiceCollection();
services.AddLogging();
services.AddBuildingBlocksInfrastructure(ToolServiceName);
services.AddContentModule(configuration);

var sqlAccessToken = Environment.GetEnvironmentVariable(SqlAccessTokenEnvVar);
if (!string.IsNullOrWhiteSpace(sqlAccessToken))
{
    var connectionString = configuration.GetConnectionString(DatabaseConfiguration.DefaultConnectionName)
        ?? DatabaseConfiguration.DesignTimeConnectionString;
    var tokenInterceptor = new SqlAccessTokenInterceptor(sqlAccessToken.Trim());

    for (var i = services.Count - 1; i >= 0; i--)
    {
        if (services[i].ServiceType == typeof(DbContextOptions<ContentDbContext>) ||
            services[i].ServiceType == typeof(DbContextOptions))
        {
            services.RemoveAt(i);
        }
    }

    services.AddDbContext<ContentDbContext>((sp, dbOptions) =>
    {
        dbOptions.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name));
        dbOptions.AddInterceptors(
            tokenInterceptor,
            sp.GetRequiredService<AuditingSaveChangesInterceptor>(),
            sp.GetRequiredService<SoftDeleteSaveChangesInterceptor>(),
            sp.GetRequiredService<DomainEventsAndOutboxInterceptor>(),
            sp.GetRequiredService<SlowQueryDbCommandInterceptor>());
    });
}

services.AddScoped<IContentImportRepository, EfContentImportRepository>();
services.AddScoped<ContentImportEngine>();
services.AddScoped<LessonAssetsEnricher>();
services.AddSingleton<IContentSourceAdapter, SpanishLessonsAdapter>();

await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();

var engine = scope.ServiceProvider.GetRequiredService<ContentImportEngine>();
var adapters = scope.ServiceProvider.GetServices<IContentSourceAdapter>();
var adapter = adapters.FirstOrDefault(a => string.Equals(a.AdapterName, options.Adapter, StringComparison.OrdinalIgnoreCase))
    ?? throw new InvalidOperationException($"Unknown adapter '{options.Adapter}'.");

var normalizedLevel = string.IsNullOrWhiteSpace(options.Level) ||
                      string.Equals(options.Level.Trim(), "all", StringComparison.OrdinalIgnoreCase)
    ? null
    : options.Level.Trim().ToUpperInvariant();

var report = await engine.RunAsync(
    adapter,
    options.SourcePath,
    options.TargetLanguage,
    options.DryRun,
    options.Publish,
    normalizedLevel);

LessonEnrichmentReport? enrichment = null;
if (!options.DryRun && report.Errors.Count == 0)
{
    var enricher = scope.ServiceProvider.GetRequiredService<LessonAssetsEnricher>();
    enrichment = await enricher.EnrichAsync(options.TargetLanguage, normalizedLevel);
}

Console.WriteLine(JsonSerializer.Serialize(
    new { import = report, enrichment },
    new JsonSerializerOptions { WriteIndented = true }));

return report.Errors.Count == 0 ? 0 : 2;

static CliOptions ParseArgs(string[] cliArgs)
{
    string? source = null;
    var targetLanguage = DefaultLocales.Spanish;
    var adapter = ImportConstants.SpanishLessonsAdapterName;
    string? level = null;
    var dryRun = false;
    var publish = false;
    string? connection = null;

    for (var i = 0; i < cliArgs.Length; i++)
    {
        switch (cliArgs[i])
        {
            case "--source" when i + 1 < cliArgs.Length:
                source = cliArgs[++i];
                break;
            case "--target-language" when i + 1 < cliArgs.Length:
                targetLanguage = cliArgs[++i];
                break;
            case "--adapter" when i + 1 < cliArgs.Length:
                adapter = cliArgs[++i];
                break;
            case "--level" when i + 1 < cliArgs.Length:
                level = cliArgs[++i];
                break;
            case "--connection" when i + 1 < cliArgs.Length:
                connection = cliArgs[++i];
                break;
            case "--dry-run":
                dryRun = true;
                break;
            case "--publish":
                publish = true;
                break;
        }
    }

    return new CliOptions(source, targetLanguage, adapter, level, dryRun, publish, connection);
}

internal sealed record CliOptions(
    string? SourcePath,
    string TargetLanguage,
    string Adapter,
    string? Level,
    bool DryRun,
    bool Publish,
    string? ConnectionString);
