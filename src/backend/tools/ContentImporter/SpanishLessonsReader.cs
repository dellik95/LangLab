using LangLab.Content.Application.Features.Curriculum.Import;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

/// <summary>
/// Reads the Spanish lessons package (catalog.json, course.json, units/unit-*.json)
/// into LangLab's thematic Course → Module → Interactive Lesson Handbook model (langlab.handbook.v1).
/// </summary>
public sealed partial class SpanishLessonsReader : IContentPackageReader
{
    private const string CoursesManifestFileName = "courses.json";
    private const string CatalogFileName = "catalog.json";
    private const string CourseFileName = "course.json";
    private const string UnitsDirectoryName = "units";
    private const int DefaultUnitMinutes = 18;
    private const int StarterLessonMinutes = 25;
    private const int MaxGeneratedTranslations = 6;
    private const int MaxGeneratedGaps = 5;
    private const int MaxGeneratedReadingWords = 14;

    private static readonly HashSet<string> GapStopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "y", "o", "u", "e", "de", "a", "la", "el", "los", "las", "un", "una", "unos", "unas",
        "me", "te", "se", "le", "lo", "no", "sí", "mi", "tu", "su", "en", "es", "al", "del"
    };

    private static readonly JsonSerializerOptions ReadJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true
    };

    private static readonly JsonSerializerOptions WriteJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly ModuleGrouping[] StarterModuleGroups =
    [
        new("a1-mod-1", 1, "Перші кроки та знайомство", "Алфавіт, правила читання, наголос, країни, професії та базове спілкування.", 1, 4),
        new("a1-mod-2", 2, "Родина, дім і розпорядок дня", "Опис людей і характеру, хобі з gustar, кімнати в домі та час на годиннику.", 5, 8),
        new("a1-mod-3", 3, "Подорожі, місто та гастрономія", "Транспорт і квитки, орієнтування в місті, іспанська кухня та замовлення в ресторані.", 9, 12),
        new("a1-mod-4", 4, "Плани, культура та підсумок A1", "Дозвілля, мистецтво, одяг, погода й повний довідник для повторення курсу A1.", 13, 16)
    ];

    private static readonly ModuleGrouping[] EverydayModuleGroups =
    [
        new("a2-mod-1", 1, "Минулий час, здоров'я та дії в процесі", "Pretérito perfecto compuesto, візит до лікаря, герундій та порядок слів.", 17, 20),
        new("a2-mod-2", 2, "Дієслова та живі конструкції", "Неправильні й зворотні дієслова, gustar/doler та різниця між haber, estar і ser.", 21, 24),
        new("a2-mod-3", 3, "Жива Іспанія, школа й точний час", "Розмовна лексика Іспанії, освіта, точний час та прямий і непрямий додатки.", 25, 28),
        new("a2-mod-4", 4, "Безпомилкова іспанська та наказовий спосіб", "Типові помилки україномовних, майстерня читання й наголосу та імператив.", 29, 31),
        new("a2-mod-5", 5, "Побут, свята та покупки на ринку", "Харчові звички й паковання, привітання, місто чи село та покупки на іспанському ринку.", 32, 35)
    ];

    public string SourceName => ImportConstants.SpanishLessonsReaderName;

    public async Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(
        string sourcePath,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var manifestPath = Path.Combine(sourcePath, CoursesManifestFileName);
        if (File.Exists(manifestPath))
        {
            return await ReadFromManifestAsync(sourcePath, manifestPath, targetLanguage, cancellationToken);
        }

        var catalogPath = Path.Combine(sourcePath, CatalogFileName);
        if (!File.Exists(catalogPath))
        {
            throw new FileNotFoundException($"Catalog file not found at '{catalogPath}'.", catalogPath);
        }

        var catalogJson = await File.ReadAllTextAsync(catalogPath, Encoding.UTF8, cancellationToken);
        var catalogItems = (JsonSerializer.Deserialize<List<CatalogUnitEntry>>(catalogJson, ReadJsonOptions) ?? [])
            .OrderBy(c => c.Number)
            .ToList();

        var courseDocsById = await LoadCourseDocumentsAsync(sourcePath, cancellationToken);
        var unitsDir = Path.Combine(sourcePath, UnitsDirectoryName);

        var lessonsByUnitNumber = new Dictionary<int, ImportedLessonInput>();
        foreach (var entry in catalogItems)
        {
            var lesson = await BuildInteractiveLessonAsync(entry, unitsDir, courseDocsById, cancellationToken);
            if (!lessonsByUnitNumber.TryAdd(entry.Number, lesson))
                throw new InvalidDataException($"{catalogPath} $: duplicate number {entry.Number}.");
        }

        var normalizedLanguage = targetLanguage.Trim().ToLowerInvariant();
        var courses = new List<ImportedCourseInput>();

        var starterModules = BuildGroupedModules(StarterModuleGroups, lessonsByUnitNumber);
        if (starterModules.Count > 0)
        {
            courses.Add(new ImportedCourseInput(
                $"{SourceName}:course:{ImportConstants.DefaultStarterCourseSlug}",
                ImportConstants.DefaultStarterCourseSlug,
                normalizedLanguage,
                DefaultLocales.Ukrainian,
                DefaultLocales.CefrScale,
                ImportConstants.DefaultStarterLevelCode,
                ImportConstants.DefaultStarterCourseTitle,
                ImportConstants.DefaultStarterCourseSummary,
                starterModules,
                ImportConstants.DefaultStarterCoverUrl));
        }

        var everydayModules = BuildGroupedModules(EverydayModuleGroups, lessonsByUnitNumber);
        if (everydayModules.Count > 0)
        {
            courses.Add(new ImportedCourseInput(
                $"{SourceName}:course:{ImportConstants.DefaultEverydayCourseSlug}",
                ImportConstants.DefaultEverydayCourseSlug,
                normalizedLanguage,
                DefaultLocales.Ukrainian,
                DefaultLocales.CefrScale,
                ImportConstants.DefaultEverydayLevelCode,
                ImportConstants.DefaultEverydayCourseTitle,
                ImportConstants.DefaultEverydayCourseSummary,
                everydayModules,
                ImportConstants.DefaultEverydayCoverUrl));
        }

        return courses;
    }

    private List<ImportedModuleInput> BuildGroupedModules(
        ModuleGrouping[] groups,
        Dictionary<int, ImportedLessonInput> lessonsByUnitNumber)
    {
        var modules = new List<ImportedModuleInput>();
        foreach (var group in groups)
        {
            var moduleLessons = new List<ImportedLessonInput>();
            var pos = 1;
            for (var unitNum = group.StartUnit; unitNum <= group.EndUnit; unitNum++)
            {
                if (lessonsByUnitNumber.TryGetValue(unitNum, out var lesson))
                {
                    moduleLessons.Add(lesson with { Position = pos++ });
                }
            }

            if (moduleLessons.Count > 0)
            {
                modules.Add(new ImportedModuleInput(
                    $"{SourceName}:module:{group.Key}",
                    Truncate(group.Title, ValidationLimits.TitleMaxLength),
                    Truncate(group.Summary, ValidationLimits.SummaryMaxLength),
                    group.Position,
                    moduleLessons));
            }
        }

        return modules;
    }

    private async Task<ImportedLessonInput> BuildInteractiveLessonAsync(
        CatalogUnitEntry entry,
        string unitsDir,
        Dictionary<string, CourseUnitDocument> courseDocsById,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(entry.Id) && courseDocsById.TryGetValue(entry.Id.Trim(), out var courseDoc))
        {
            return BuildFromCourseDocument(entry, courseDoc);
        }

        var file = ResolveUnitFile(unitsDir, entry)
            ?? throw new InvalidDataException($"catalog.json $: missing unit file for {entry.Number}.");
        return BuildFromUnitDocument(entry, await ReadUnitAsync(file, unitsDir, cancellationToken));
    }

    private ImportedLessonInput BuildFromUnitDocument(
        CatalogUnitEntry entry,
        UnitDetailDocument unitData,
        IReadOnlyDictionary<string, HandbookLocalizedDocument>? localizations = null)
    {
        var theoryFallback = new List<string>();
        var examplesFallback = new List<string>();
        var localized = BuildLocalizedUnitParts(entry, unitData, theoryFallback, examplesFallback);

        var heroImageUrl = NormalizeMediaUrl(
            !string.IsNullOrWhiteSpace(unitData.HeroImage) ? unitData.HeroImage
            : !string.IsNullOrWhiteSpace(entry.HeroImage) ? entry.HeroImage
            : unitData.Image);

        var handbook = new HandbookDocument(
            ImportConstants.HandbookSchemaVersion,
            localized.Location,
            unitData.EstimatedMinutes is > 0 ? unitData.EstimatedMinutes.Value : DefaultUnitMinutes,
            unitData.XpReward is > 0 ? unitData.XpReward.Value : ImportConstants.DefaultLessonXpReward,
            localized.Objectives,
            localized.Sections,
            localized.Practice,
            localized.Quiz,
            localized.ReviewLists,
            localized.Mission,
            heroImageUrl,
            localizations is { Count: > 0 } ? localizations : null);

        return new ImportedLessonInput(
            $"{SourceName}:handbook:unit-{entry.Number:00}",
            $"lesson-{entry.Number:00}",
            Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
            Truncate(NormalizeNfc(entry.Intro ?? entry.Place ?? string.Empty), ValidationLimits.SummaryMaxLength),
            string.Join("\n\n", theoryFallback.Take(10)),
            string.Join("\n", examplesFallback.Take(20)),
            entry.Number,
            JsonSerializer.Serialize(handbook, WriteJsonOptions));
    }

    private static string SanitizeSlug(string value)
    {
        var sb = new StringBuilder();
        foreach (var ch in value.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch) || ch == '-')
            {
                sb.Append(ch);
            }
        }

        return sb.Length > 0 ? sb.ToString().Trim('-') : "lesson";
    }

    private static string NormalizeNfc(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().Normalize(NormalizationForm.FormC);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd();
}
