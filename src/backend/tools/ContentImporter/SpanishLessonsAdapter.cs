using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

/// <summary>
/// One-off adapter that maps an external Spanish-Lessons JSON folder (catalog.json, course.json, units/unit-*.json)
/// into LangLab's thematic Course → Module → Interactive Lesson Handbook model (langlab.handbook.v1).
/// </summary>
public sealed partial class SpanishLessonsAdapter : IContentSourceAdapter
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
        PropertyNameCaseInsensitive = true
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

    public string AdapterName => ImportConstants.SpanishLessonsAdapterName;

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
            lessonsByUnitNumber[entry.Number] = lesson;
        }

        var normalizedLanguage = targetLanguage.Trim().ToLowerInvariant();
        var courses = new List<ImportedCourseInput>();

        var starterModules = BuildGroupedModules(StarterModuleGroups, lessonsByUnitNumber);
        if (starterModules.Count > 0)
        {
            courses.Add(new ImportedCourseInput(
                $"{AdapterName}:course:{ImportConstants.DefaultStarterCourseSlug}",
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
                $"{AdapterName}:course:{ImportConstants.DefaultEverydayCourseSlug}",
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

    private async Task<IReadOnlyList<ImportedCourseInput>> ReadFromManifestAsync(
        string sourcePath,
        string manifestPath,
        string targetLanguage,
        CancellationToken cancellationToken)
    {
        var manifestJson = await File.ReadAllTextAsync(manifestPath, Encoding.UTF8, cancellationToken);
        var manifest = JsonSerializer.Deserialize<CoursesManifestDocument>(manifestJson, ReadJsonOptions)
            ?? throw new InvalidOperationException($"Failed to parse courses manifest '{manifestPath}'.");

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
                        ? $"{AdapterName}:module:{mDef.Key}"
                        : mDef.SourceKey.Trim();
                    modules.Add(new ImportedModuleInput(
                        modSourceKey,
                        Truncate(NormalizeNfc(mDef.Title), ValidationLimits.TitleMaxLength),
                        Truncate(NormalizeNfc(mDef.Summary), ValidationLimits.SummaryMaxLength),
                        mDef.Position ?? modPos++,
                        lessons,
                        MapManifestLocalizations(mDef.Localizations)));
                }
            }

            if (modules.Count > 0)
            {
                var courseSourceKey = string.IsNullOrWhiteSpace(cDef.SourceKey)
                    ? $"{AdapterName}:course:{cDef.Slug}"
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
                    MapManifestLocalizations(cDef.Localizations)));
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

        if (!string.IsNullOrWhiteSpace(lDef.File))
        {
            var explicitPath = Path.Combine(unitsDir, lDef.File.Trim());
            if (File.Exists(explicitPath))
            {
                var unitJson = await File.ReadAllTextAsync(explicitPath, Encoding.UTF8, cancellationToken);
                var unitData = JsonSerializer.Deserialize<UnitDetailDocument>(unitJson, ReadJsonOptions);
                if (unitData is not null)
                {
                    var localizedOverlays = await LoadLocalizedUnitOverlaysAsync(lDef.LocalizedFiles, entry, unitsDir, cancellationToken);
                    return BuildFromUnitDocument(entry, unitData, localizedOverlays);
                }
            }
        }

        return await BuildInteractiveLessonAsync(entry, unitsDir, courseDocsById, cancellationToken);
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
                    $"{AdapterName}:module:{group.Key}",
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

        var unitFile = ResolveUnitFile(unitsDir, entry);
        if (unitFile is not null)
        {
            var unitJson = await File.ReadAllTextAsync(unitFile, Encoding.UTF8, cancellationToken);
            var unitData = JsonSerializer.Deserialize<UnitDetailDocument>(unitJson, ReadJsonOptions);
            if (unitData is not null)
            {
                return BuildFromUnitDocument(entry, unitData);
            }
        }

        var fallbackHandbook = new HandbookDocument(
            ImportConstants.HandbookSchemaVersion,
            NormalizeNfc(entry.Place),
            DefaultUnitMinutes,
            ImportConstants.DefaultLessonXpReward,
            [NormalizeNfc(entry.Intro)],
            [],
            null,
            [],
            [],
            null);

        return new ImportedLessonInput(
            $"{AdapterName}:handbook:unit-{entry.Number:00}",
            $"lesson-{entry.Number:00}",
            Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
            Truncate(NormalizeNfc(entry.Intro ?? entry.Place ?? string.Empty), ValidationLimits.SummaryMaxLength),
            NormalizeNfc(entry.Intro ?? string.Empty),
            string.Empty,
            entry.Number,
            JsonSerializer.Serialize(fallbackHandbook, WriteJsonOptions));
    }

    private ImportedLessonInput BuildFromCourseDocument(CatalogUnitEntry entry, CourseUnitDocument doc)
    {
        var sections = new List<HandbookSection>();
        var quiz = new List<HandbookQuizQuestion>();
        var reviewLists = new List<HandbookReviewList>();
        var words = new List<string>();
        var translations = new List<HandbookPromptExercise>();
        var gaps = new List<HandbookPromptExercise>();
        var objectives = new List<string>();
        var theoryFallback = new List<string>();
        var examplesFallback = new List<string>();

        var sectionIndex = 1;
        foreach (var sec in doc.Sections ?? [])
        {
            var secTitle = NormalizeNfc(!string.IsNullOrWhiteSpace(sec.Title) ? sec.Title : sec.Label);
            var secLabel = NormalizeNfc(sec.Label ?? secTitle);
            var secDesc = NormalizeNfc(sec.Description);

            if (!string.IsNullOrWhiteSpace(secTitle) && objectives.Count < 4)
            {
                objectives.Add(secTitle);
            }

            if (sec.Words is { Count: > 0 })
            {
                words.AddRange(sec.Words.Select(NormalizeNfc).Where(w => !string.IsNullOrWhiteSpace(w)));
            }

            if (sec.Translations is { Count: > 0 })
            {
                foreach (var tr in sec.Translations)
                {
                    var p = NormalizeNfc(tr.Prompt);
                    var s = NormalizeNfc(tr.Solution);
                    if (!string.IsNullOrWhiteSpace(p) && !string.IsNullOrWhiteSpace(s))
                    {
                        translations.Add(new HandbookPromptExercise(p, s));
                    }
                }
            }

            if (sec.Gaps is { Count: > 0 })
            {
                foreach (var g in sec.Gaps)
                {
                    var p = NormalizeNfc(g.Prompt);
                    var s = NormalizeNfc(g.Solution);
                    if (!string.IsNullOrWhiteSpace(p) && !string.IsNullOrWhiteSpace(s))
                    {
                        gaps.Add(new HandbookPromptExercise(p, s));
                    }
                }
            }

            if (sec.Questions is { Count: > 0 })
            {
                foreach (var q in sec.Questions)
                {
                    var mapped = MapQuestion(q);
                    if (mapped is not null)
                    {
                        quiz.Add(mapped);
                    }
                }
            }

            if (sec.Lists is { Count: > 0 })
            {
                foreach (var l in sec.Lists)
                {
                    var items = (l.Items ?? [])
                        .Select(i => new HandbookChecklistItem(NormalizeNfc(i.Term), NormalizeNfc(i.Meaning)))
                        .Where(i => !string.IsNullOrWhiteSpace(i.Term))
                        .ToList();
                    if (items.Count > 0)
                    {
                        reviewLists.Add(new HandbookReviewList(NormalizeNfc(l.Title), items));
                    }
                }
            }

            var blocks = MapBlocks(sec.Blocks, theoryFallback, examplesFallback);
            var letters = (sec.Letters ?? [])
                .Where(l => !string.IsNullOrWhiteSpace(l.Letter))
                .Select(l => new HandbookAlphabetLetter(
                    NormalizeNfc(l.Letter),
                    NormalizeNfc(l.Name),
                    NormalizeNfc(l.Word),
                    NormalizeNfc(l.Translation),
                    NormalizeNfc(l.Note)))
                .ToList();

            if (blocks.Count > 0 || letters.Count > 0)
            {
                sections.Add(new HandbookSection(
                    $"sec-{sectionIndex++}",
                    secLabel,
                    secTitle,
                    secDesc,
                    blocks,
                    letters.Count > 0 ? letters : null));
            }
        }

        var practice = words.Count > 0 || translations.Count > 0 || gaps.Count > 0
            ? new HandbookPractice(words, translations, gaps)
            : null;

        var mission = new HandbookMission(
            "Твоє перше знайомство іспанською",
            "Напиши коротке привітання іспанською: привітайся відповідно до часу доби, представся, скажи звідки ти та ввічливо попрощайся.",
            [
                "Використай щонайменше 3 фрази вітання або ввічливості з уроку.",
                "Перевір іспанські знаки (¿, ¡, ñ, наголоси) за допомогою палітри нижче."
            ]);

        var heroImageUrl = NormalizeMediaUrl(
            !string.IsNullOrWhiteSpace(doc.HeroImage) ? doc.HeroImage
            : !string.IsNullOrWhiteSpace(entry.HeroImage) ? entry.HeroImage
            : doc.Image);

        var handbook = new HandbookDocument(
            ImportConstants.HandbookSchemaVersion,
            NormalizeNfc(entry.Place),
            StarterLessonMinutes,
            ImportConstants.DefaultLessonXpReward,
            objectives,
            sections,
            practice,
            quiz,
            reviewLists,
            mission,
            heroImageUrl);

        return new ImportedLessonInput(
            $"{AdapterName}:handbook:unit-{entry.Number:00}",
            $"lesson-{entry.Number:00}-{SanitizeSlug(entry.Id ?? $"u{entry.Number:00}")}",
            Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
            Truncate(NormalizeNfc(entry.Intro ?? entry.Place ?? string.Empty), ValidationLimits.SummaryMaxLength),
            string.Join("\n\n", theoryFallback.Take(12)),
            string.Join("\n", examplesFallback.Take(20)),
            entry.Number,
            JsonSerializer.Serialize(handbook, WriteJsonOptions));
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
            $"{AdapterName}:handbook:unit-{entry.Number:00}",
            $"lesson-{entry.Number:00}",
            Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
            Truncate(NormalizeNfc(entry.Intro ?? entry.Place ?? string.Empty), ValidationLimits.SummaryMaxLength),
            string.Join("\n\n", theoryFallback.Take(10)),
            string.Join("\n", examplesFallback.Take(20)),
            entry.Number,
            JsonSerializer.Serialize(handbook, WriteJsonOptions));
    }

    private async Task<IReadOnlyDictionary<string, HandbookLocalizedDocument>?> LoadLocalizedUnitOverlaysAsync(
        Dictionary<string, string>? localizedFiles,
        CatalogUnitEntry entry,
        string unitsDir,
        CancellationToken cancellationToken)
    {
        if (localizedFiles is null || localizedFiles.Count == 0)
        {
            return null;
        }

        var result = new Dictionary<string, HandbookLocalizedDocument>(StringComparer.OrdinalIgnoreCase);
        foreach (var (rawLocale, rawFile) in localizedFiles)
        {
            var locale = rawLocale?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(locale) || string.IsNullOrWhiteSpace(rawFile))
            {
                continue;
            }

            var path = Path.Combine(unitsDir, rawFile.Trim());
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Localized unit file for locale '{locale}' not found at '{path}'.", path);
            }

            var json = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken);
            var unitData = JsonSerializer.Deserialize<UnitDetailDocument>(json, ReadJsonOptions)
                ?? throw new InvalidOperationException($"Failed to deserialize localized unit file '{path}'.");

            result[locale] = BuildLocalizedUnitParts(entry, unitData, [], []);
        }

        return result.Count > 0 ? result : null;
    }

    private static HandbookLocalizedDocument BuildLocalizedUnitParts(
        CatalogUnitEntry entry,
        UnitDetailDocument unitData,
        List<string> theoryFallback,
        List<string> examplesFallback)
    {
        var sections = new List<HandbookSection>();
        var allExamples = new List<HandbookExample>();

        var letters = (unitData.Letters ?? [])
            .Where(l => !string.IsNullOrWhiteSpace(l.Letter))
            .Select(l => new HandbookAlphabetLetter(
                NormalizeNfc(l.Letter),
                NormalizeNfc(l.Name),
                NormalizeNfc(l.Word),
                NormalizeNfc(l.Translation),
                NormalizeNfc(l.Note)))
            .ToList();

        var idx = 1;
        foreach (var block in unitData.Blocks ?? [])
        {
            var blockTitle = NormalizeNfc(block.Title);
            if (string.IsNullOrWhiteSpace(blockTitle))
            {
                continue;
            }

            var mappedBlocks = MapBlocks([block], theoryFallback, examplesFallback);
            foreach (var mb in mappedBlocks)
            {
                if (mb.Examples is not null)
                {
                    allExamples.AddRange(mb.Examples);
                }
            }

            var attachLetters = idx == 1 && letters.Count > 0 ? letters : null;
            sections.Add(new HandbookSection(
                $"sec-{idx++}",
                blockTitle,
                blockTitle,
                string.Empty,
                mappedBlocks,
                attachLetters));
        }

        var quiz = (unitData.Questions ?? [])
            .Select(MapQuestion)
            .Where(q => q is not null)
            .Cast<HandbookQuizQuestion>()
            .ToList();

        var reviewLists = (unitData.ReviewLists ?? [])
            .Select(l => new HandbookReviewList(
                NormalizeNfc(l.Title),
                (l.Items ?? [])
                    .Select(i => new HandbookChecklistItem(NormalizeNfc(i.Term), NormalizeNfc(i.Meaning)))
                    .Where(i => !string.IsNullOrWhiteSpace(i.Term))
                    .ToList()))
            .Where(l => l.Items.Count > 0)
            .ToList();

        var mission = unitData.Mission is not null
            ? new HandbookMission(
                NormalizeNfc(unitData.Mission.Title),
                NormalizeNfc(unitData.Mission.Prompt),
                (unitData.Mission.Criteria ?? []).Select(NormalizeNfc).Where(c => !string.IsNullOrWhiteSpace(c)).ToList())
            : null;

        var practice = BuildExplicitOrFallbackPractice(unitData.Practice, allExamples);
        var objectives = unitData.Objectives is { Count: > 0 }
            ? unitData.Objectives.Select(NormalizeNfc).Where(o => !string.IsNullOrWhiteSpace(o)).Take(6).ToList()
            : sections.Select(s => s.Title).Take(4).ToList();

        return new HandbookLocalizedDocument(
            NormalizeNfc(!string.IsNullOrWhiteSpace(unitData.Place) ? unitData.Place : entry.Place),
            objectives,
            sections,
            practice,
            quiz,
            reviewLists,
            mission);
    }

    private static IReadOnlyDictionary<string, LocalizedMetadataInput>? MapManifestLocalizations(
        Dictionary<string, ManifestLocalizationEntry>? raw)
    {
        if (raw is null || raw.Count == 0)
        {
            return null;
        }

        var mapped = new Dictionary<string, LocalizedMetadataInput>(StringComparer.OrdinalIgnoreCase);
        foreach (var (locale, item) in raw)
        {
            var normLocale = locale?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(normLocale) || item is null)
            {
                continue;
            }

            var title = string.IsNullOrWhiteSpace(item.Title) ? null : Truncate(NormalizeNfc(item.Title), ValidationLimits.TitleMaxLength);
            var summary = string.IsNullOrWhiteSpace(item.Summary) ? null : Truncate(NormalizeNfc(item.Summary), ValidationLimits.SummaryMaxLength);
            var program = string.IsNullOrWhiteSpace(item.Program) ? null : NormalizeNfc(item.Program);
            if (title is not null || summary is not null || program is not null)
            {
                mapped[normLocale] = new LocalizedMetadataInput(title, summary, program);
            }
        }

        return mapped.Count > 0 ? mapped : null;
    }

    private static HandbookPractice? BuildExplicitOrFallbackPractice(
        UnitPracticeEntry? explicitPractice,
        List<HandbookExample> examples)
    {
        var fallback = BuildPracticeFromExamples(examples);
        if (explicitPractice is null)
        {
            return fallback;
        }

        var words = explicitPractice.Words is { Count: > 0 }
            ? explicitPractice.Words.Select(NormalizeNfc).Where(w => !string.IsNullOrWhiteSpace(w)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : fallback?.Words.ToList() ?? [];

        var translations = explicitPractice.Translations is { Count: > 0 }
            ? explicitPractice.Translations
                .Select(MapPromptExercise)
                .Where(t => t is not null)
                .Cast<HandbookPromptExercise>()
                .ToList()
            : fallback?.Translations.ToList() ?? [];

        var gaps = explicitPractice.Gaps is { Count: > 0 }
            ? explicitPractice.Gaps
                .Select(MapPromptExercise)
                .Where(g => g is not null)
                .Cast<HandbookPromptExercise>()
                .ToList()
            : fallback?.Gaps.ToList() ?? [];

        if (words.Count == 0 && translations.Count == 0 && gaps.Count == 0)
        {
            return null;
        }

        return new HandbookPractice(words, translations, gaps);
    }

    private static HandbookPromptExercise? MapPromptExercise(PromptSolutionEntry entry)
    {
        var prompt = NormalizeNfc(entry.Prompt);
        var solution = NormalizeNfc(entry.Solution);
        if (string.IsNullOrWhiteSpace(prompt) || string.IsNullOrWhiteSpace(solution))
        {
            return null;
        }

        var hint = string.IsNullOrWhiteSpace(entry.Hint) ? null : NormalizeNfc(entry.Hint);
        var explanation = string.IsNullOrWhiteSpace(entry.Explanation) ? null : NormalizeNfc(entry.Explanation);
        var accepted = (entry.Accepted ?? [])
            .Select(NormalizeNfc)
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new HandbookPromptExercise(
            prompt,
            solution,
            hint,
            explanation,
            accepted.Count > 0 ? accepted : null);
    }

    private static HandbookPractice? BuildPracticeFromExamples(List<HandbookExample> examples)
    {
        if (examples.Count == 0)
        {
            return null;
        }

        var words = examples
            .Select(e => e.Target)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxGeneratedReadingWords)
            .ToList();

        var translations = examples
            .Where(e => !string.IsNullOrWhiteSpace(e.Translation) && e.Target.Length <= 65)
            .Take(MaxGeneratedTranslations)
            .Select(e => new HandbookPromptExercise(e.Translation, e.Target))
            .ToList();

        var gaps = new List<HandbookPromptExercise>();
        foreach (var ex in examples)
        {
            if (gaps.Count >= MaxGeneratedGaps)
            {
                break;
            }

            var tokens = ex.Target.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 3 || tokens.Length > 9)
            {
                continue;
            }

            // Pick a meaningful content word (length >= 3, not a stop-word) rather than blindly blanking token #1
            var candidateIndex = -1;
            for (var tIdx = 0; tIdx < tokens.Length; tIdx++)
            {
                var candidateClean = tokens[tIdx].Trim('.', ',', '!', '?', '¿', '¡', ';', ':');
                if (candidateClean.Length >= 3 && !GapStopWords.Contains(candidateClean))
                {
                    candidateIndex = tIdx;
                    if (tIdx >= 1) break;
                }
            }

            if (candidateIndex < 0)
            {
                continue;
            }

            var rawWord = tokens[candidateIndex];
            var cleanWord = rawWord.Trim('.', ',', '!', '?', '¿', '¡', ';', ':');
            if (cleanWord.Length < 2)
            {
                continue;
            }

            var blanked = string.Join(
                ' ',
                tokens.Select((tok, i) => i == candidateIndex ? tok.Replace(cleanWord, "___") : tok));
            gaps.Add(new HandbookPromptExercise($"{blanked} ({ex.Translation})", cleanWord));
        }

        return new HandbookPractice(words, translations, gaps);
    }

    private static List<HandbookBlock> MapBlocks(
        List<UnitBlockEntry>? rawBlocks,
        List<string> theoryFallback,
        List<string> examplesFallback)
    {
        var mapped = new List<HandbookBlock>();
        foreach (var block in rawBlocks ?? [])
        {
            var title = NormalizeNfc(block.Title);
            var notes = (block.Notes ?? [])
                .Select(NormalizeNfc)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToList();

            var tables = (block.Tables ?? [])
                .Where(t => t.Rows is { Count: > 0 })
                .Select(t => new HandbookTable(
                    (t.Headers ?? []).Select(NormalizeNfc).ToList(),
                    (t.Rows ?? []).Select(r => r.Select(NormalizeNfc).ToList()).ToList(),
                    t.ReadingColumns))
                .ToList();

            var examples = new List<HandbookExample>();
            foreach (var row in block.Examples ?? [])
            {
                if (row.Count == 0)
                {
                    continue;
                }

                var target = NormalizeNfc(row[0]);
                if (string.IsNullOrWhiteSpace(target))
                {
                    continue;
                }

                var translation = row.Count >= 2 ? NormalizeNfc(row[1]) : string.Empty;
                var phonetics = row.Count >= 3 ? NormalizeNfc(row[2]) : string.Empty;
                var ipa = row.Count >= 4 ? NormalizeNfc(row[3]) : string.Empty;
                examples.Add(new HandbookExample(
                    target,
                    translation,
                    string.IsNullOrWhiteSpace(phonetics) ? null : phonetics,
                    string.IsNullOrWhiteSpace(ipa) ? null : ipa));

                examplesFallback.Add(string.IsNullOrWhiteSpace(translation) ? target : $"{target} — {translation}");
            }

            var dialogue = (block.Dialogue ?? [])
                .Where(d => !string.IsNullOrWhiteSpace(d.Target))
                .Select(d => new HandbookDialogueLine(
                    NormalizeNfc(string.IsNullOrWhiteSpace(d.Speaker) ? "A" : d.Speaker),
                    NormalizeNfc(d.Target),
                    NormalizeNfc(d.Translation),
                    string.IsNullOrWhiteSpace(d.Note) ? null : NormalizeNfc(d.Note)))
                .ToList();

            foreach (var d in dialogue)
            {
                examplesFallback.Add(string.IsNullOrWhiteSpace(d.Translation)
                    ? $"{d.Speaker}: {d.Target}"
                    : $"{d.Speaker}: {d.Target} — {d.Translation}");
            }

            HandbookCallout? callout = null;
            if (block.Callout is not null && !string.IsNullOrWhiteSpace(block.Callout.Body))
            {
                var tone = (block.Callout.Tone ?? "tip").Trim().ToLowerInvariant() switch
                {
                    "culture" or "warning" or "grammar" => block.Callout.Tone!.Trim().ToLowerInvariant(),
                    _ => "tip"
                };
                callout = new HandbookCallout(tone, NormalizeNfc(block.Callout.Title), NormalizeNfc(block.Callout.Body));
            }

            HandbookMedia? media = null;
            if (block.Media is not null && !string.IsNullOrWhiteSpace(block.Media.Url))
            {
                var mediaUrl = NormalizeMediaUrl(block.Media.Url);
                if (!string.IsNullOrWhiteSpace(mediaUrl))
                {
                    var mediaKind = (block.Media.MediaKind ?? "image").Trim().ToLowerInvariant() switch
                    {
                        "audio" or "video" => block.Media.MediaKind!.Trim().ToLowerInvariant(),
                        _ => "image"
                    };
                    media = new HandbookMedia(
                        mediaKind,
                        mediaUrl,
                        string.IsNullOrWhiteSpace(block.Media.Caption) ? null : NormalizeNfc(block.Media.Caption),
                        string.IsNullOrWhiteSpace(block.Media.AltText) ? null : NormalizeNfc(block.Media.AltText));
                }
            }

            if (notes.Count > 0)
            {
                theoryFallback.Add(string.IsNullOrWhiteSpace(title)
                    ? string.Join("\n", notes)
                    : $"{title}\n{string.Join("\n", notes)}");
            }

            mapped.Add(new HandbookBlock(
                string.IsNullOrWhiteSpace(block.Kind) ? null : block.Kind.Trim(),
                title,
                notes,
                tables.Count > 0 ? tables : null,
                examples.Count > 0 ? examples : null,
                dialogue.Count > 0 ? dialogue : null,
                callout,
                media));
        }

        return mapped;
    }

    private static string? NormalizeMediaUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (trimmed.StartsWith('/') ||
            trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return $"/images/{trimmed.TrimStart('/')}";
    }

    private static HandbookQuizQuestion? MapQuestion(QuizQuestionEntry q)
    {
        var prompt = NormalizeNfc(q.Prompt);
        var options = (q.Options ?? []).Select(NormalizeNfc).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
        if (string.IsNullOrWhiteSpace(prompt) || options.Count < 2)
        {
            return null;
        }

        var safeAnswer = Math.Clamp(q.Answer, 0, options.Count - 1);
        return new HandbookQuizQuestion(prompt, options, safeAnswer, NormalizeNfc(q.Why));
    }

    private static async Task<Dictionary<string, CourseUnitDocument>> LoadCourseDocumentsAsync(
        string sourcePath,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, CourseUnitDocument>(StringComparer.OrdinalIgnoreCase);
        var coursePath = Path.Combine(sourcePath, CourseFileName);
        if (!File.Exists(coursePath))
        {
            return result;
        }

        var courseJson = await File.ReadAllTextAsync(coursePath, Encoding.UTF8, cancellationToken);
        var docs = JsonSerializer.Deserialize<List<CourseUnitDocument>>(courseJson, ReadJsonOptions) ?? [];
        foreach (var doc in docs)
        {
            if (!string.IsNullOrWhiteSpace(doc.Id))
            {
                result[doc.Id.Trim()] = doc;
            }
        }

        return result;
    }

    private static string? ResolveUnitFile(string unitsDir, CatalogUnitEntry entry)
    {
        if (!Directory.Exists(unitsDir))
        {
            return null;
        }

        var numbered = Path.Combine(unitsDir, $"unit-{entry.Number:00}.json");
        if (File.Exists(numbered))
        {
            return numbered;
        }

        if (!string.IsNullOrWhiteSpace(entry.Id))
        {
            var byId = Path.Combine(unitsDir, $"{entry.Id}.json");
            if (File.Exists(byId))
            {
                return byId;
            }
        }

        return null;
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
