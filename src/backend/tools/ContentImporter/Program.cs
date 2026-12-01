using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Infrastructure;
using LangLab.ContentImporter;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

const string ToolServiceName = "LangLab.ContentImporter";

var options = ParseArgs(args);
if (string.IsNullOrWhiteSpace(options.SourcePath))
{
    Console.Error.WriteLine("Usage: LangLab.ContentImporter --source <path> [--target-language es] [--dry-run] [--publish] [--connection <conn>]");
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
services.AddScoped<IContentImportRepository, EfContentImportRepository>();
services.AddScoped<ContentImportEngine>();
services.AddSingleton<IContentSourceAdapter, SpanishLessonsAdapter>();

await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();

var engine = scope.ServiceProvider.GetRequiredService<ContentImportEngine>();
var adapters = scope.ServiceProvider.GetServices<IContentSourceAdapter>();
var adapter = adapters.FirstOrDefault(a => string.Equals(a.AdapterName, options.Adapter, StringComparison.OrdinalIgnoreCase))
    ?? throw new InvalidOperationException($"Unknown adapter '{options.Adapter}'.");

var report = await engine.RunAsync(
    adapter,
    options.SourcePath,
    options.TargetLanguage,
    options.DryRun,
    options.Publish);

Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
return report.Errors.Count == 0 ? 0 : 2;

static CliOptions ParseArgs(string[] cliArgs)
{
    string? source = null;
    var targetLanguage = DefaultLocales.Spanish;
    var adapter = ImportConstants.SpanishLessonsAdapterName;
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

    return new CliOptions(source, targetLanguage, adapter, dryRun, publish, connection);
}

internal sealed record CliOptions(
    string? SourcePath,
    string TargetLanguage,
    string Adapter,
    bool DryRun,
    bool Publish,
    string? ConnectionString);
