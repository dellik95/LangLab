using System.Text;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Languages;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.ContentImporter;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class ContentImportEngineTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"langlab-import-test-{Guid.NewGuid():N}");

    private static readonly LanguageProfileDto SpanishProfile = new(
        SpanishLanguageSeed.Code,
        SpanishLanguageSeed.DefaultVariant,
        SpanishLanguageSeed.NativeName,
        new Dictionary<string, string> { [DefaultLocales.Ukrainian] = "Іспанська", [DefaultLocales.English] = "Spanish" },
        true,
        SpanishLanguageSeed.LevelScale,
        "ltr",
        SpanishLanguageSeed.AccentColor,
        ["ñ", "á", "é", "í", "ó", "ú", "ü", "¿", "¡"],
        SpanishLanguageSeed.TtsVoice,
        SpanishLanguageSeed.SttLocale,
        SpanishLanguageSeed.NormalizationProfile);

    [Fact]
    public async Task RunAsync_DryRunMatchesActual_IsIdempotent_AndPreservesManualEdits()
    {
        WriteSampleDataset("Soy de España.");

        var repo = new InMemoryImportRepository();
        var engine = new ContentImportEngine(
            repo,
            new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])),
            TimeProvider.System);
        var adapter = new SpanishLessonsAdapter();

        // 1. Dry-run predicts exact counts without persisting
        var dryReport = await engine.RunAsync(adapter, _tempDir, DefaultLocales.Spanish, dryRun: true);
        Assert.True(dryReport.DryRun);
        Assert.Empty(dryReport.Errors);
        Assert.Equal(1, dryReport.CreatedCourses);
        Assert.Equal(1, dryReport.CreatedModules);
        Assert.Equal(1, dryReport.CreatedLessons);
        Assert.Empty(repo.Courses);

        // 2. Actual run persists identical counts and preserves Spanish diacritics (NFC)
        var actualReport = await engine.RunAsync(adapter, _tempDir, DefaultLocales.Spanish, dryRun: false);
        Assert.False(actualReport.DryRun);
        Assert.Equal(dryReport.CreatedCourses, actualReport.CreatedCourses);
        Assert.Equal(dryReport.CreatedModules, actualReport.CreatedModules);
        Assert.Equal(dryReport.CreatedLessons, actualReport.CreatedLessons);
        Assert.Single(repo.Lessons);
        Assert.Contains("España", repo.Lessons[0].ExamplesText);
        Assert.Contains("¿Cómo estás?", repo.Lessons[0].ExamplesText);
        Assert.True(repo.Lessons[0].ExamplesText.IsNormalized(NormalizationForm.FormC));

        // 3. Re-run is 100% idempotent (0 created, 0 updated, 1 skipped)
        var rerunReport = await engine.RunAsync(adapter, _tempDir, DefaultLocales.Spanish, dryRun: false);
        Assert.Equal(0, rerunReport.CreatedCourses);
        Assert.Equal(0, rerunReport.CreatedModules);
        Assert.Equal(0, rerunReport.CreatedLessons);
        Assert.Equal(0, rerunReport.UpdatedLessons);
        Assert.Equal(1, rerunReport.SkippedLessons);

        // 4. Source update updates SourceManaged lesson cleanly
        WriteSampleDataset("¡Hola! Soy de España y estudio español.");
        var updateReport = await engine.RunAsync(adapter, _tempDir, DefaultLocales.Spanish, dryRun: false);
        Assert.Equal(1, updateReport.UpdatedLessons);
        Assert.Contains("estudio español", repo.Lessons[0].ExamplesText);

        // 5. Manual admin edit sets SourceManaged=false -> next import records conflict and NEVER overwrites!
        var lesson = repo.Lessons[0];
        lesson.Update(
            "Відредаговано вручну",
            lesson.Summary,
            "Власна теорія адміна",
            lesson.ExamplesText,
            lesson.Position,
            PublicationStatus.Published,
            lesson.Version,
            markManuallyEdited: true);
        repo.ImportMaps.Single(m => m.TargetId == lesson.Id).MarkManuallyEdited();

        WriteSampleDataset("Інший текст із джерела");
        var conflictReport = await engine.RunAsync(adapter, _tempDir, DefaultLocales.Spanish, dryRun: false);
        Assert.Equal(1, conflictReport.ConflictCount);
        Assert.Equal(0, conflictReport.UpdatedLessons);
        Assert.Equal("Відредаговано вручну", repo.Lessons[0].Title);
        Assert.Equal("Власна теорія адміна", repo.Lessons[0].TheoryText);
    }

    [Fact]
    public async Task RunAsync_CanonicalSpanishSeedDataset_ImportsCompleteA1A2B1CurriculumIdempotently()
    {
        var seedPath = FindCanonicalSpanishSeedDir();
        Assert.True(Directory.Exists(seedPath), $"Expected canonical Spanish seed directory at '{seedPath}'.");

        var repo = new InMemoryImportRepository();
        var engine = new ContentImportEngine(
            repo,
            new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])),
            TimeProvider.System);
        var adapter = new SpanishLessonsAdapter();

        var report = await engine.RunAsync(adapter, seedPath, DefaultLocales.Spanish, dryRun: false, publishImported: true);

        Assert.Empty(report.Errors);
        Assert.Equal(3, report.CreatedCourses);
        Assert.Equal(25, report.CreatedModules);
        Assert.Equal(90, report.CreatedLessons);

        var a1 = Assert.Single(repo.Courses, c => c.Slug == ImportConstants.DefaultStarterCourseSlug);
        Assert.Equal("A1", a1.LevelCode);
        Assert.Equal(PublicationStatus.Published, a1.Status);
        var a1Modules = repo.Modules.Where(m => m.CourseId == a1.Id).ToList();
        Assert.Equal(9, a1Modules.Count);
        var a1Lessons = repo.Lessons.Where(l => a1Modules.Any(m => m.Id == l.ModuleId)).ToList();
        Assert.Equal(36, a1Lessons.Count);
        Assert.Contains(a1Lessons, l => l.IsDemoPreview);

        // Verify complete bilingual (uk + en) A1 localization across metadata and handbook ContentJson
        Assert.True(repo.LocalizedTexts.ContainsKey(("Course", a1.Id, "title", "en")));
        Assert.True(repo.LocalizedTexts.ContainsKey(("Course", a1.Id, "summary", "en")));
        Assert.True(repo.LocalizedTexts.ContainsKey(("Course", a1.Id, "program", "en")));
        Assert.All(a1Modules, m =>
        {
            Assert.True(repo.LocalizedTexts.ContainsKey(("Module", m.Id, "title", "en")), $"Missing en title for module '{m.Title}'");
            Assert.True(repo.LocalizedTexts.ContainsKey(("Module", m.Id, "summary", "en")), $"Missing en summary for module '{m.Title}'");
        });
        Assert.All(a1Lessons, l =>
        {
            Assert.True(repo.LocalizedTexts.ContainsKey(("Lesson", l.Id, "title", "en")), $"Missing en title for lesson '{l.Slug}'");
            Assert.True(repo.LocalizedTexts.ContainsKey(("Lesson", l.Id, "summary", "en")), $"Missing en summary for lesson '{l.Slug}'");
            Assert.Contains("\"localizations\":{\"en\":", l.ContentJson);
            Assert.Contains("\"hint\":", l.ContentJson);
            Assert.Contains("\"explanation\":", l.ContentJson);
        });

        var demoLesson = Assert.Single(a1Lessons, l => l.IsDemoPreview);
        Assert.Contains("\"letters\":", demoLesson.ContentJson);

        var a2 = Assert.Single(repo.Courses, c => c.Slug == ImportConstants.DefaultEverydayCourseSlug);
        Assert.Equal("A2", a2.LevelCode);
        var a2Modules = repo.Modules.Where(m => m.CourseId == a2.Id).ToList();
        Assert.Equal(8, a2Modules.Count);
        var a2Lessons = repo.Lessons.Where(l => a2Modules.Any(m => m.Id == l.ModuleId)).ToList();
        Assert.Equal(30, a2Lessons.Count);

        var b1 = Assert.Single(repo.Courses, c => c.Slug == "spanish-fluency-b1");
        Assert.Equal("B1", b1.LevelCode);
        var b1Modules = repo.Modules.Where(m => m.CourseId == b1.Id).ToList();
        Assert.Equal(8, b1Modules.Count);
        var b1Lessons = repo.Lessons.Where(l => b1Modules.Any(m => m.Id == l.ModuleId)).ToList();
        Assert.Equal(24, b1Lessons.Count);

        Assert.All(repo.Lessons, l => Assert.Contains("\"heroImageUrl\":", l.ContentJson));
        Assert.All(repo.Lessons, l => Assert.Contains("\"media\":", l.ContentJson));

        // Second run must be 100% idempotent
        var rerun = await engine.RunAsync(adapter, seedPath, DefaultLocales.Spanish, dryRun: false, publishImported: true);
        Assert.Empty(rerun.Errors);
        Assert.Equal(0, rerun.CreatedCourses);
        Assert.Equal(0, rerun.CreatedModules);
        Assert.Equal(0, rerun.CreatedLessons);
        Assert.Equal(0, rerun.UpdatedLessons);
        Assert.Equal(90, rerun.SkippedLessons);
    }

    private static string FindCanonicalSpanishSeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "backend", "tools", "ContentImporter", "SeedData", "spanish");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "SeedData", "spanish");
    }

    private void WriteSampleDataset(string spanishExample)
    {
        Directory.CreateDirectory(Path.Combine(_tempDir, "units"));
        var catalogJson = """
        [
          {
            "number": 2,
            "id": "unit-2",
            "title": "Звідки ти? Країни й національності",
            "intro": "Представся на першому занятті.",
            "place": "Madrid, España"
          }
        ]
        """;
        var unitJson = $$"""
        {
          "number": 2,
          "place": "Madrid, España",
          "title": "Звідки ти? Країни й національності",
          "intro": "Представся на першому занятті.",
          "blocks": [
            {
              "title": "Країна та походження",
              "notes": ["Використовуйте дієслово ser + de."],
              "examples": [
                ["{{spanishExample}}", "Я з Іспанії.", "сой де еспа́ня"],
                ["¿Cómo estás?", "Як справи?", "ко́мо еста́с"]
              ]
            }
          ]
        }
        """;

        File.WriteAllText(Path.Combine(_tempDir, "catalog.json"), catalogJson, Encoding.UTF8);
        File.WriteAllText(Path.Combine(_tempDir, "units", "unit-02.json"), unitJson, Encoding.UTF8);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeLanguageRegistry(IReadOnlyList<LanguageProfileDto> active) : ILanguageRegistryReader
    {
        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(active);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(active.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)));
    }

    private sealed class InMemoryImportRepository : IContentImportRepository
    {
        public List<Course> Courses { get; } = [];
        public List<CourseModule> Modules { get; } = [];
        public List<Lesson> Lessons { get; } = [];
        public List<ImportMap> ImportMaps { get; } = [];
        public Dictionary<(string EntityType, Guid EntityId, string Field, string Locale), string> LocalizedTexts { get; } = new();

        public Task<ImportMap?> FindImportMapAsync(string sourceKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(ImportMaps.SingleOrDefault(m => m.SourceKey == sourceKey));

        public Task<Course?> FindCourseBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.SingleOrDefault(c => c.Slug == slug));

        public Task<Course?> FindCourseByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.SingleOrDefault(c => c.Id == id));

        public Task<CourseModule?> FindModuleByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Modules.SingleOrDefault(m => m.Id == id));

        public Task<Lesson?> FindLessonByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Lessons.SingleOrDefault(l => l.Id == id));

        public Task AddCourseAsync(Course course, CancellationToken cancellationToken = default)
        {
            Courses.Add(course);
            return Task.CompletedTask;
        }

        public Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default)
        {
            Modules.Add(module);
            return Task.CompletedTask;
        }

        public Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default)
        {
            Lessons.Add(lesson);
            return Task.CompletedTask;
        }

        public Task AddImportMapAsync(ImportMap map, CancellationToken cancellationToken = default)
        {
            ImportMaps.Add(map);
            return Task.CompletedTask;
        }

        public Task UpsertLocalizedTextAsync(
            string entityType,
            Guid entityId,
            string field,
            string locale,
            string value,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken = default)
        {
            LocalizedTexts[(entityType, entityId, field.ToLowerInvariant(), locale.ToLowerInvariant())] = value.Trim();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CourseModule>> FindModulesByCourseIdAsync(Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CourseModule>>(Modules.Where(m => m.CourseId == courseId).ToList());

        public Task<IReadOnlyList<Lesson>> FindLessonsByCourseIdAsync(Guid courseId, CancellationToken cancellationToken = default)
        {
            var modIds = Modules.Where(m => m.CourseId == courseId).Select(m => m.Id).ToHashSet();
            return Task.FromResult<IReadOnlyList<Lesson>>(Lessons.Where(l => modIds.Contains(l.ModuleId)).ToList());
        }

        public Task<IReadOnlyDictionary<Guid, ImportMap>> FindImportMapsByTargetIdsAsync(
            IReadOnlyCollection<Guid> targetIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, ImportMap>>(
                ImportMaps.Where(m => targetIds.Contains(m.TargetId)).GroupBy(m => m.TargetId).ToDictionary(g => g.Key, g => g.First()));

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
