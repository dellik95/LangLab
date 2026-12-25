using LangLab.Content.Application.Features.Curriculum.Import;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsReader
{
    private async Task<IReadOnlyList<ImportedCourseInput>> ReadFromManifestAsync(
        string sourcePath,
        string manifestPath,
        string targetLanguage,
        CancellationToken cancellationToken)
    {
        var manifestJson = await File.ReadAllTextAsync(manifestPath, Encoding.UTF8, cancellationToken);
        var manifest = Parse<CoursesManifestDocument>(manifestPath, manifestJson);
        ValidateManifest(manifest, sourcePath);

        var courseDocsById = await LoadCourseDocumentsAsync(sourcePath, cancellationToken);
        var unitsDir = Path.Combine(sourcePath, UnitsDirectoryName);
        var normalizedLanguage = targetLanguage.Trim().ToLowerInvariant();
        var courses = new List<ImportedCourseInput>();

        foreach (var cDef in manifest.Courses ?? [])
        {
            var modules = new List<ImportedModuleInput>();
            var modPos = 1;
            foreach (var mDef in cDef.Modules ?? [])
            {
                var lessons = new List<ImportedLessonInput>();
                var lesPos = 1;
                foreach (var lDef in mDef.Lessons ?? [])
                {
                    var entry = new CatalogUnitEntry
                    {
                        Number = lDef.Number ?? lesPos,
                        Id = lDef.Id,
                        Title = lDef.Title,
                        Intro = lDef.Summary,
                        Place = lDef.Place,
                        HeroImage = lDef.HeroImage
                    };

                    var built = await BuildInteractiveLessonFromManifestAsync(lDef, entry, unitsDir, courseDocsById, cancellationToken);
                    lessons.Add(built with
                    {
                        SourceKey = string.IsNullOrWhiteSpace(lDef.SourceKey) ? built.SourceKey : lDef.SourceKey.Trim(),
                        Slug = string.IsNullOrWhiteSpace(lDef.Slug) ? built.Slug : lDef.Slug.Trim(),
                        Position = lesPos++,
                        IsDemoPreview = lDef.IsDemoPreview,
                        Localizations = MapManifestLocalizations(lDef.Localizations)
                    });
                }

                if (lessons.Count > 0)
                {
                    var modSourceKey = string.IsNullOrWhiteSpace(mDef.SourceKey)
                        ? $"{SourceName}:module:{mDef.Key}"
                        : mDef.SourceKey.Trim();
                    modules.Add(new ImportedModuleInput(
                        modSourceKey,
                        Truncate(NormalizeNfc(mDef.Title), ValidationLimits.TitleMaxLength),
                        Truncate(NormalizeNfc(mDef.Summary), ValidationLimits.SummaryMaxLength),
                        mDef.Position ?? modPos,
                        lessons,
                        MapManifestLocalizations(mDef.Localizations)));
                    modPos++;
                }
            }

            if (modules.Count > 0)
            {
                var courseSourceKey = string.IsNullOrWhiteSpace(cDef.SourceKey)
                    ? $"{SourceName}:course:{cDef.Slug}"
                    : cDef.SourceKey.Trim();
                courses.Add(new ImportedCourseInput(
                    courseSourceKey,
                    cDef.Slug.Trim(),
                    normalizedLanguage,
                    string.IsNullOrWhiteSpace(cDef.InstructionLocale) ? DefaultLocales.Ukrainian : cDef.InstructionLocale.Trim(),
                    string.IsNullOrWhiteSpace(cDef.LevelScale) ? DefaultLocales.CefrScale : cDef.LevelScale.Trim(),
                    cDef.LevelCode.Trim().ToUpperInvariant(),
                    Truncate(NormalizeNfc(cDef.Title), ValidationLimits.TitleMaxLength),
                    Truncate(NormalizeNfc(cDef.Summary), ValidationLimits.SummaryMaxLength),
                    modules,
                    cDef.CoverUrl,
                    string.IsNullOrWhiteSpace(cDef.Program) ? null : NormalizeNfc(cDef.Program),
                    MapManifestLocalizations(cDef.Localizations))
                {
                    ArchiveSourceKeys = cDef.ArchiveSourceKeys,
                    LibraryImageUrls = courses.Count == 0 && manifest.MediaLibraryImages is { Count: > 0 }
                        ? manifest.MediaLibraryImages.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                        : []
                });
            }
        }

        return courses;
    }

    private async Task<ImportedLessonInput> BuildInteractiveLessonFromManifestAsync(
        ManifestLessonEntry lDef,
        CatalogUnitEntry entry,
        string unitsDir,
        Dictionary<string, CourseUnitDocument> courseDocsById,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(lDef.CourseDocId) &&
            courseDocsById.TryGetValue(lDef.CourseDocId.Trim(), out var courseDoc))
        {
            return BuildFromCourseDocument(entry, courseDoc);
        }

        var path = ResolveRequiredFile(unitsDir, lDef.File, "courses.json $.courses[].modules[].lessons[].file");
        var unit = await ReadUnitAsync(path, unitsDir, cancellationToken);
        if (unit.Id != null && unit.Id != lDef.Id || unit.Number.HasValue && unit.Number != lDef.Number)
            throw new InvalidDataException($"{path} $.id or $.number does not match the manifest.");
        var overlays = await LoadLocalizedUnitOverlaysAsync(lDef.LocalizedFiles, entry, unitsDir, unit, cancellationToken);
        return BuildFromUnitDocument(entry, unit, overlays);
    }
}
