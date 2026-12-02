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
public sealed class SpanishLessonsAdapter : IContentSourceAdapter
{
    private const string CatalogFileName = "catalog.json";
    private const string CourseFileName = "course.json";
    private const string UnitsDirectoryName = "units";
    private const int DefaultUnitMinutes = 18;
    private const int StarterLessonMinutes = 25;
    private const int MaxGeneratedTranslations = 5;
    private const int MaxGeneratedGaps = 4;
    private const int MaxGeneratedReadingWords = 12;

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
            mission);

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

    private ImportedLessonInput BuildFromUnitDocument(CatalogUnitEntry entry, UnitDetailDocument unitData)
    {
        var theoryFallback = new List<string>();
        var examplesFallback = new List<string>();
        var sections = new List<HandbookSection>();
        var allExamples = new List<HandbookExample>();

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

            sections.Add(new HandbookSection(
                $"sec-{idx++}",
                blockTitle,
                blockTitle,
                string.Empty,
                mappedBlocks,
                null));
        }

        var quiz = (unitData.Questions ?? [])
            .Select(MapQuestion)
            .Where(q => q is not null)
            .Cast<HandbookQuizQuestion>()
            .ToList();

        var mission = unitData.Mission is not null
            ? new HandbookMission(
                NormalizeNfc(unitData.Mission.Title),
                NormalizeNfc(unitData.Mission.Prompt),
                (unitData.Mission.Criteria ?? []).Select(NormalizeNfc).Where(c => !string.IsNullOrWhiteSpace(c)).ToList())
            : null;

        var practice = BuildPracticeFromExamples(allExamples);
        var objectives = sections.Select(s => s.Title).Take(4).ToList();

        var handbook = new HandbookDocument(
            ImportConstants.HandbookSchemaVersion,
            NormalizeNfc(entry.Place),
            DefaultUnitMinutes,
            ImportConstants.DefaultLessonXpReward,
            objectives,
            sections,
            practice,
            quiz,
            [],
            mission);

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
            .Where(e => !string.IsNullOrWhiteSpace(e.Translation) && e.Target.Length <= 60)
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
            if (tokens.Length < 3 || tokens.Length > 8)
            {
                continue;
            }

            var candidateIndex = tokens.Length >= 4 ? 1 : tokens.Length - 1;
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
                    (t.Rows ?? []).Select(r => r.Select(NormalizeNfc).ToList()).ToList()))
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

            if (notes.Count > 0)
            {
                theoryFallback.Add(string.IsNullOrWhiteSpace(title)
                    ? string.Join("\n", notes)
                    : $"{title}\n{string.Join("\n", notes)}");
            }

            mapped.Add(new HandbookBlock(
                title,
                notes,
                tables.Count > 0 ? tables : null,
                examples.Count > 0 ? examples : null));
        }

        return mapped;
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

    private sealed record ModuleGrouping(string Key, int Position, string Title, string Summary, int StartUnit, int EndUnit);

    // Output schema: langlab.handbook.v1
    private sealed record HandbookDocument(
        string Schema,
        string Location,
        int EstimatedMinutes,
        int XpReward,
        IReadOnlyList<string> Objectives,
        IReadOnlyList<HandbookSection> Sections,
        HandbookPractice? Practice,
        IReadOnlyList<HandbookQuizQuestion> Quiz,
        IReadOnlyList<HandbookReviewList> ReviewLists,
        HandbookMission? Mission);

    private sealed record HandbookSection(
        string Id,
        string Label,
        string Title,
        string Description,
        IReadOnlyList<HandbookBlock> Blocks,
        IReadOnlyList<HandbookAlphabetLetter>? Letters);

    private sealed record HandbookBlock(
        string Title,
        IReadOnlyList<string> Notes,
        IReadOnlyList<HandbookTable>? Tables,
        IReadOnlyList<HandbookExample>? Examples);

    private sealed record HandbookTable(
        IReadOnlyList<string> Headers,
        IReadOnlyList<IReadOnlyList<string>> Rows);

    private sealed record HandbookExample(
        string Target,
        string Translation,
        string? Phonetics,
        string? Ipa);

    private sealed record HandbookAlphabetLetter(
        string Letter,
        string Name,
        string Word,
        string Translation,
        string Note);

    private sealed record HandbookPractice(
        IReadOnlyList<string> Words,
        IReadOnlyList<HandbookPromptExercise> Translations,
        IReadOnlyList<HandbookPromptExercise> Gaps);

    private sealed record HandbookPromptExercise(string Prompt, string Solution);

    private sealed record HandbookQuizQuestion(
        string Prompt,
        IReadOnlyList<string> Options,
        int Answer,
        string Why);

    private sealed record HandbookReviewList(string Title, IReadOnlyList<HandbookChecklistItem> Items);

    private sealed record HandbookChecklistItem(string Term, string Meaning);

    private sealed record HandbookMission(string Title, string Prompt, IReadOnlyList<string> Criteria);

    // Input JSON contracts for Spanish-Lessons source files
    private sealed class CatalogUnitEntry
    {
        [JsonPropertyName("number")]
        public int Number { get; init; }

        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("intro")]
        public string? Intro { get; init; }

        [JsonPropertyName("place")]
        public string? Place { get; init; }
    }

    private sealed class CourseUnitDocument
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("sections")]
        public List<CourseSectionEntry>? Sections { get; init; }
    }

    private sealed class CourseSectionEntry
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("label")]
        public string? Label { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("blocks")]
        public List<UnitBlockEntry>? Blocks { get; init; }

        [JsonPropertyName("letters")]
        public List<AlphabetLetterEntry>? Letters { get; init; }

        [JsonPropertyName("words")]
        public List<string>? Words { get; init; }

        [JsonPropertyName("translations")]
        public List<PromptSolutionEntry>? Translations { get; init; }

        [JsonPropertyName("gaps")]
        public List<PromptSolutionEntry>? Gaps { get; init; }

        [JsonPropertyName("lists")]
        public List<ReviewListEntry>? Lists { get; init; }

        [JsonPropertyName("questions")]
        public List<QuizQuestionEntry>? Questions { get; init; }
    }

    private sealed class AlphabetLetterEntry
    {
        [JsonPropertyName("letter")]
        public string? Letter { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("word")]
        public string? Word { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("note")]
        public string? Note { get; init; }
    }

    private sealed class PromptSolutionEntry
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("solution")]
        public string? Solution { get; init; }
    }

    private sealed class ReviewListEntry
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("items")]
        public List<ReviewListItemEntry>? Items { get; init; }
    }

    private sealed class ReviewListItemEntry
    {
        [JsonPropertyName("term")]
        public string? Term { get; init; }

        [JsonPropertyName("meaning")]
        public string? Meaning { get; init; }
    }

    private sealed class UnitDetailDocument
    {
        [JsonPropertyName("blocks")]
        public List<UnitBlockEntry>? Blocks { get; init; }

        [JsonPropertyName("questions")]
        public List<QuizQuestionEntry>? Questions { get; init; }

        [JsonPropertyName("mission")]
        public UnitMissionEntry? Mission { get; init; }
    }

    private sealed class UnitBlockEntry
    {
        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("notes")]
        public List<string>? Notes { get; init; }

        [JsonPropertyName("tables")]
        public List<BlockTableEntry>? Tables { get; init; }

        [JsonPropertyName("examples")]
        public List<List<string>>? Examples { get; init; }
    }

    private sealed class BlockTableEntry
    {
        [JsonPropertyName("headers")]
        public List<string>? Headers { get; init; }

        [JsonPropertyName("rows")]
        public List<List<string>>? Rows { get; init; }
    }

    private sealed class QuizQuestionEntry
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("options")]
        public List<string>? Options { get; init; }

        [JsonPropertyName("answer")]
        public int Answer { get; init; }

        [JsonPropertyName("why")]
        public string? Why { get; init; }
    }

    private sealed class UnitMissionEntry
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("criteria")]
        public List<string>? Criteria { get; init; }
    }
}
