using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Languages;

namespace LangLab.ContentImporter;

public sealed class ContentImportEngine(
    IContentImportRepository repository,
    TargetLanguageValidator languageValidator,
    TimeProvider timeProvider)
{
    public async Task<ImportSummaryReport> RunAsync(
        IContentSourceAdapter adapter,
        string sourcePath,
        string targetLanguage,
        bool dryRun,
        bool publishImported = false,
        string? levelFilter = null,
        CancellationToken cancellationToken = default)
    {
        ImportSummaryReport Invalid(string message) =>
            new(adapter.AdapterName, targetLanguage, dryRun, 0, 0, 0, 0, 0, 0, [], [message]);

        var language = await languageValidator.ValidateActiveLanguageAsync(targetLanguage, cancellationToken);
        if (language.Value is DomainFailure failure)
            return Invalid($"Target language '{targetLanguage}' is invalid or disabled: {failure}");

        try
        {
            var courses = await adapter.ReadAsync(sourcePath, targetLanguage, cancellationToken);
            var filtered = !string.IsNullOrWhiteSpace(levelFilter) &&
                !string.Equals(levelFilter.Trim(), "all", StringComparison.OrdinalIgnoreCase);
            if (filtered)
                courses = courses.Where(c => c.LevelCode.Equals(levelFilter!.Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(c => c with { ArchiveSourceKeys = [] }).ToArray();

            var planner = new ContentImportPlanner(repository, timeProvider.GetUtcNow(), publishImported);
            var plan = await planner.BuildAsync(courses, targetLanguage, cancellationToken);
            if (!dryRun)
                await repository.ExecuteAtomicallyAsync(plan.ApplyAsync, cancellationToken);

            return plan.Report(adapter.AdapterName, targetLanguage, dryRun);
        }
        catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or System.Text.Json.JsonException)
        {
            return Invalid(ex.Message);
        }
        catch (ImportConflictException)
        {
            return Invalid("The catalog changed during import. Retry with a fresh plan.");
        }
    }
}
