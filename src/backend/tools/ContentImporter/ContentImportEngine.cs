using LangLab.Content.Application.Features.Curriculum.Import;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Curriculum.Languages;

namespace LangLab.ContentImporter;

public sealed class ContentImportEngine(
    IContentImportRepository repository,
    TargetLanguageValidator languageValidator,
    TimeProvider timeProvider)
{
    public async Task<ImportSummaryReport> RunAsync(
        IContentPackageReader reader,
        string sourcePath,
        string targetLanguage,
        bool dryRun,
        bool publishImported = false,
        string? levelFilter = null,
        CancellationToken cancellationToken = default)
    {
        ImportSummaryReport Invalid(string message) =>
            new(reader.SourceName, targetLanguage, dryRun, 0, 0, 0, 0, 0, 0, [], [message]);

        var language = await languageValidator.ValidateActiveLanguageAsync(targetLanguage, cancellationToken);
        if (language.Value is DomainFailure failure)
            return Invalid($"Target language '{targetLanguage}' is invalid or disabled: {failure}");

        try
        {
            var courses = await reader.ReadAsync(sourcePath, targetLanguage, cancellationToken);
            var filtered = !string.IsNullOrWhiteSpace(levelFilter) &&
                !string.Equals(levelFilter.Trim(), "all", StringComparison.OrdinalIgnoreCase);
            if (filtered)
                courses = courses.Where(c => c.LevelCode.Equals(levelFilter!.Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(c => c with { ArchiveSourceKeys = [] }).ToArray();

            var now = timeProvider.GetUtcNow();
            var images = new PackageImages();
            courses = await images.BindAsync(repository, courses, sourcePath, targetLanguage, now, cancellationToken);
            var plan = await new ContentImportPlanner(repository, now, publishImported)
                .BuildAsync(courses, targetLanguage, cancellationToken);
            images.Additions.RemoveAll(asset => !plan.ImageIds.Contains(asset.Id) && !images.LibraryImageIds.Contains(asset.Id));
            LessonEnrichmentReport? enrichment = null;
            async Task StageAssets(CancellationToken ct)
            {
                enrichment = await repository.StageAssetsAsync(targetLanguage, plan.Lessons, images.Additions, dryRun, ct);
            }

            if (dryRun) await StageAssets(cancellationToken);
            else
            {
                plan.Add(StageAssets);
                await repository.ExecuteAtomicallyAsync(plan.ApplyAsync, cancellationToken);
            }
            return plan.Report(reader.SourceName, targetLanguage, dryRun) with
            {
                Enrichment = enrichment, CreatedImages = images.Additions.Count
            };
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
