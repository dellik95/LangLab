using LangLab.Content.Application.Features.Curriculum.Import;
using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Curriculum.Languages;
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
        var adapter = new SpanishLessonsReader();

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

        var originalVersion = repo.Lessons[0].Version;
        var mapping = repo.ImportMaps.Single(m => m.TargetId == repo.Lessons[0].Id);
        var originalHash = mapping.SourceHash;
        mapping.RecordReimport("obsolete-fingerprint", DateTimeOffset.UtcNow);
        var refresh = await engine.RunAsync(adapter, _tempDir, DefaultLocales.Spanish, dryRun: false);
        Assert.Contains(refresh.Decisions, d => d.Action == ImportAction.RefreshLessonMetadata);
        Assert.Equal(0, refresh.UpdatedLessons);
        Assert.Equal(originalVersion, repo.Lessons[0].Version);
        Assert.Equal(originalHash, mapping.SourceHash);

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
    public async Task RunAsync_CanonicalSpanishSeedDataset_ImportsCompleteCurriculumAndMediaLibraryIdempotently()
    {
        var seedPath = FindCanonicalSpanishSeedDir();
        Assert.True(Directory.Exists(seedPath), $"Expected canonical Spanish seed directory at '{seedPath}'.");

        var repo = new InMemoryImportRepository();
        var engine = new ContentImportEngine(
            repo,
            new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])),
            TimeProvider.System);
        var adapter = new SpanishLessonsReader();

        var report = await engine.RunAsync(adapter, seedPath, DefaultLocales.Spanish, dryRun: false, publishImported: true);

        Assert.Empty(report.Errors);
        Assert.Equal(11, report.CreatedCourses);
        Assert.Equal(71, report.CreatedModules);
        Assert.Equal(226, report.CreatedLessons);
        Assert.True(report.CreatedImages >= 62, $"Expected at least 62 media library & course images, got {report.CreatedImages}.");

        var expectedCourses = new (string Slug, string Level, int Modules, int Lessons)[]
        {
            (ImportConstants.DefaultStarterCourseSlug, "A1", 13, 57),
            (ImportConstants.DefaultEverydayCourseSlug, "A2", 12, 37),
            ("spanish-travel-a1", "A1", 6, 18),
            ("spanish-gastronomy-a2", "A2", 6, 18),
            ("spanish-study-a2", "A2", 6, 17),
            ("spanish-work-b1", "B1", 6, 17),
            ("spanish-relocation-b1", "B1", 6, 17),
            ("spanish-smalltalk-a1", "A1", 4, 12),
            ("spanish-health-a2", "A2", 4, 11),
            ("spanish-shopping-a2", "A2", 4, 11),
            ("spanish-media-debates-b2", "B2", 4, 11)
        };

        foreach (var expected in expectedCourses)
        {
            var course = Assert.Single(repo.Courses, c => c.Slug == expected.Slug);
            Assert.Equal(expected.Level, course.LevelCode);
            Assert.Equal(PublicationStatus.Published, course.Status);
            var modules = repo.Modules.Where(m => m.CourseId == course.Id).ToList();
            Assert.Equal(expected.Modules, modules.Count);
            var lessons = repo.Lessons.Where(l => modules.Any(m => m.Id == l.ModuleId)).ToList();
            Assert.Equal(expected.Lessons, lessons.Count);

            Assert.True(repo.LocalizedTexts.ContainsKey(("Course", course.Id, "title", "en")));
            Assert.True(repo.LocalizedTexts.ContainsKey(("Course", course.Id, "summary", "en")));
            Assert.True(repo.LocalizedTexts.ContainsKey(("Course", course.Id, "program", "en")));
        }

        var a1 = Assert.Single(repo.Courses, c => c.Slug == ImportConstants.DefaultStarterCourseSlug);
        var a1Modules = repo.Modules.Where(m => m.CourseId == a1.Id).ToList();
        var a1Lessons = repo.Lessons.Where(l => a1Modules.Any(m => m.Id == l.ModuleId)).ToList();
        Assert.Contains(a1Lessons, l => l.IsDemoPreview);

        Assert.All(repo.Modules, m =>
        {
            Assert.True(repo.LocalizedTexts.ContainsKey(("Module", m.Id, "title", "en")), $"Missing en title for module '{m.Title}'");
            Assert.True(repo.LocalizedTexts.ContainsKey(("Module", m.Id, "summary", "en")), $"Missing en summary for module '{m.Title}'");
        });
        Assert.All(repo.Lessons, l =>
        {
            Assert.True(repo.LocalizedTexts.ContainsKey(("Lesson", l.Id, "title", "en")), $"Missing en title for lesson '{l.Slug}'");
            Assert.True(repo.LocalizedTexts.ContainsKey(("Lesson", l.Id, "summary", "en")), $"Missing en summary for lesson '{l.Slug}'");
            Assert.Contains("\"localizations\":{\"en\":", l.ContentJson);
            Assert.Contains("\"hint\":", l.ContentJson);
            Assert.Contains("\"explanation\":", l.ContentJson);
        });

        var demoLesson = Assert.Single(a1Lessons, l => l.IsDemoPreview);
        Assert.Contains("\"letters\":", demoLesson.ContentJson);

        Assert.All(repo.Lessons, l => Assert.Contains("\"heroImageUrl\":", l.ContentJson));
        Assert.All(repo.Lessons, l => Assert.Contains("\"media\":", l.ContentJson));

        // Second run must be 100% idempotent
        var rerun = await engine.RunAsync(adapter, seedPath, DefaultLocales.Spanish, dryRun: false, publishImported: true);
        Assert.Empty(rerun.Errors);
        Assert.Equal(0, rerun.CreatedCourses);
        Assert.Equal(0, rerun.CreatedModules);
        Assert.Equal(0, rerun.CreatedLessons);
        Assert.Equal(0, rerun.UpdatedLessons);
        Assert.Equal(226, rerun.SkippedLessons);
    }

    [Theory]
    [InlineData("bad.json", "bad.json")]
    [InlineData("../bad.json", "invalid path")]
    [InlineData("broken.json", "$.questions[0].answer")]
    public async Task Invalid_manifest_is_rejected_before_writes(string file, string expected)
    {
        WriteSampleDataset("Hola");
        File.WriteAllText(Path.Combine(_tempDir, "units", "broken.json"),
            """{"blocks":[{"title":"Test","notes":["Test"]}],"questions":[{"prompt":"?","options":["A","B"],"answer":2}]}""");
        File.WriteAllText(Path.Combine(_tempDir, "courses.json"), JsonSerializer.Serialize(new
        {
            courses = new[] { new { slug = "test", title = "Course", modules = new[] {
                new { key = "test-mod", title = "Test", lessons = new[] { new { title = "Test", file } } } } } }
        }));
        var repo = new InMemoryImportRepository();
        var engine = new ContentImportEngine(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])), TimeProvider.System);
        foreach (var preview in new[] { true, false })
        {
            var report = await engine.RunAsync(new SpanishLessonsReader(), _tempDir, DefaultLocales.Spanish, preview);
            Assert.Contains(expected, Assert.Single(report.Errors));
            Assert.Empty(repo.Courses);
        }
    }

    [Theory]
    [InlineData("duplicate", "$.courses[0].modules[0].lessons[1].sourceKey")]
    [InlineData("locale", "$.courses[0].modules[0].lessons[0].localizedFiles.en")]
    [InlineData("table", "bad.json $.blocks[0].tables[0].rows")]
    public async Task Preflight_identifies_the_invalid_key_locale_or_table(string problem, string expected)
    {
        WriteSampleDataset("Hola");
        var lesson = new { title = "Intro", sourceKey = "intro", file = "bad.json",
            localizations = problem == "locale" ? new { en = new { title = "Introduction" } } : null };
        var module = new { key = "start", title = "Start", lessons = problem == "duplicate" ? new[] { lesson, lesson } : [lesson] };
        var course = new { title = "Course", slug = "test", modules = new[] { module } };
        File.WriteAllText(Path.Combine(_tempDir, "courses.json"), JsonSerializer.Serialize(new { courses = new[] { course } }));
        File.WriteAllText(Path.Combine(_tempDir, "units", "bad.json"),
            """{"blocks":[{"title":"Test","tables":[{"headers":["A","B"],"rows":[["A"]]}]}]}""");

        var repo = new InMemoryImportRepository();
        var engine = new ContentImportEngine(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])), TimeProvider.System);
        var report = await engine.RunAsync(new SpanishLessonsReader(), _tempDir, DefaultLocales.Spanish, false);
        Assert.Contains(expected, Assert.Single(report.Errors));
        Assert.Empty(repo.Courses);
        Assert.Empty(repo.ImportMaps);
    }

    [Fact]
    public async Task Partial_manifest_only_archives_explicit_keys_without_level_filter()
    {
        var repo = new InMemoryImportRepository();
        var engine = new ContentImportEngine(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])), TimeProvider.System);
        var adapter = new SpanishLessonsReader();
        var root = FindCanonicalSpanishSeedDir();
        Assert.Empty((await engine.RunAsync(adapter, root, DefaultLocales.Spanish, false, true)).Errors);
        var source = (await adapter.ReadAsync(root, DefaultLocales.Spanish)).First();
        var secondCourse = new ImportedCourseInput(
            "sample:course:other",
            "other-course",
            DefaultLocales.Spanish,
            DefaultLocales.Ukrainian,
            DefaultLocales.CefrScale,
            "A2",
            "Other",
            "Other course",
            [new ImportedModuleInput("sample:module:other", "Other Mod", "Summary", 1,
                [new ImportedLessonInput("sample:lesson:other", "other-lesson", "Other Lesson", "Summary", "Theory", "Examples", 1)])]);
        Assert.Empty((await engine.RunAsync(new FixedPackage(secondCourse), "", DefaultLocales.Spanish, false, true)).Errors);
        var foreign = repo.Lessons.Single(l => l.SourceKey == "sample:lesson:other");
        var crossCourse = new FixedPackage(source with { ArchiveSourceKeys = [foreign.SourceKey!] });
        Assert.NotEmpty((await engine.RunAsync(crossCourse, "", DefaultLocales.Spanish, false)).Errors);
        Assert.Equal(PublicationStatus.Published, foreign.Status);
        var firstModule = source.Modules.First(m => m.Lessons.Count > 1);
        var secondLesson = firstModule.Lessons[1];
        var overlap = new FixedPackage(source with
        {
            Modules = [firstModule with { Lessons = [secondLesson with { Position = firstModule.Lessons[0].Position }] }]
        });
        var refused = await engine.RunAsync(overlap, "", DefaultLocales.Spanish, false);
        Assert.Contains("position", Assert.Single(refused.Errors));
        Assert.Equal(secondLesson.Position, repo.Lessons.Single(l => l.SourceKey == secondLesson.SourceKey).Position);

        var omitted = source.Modules[^1];
        var packet = source with { Modules = source.Modules.SkipLast(1).ToArray() };
        var module = repo.Modules.Single(m => m.Title == omitted.Title);
        var partial = new FixedPackage(packet);
        Assert.Empty((await engine.RunAsync(partial, "", DefaultLocales.Spanish, false)).Errors);
        Assert.Equal(PublicationStatus.Published, module.Status);
        var explicitRemoval = new FixedPackage(packet with
        {
            ArchiveSourceKeys = [omitted.SourceKey, .. omitted.Lessons.Select(l => l.SourceKey)]
        });
        Assert.Empty((await engine.RunAsync(explicitRemoval, "", DefaultLocales.Spanish, false, levelFilter: source.LevelCode)).Errors);
        var preview = await engine.RunAsync(explicitRemoval, "", DefaultLocales.Spanish, true);
        Assert.Equal(PublicationStatus.Published, module.Status);
        var actual = await engine.RunAsync(explicitRemoval, "", DefaultLocales.Spanish, false);
        Assert.Equal(preview.Decisions, actual.Decisions);
        Assert.Equal(PublicationStatus.Archived, module.Status);
    }

    private sealed class FixedPackage(ImportedCourseInput course) : IContentPackageReader
    {
        public string SourceName => "sample";
        public Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(string path, string language, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ImportedCourseInput>>([course]);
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
        private readonly List<ImportImage> catalog = [];

        public Task<IReadOnlyList<ImportImage>> FindImagesAsync(string language, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ImportImage>>(catalog);

        public Task<LessonEnrichmentReport> StageAssetsAsync(string language, IReadOnlyList<ImportLesson> lessons,
            IReadOnlyList<MediaAsset> images, bool preview, CancellationToken ct)
        {
            if (!preview) catalog.AddRange(images.Select(m => new ImportImage(m.Id, m.Sha256, m.PublicUrl)));
            return Task.FromResult(new LessonEnrichmentReport(0, 0, 0, 0));
        }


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

        public Task<IReadOnlyList<ImportMap>> FindImportMapsBySourceKeysAsync(
            IReadOnlyCollection<string> sourceKeys,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImportMap>>(ImportMaps.Where(m => sourceKeys.Contains(m.SourceKey)).ToList());

        public Task ExecuteAtomicallyAsync(Func<CancellationToken, Task> apply, CancellationToken cancellationToken) =>
            apply(cancellationToken);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
