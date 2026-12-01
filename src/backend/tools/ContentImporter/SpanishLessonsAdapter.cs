using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

/// <summary>
/// One-off adapter that maps an external Spanish-Lessons JSON folder into LangLab's independent Course/Module/Lesson model.
/// </summary>
public sealed class SpanishLessonsAdapter : IContentSourceAdapter
{
    private const string CatalogFileName = "catalog.json";
    private const string UnitsDirectoryName = "units";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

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
        var catalogItems = JsonSerializer.Deserialize<List<CatalogUnitEntry>>(catalogJson, JsonOptions) ?? [];

        var modules = new List<ImportedModuleInput>();
        var unitsDir = Path.Combine(sourcePath, UnitsDirectoryName);
        var modulePosition = 1;

        foreach (var entry in catalogItems.OrderBy(c => c.Number))
        {
            var unitFile = ResolveUnitFile(unitsDir, entry);
            var lessons = new List<ImportedLessonInput>();

            if (unitFile is not null)
            {
                var unitJson = await File.ReadAllTextAsync(unitFile, Encoding.UTF8, cancellationToken);
                var unitData = JsonSerializer.Deserialize<UnitDetailDocument>(unitJson, JsonOptions);
                if (unitData?.Blocks is { Count: > 0 })
                {
                    var lessonPosition = 1;
                    foreach (var block in unitData.Blocks)
                    {
                        var title = NormalizeNfc(block.Title);
                        if (string.IsNullOrWhiteSpace(title))
                        {
                            continue;
                        }

                        var theory = string.Join(
                            "\n\n",
                            (block.Notes ?? []).Select(NormalizeNfc).Where(n => !string.IsNullOrWhiteSpace(n)));

                        var examples = string.Join(
                            "\n",
                            (block.Examples ?? [])
                                .Where(row => row.Count > 0)
                                .Select(FormatExampleRow)
                                .Where(line => !string.IsNullOrWhiteSpace(line)));

                        lessons.Add(new ImportedLessonInput(
                            $"{AdapterName}:unit-{entry.Number:00}:block-{lessonPosition:00}",
                            $"u{entry.Number:00}-lesson-{lessonPosition:00}",
                            Truncate(title, ValidationLimits.TitleMaxLength),
                            NormalizeNfc(entry.Place ?? string.Empty),
                            theory,
                            examples,
                            lessonPosition));
                        lessonPosition++;
                    }
                }
            }

            if (lessons.Count == 0)
            {
                lessons.Add(new ImportedLessonInput(
                    $"{AdapterName}:unit-{entry.Number:00}:intro",
                    $"u{entry.Number:00}-lesson-01",
                    Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
                    NormalizeNfc(entry.Place ?? string.Empty),
                    NormalizeNfc(entry.Intro ?? string.Empty),
                    string.Empty,
                    1));
            }

            modules.Add(new ImportedModuleInput(
                $"{AdapterName}:unit-{entry.Number:00}",
                Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
                Truncate(NormalizeNfc(entry.Intro ?? string.Empty), ValidationLimits.SummaryMaxLength),
                modulePosition++,
                lessons));
        }

        return
        [
            new ImportedCourseInput(
                $"{AdapterName}:course:{ImportConstants.DefaultStarterCourseSlug}",
                ImportConstants.DefaultStarterCourseSlug,
                targetLanguage.Trim().ToLowerInvariant(),
                DefaultLocales.Ukrainian,
                DefaultLocales.CefrScale,
                ImportConstants.DefaultStarterLevelCode,
                ImportConstants.DefaultStarterCourseTitle,
                ImportConstants.DefaultStarterCourseSummary,
                modules)
        ];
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

    private static string FormatExampleRow(IReadOnlyList<string> row)
    {
        var target = NormalizeNfc(row[0]);
        if (row.Count == 1)
        {
            return target;
        }

        var translation = NormalizeNfc(row[1]);
        if (row.Count >= 3 && !string.IsNullOrWhiteSpace(row[2]))
        {
            return $"{target} — {translation} [{NormalizeNfc(row[2])}]";
        }

        return $"{target} — {translation}";
    }

    private static string NormalizeNfc(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().Normalize(NormalizationForm.FormC);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd();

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

    private sealed class UnitDetailDocument
    {
        [JsonPropertyName("blocks")]
        public List<UnitBlockEntry>? Blocks { get; init; }
    }

    private sealed class UnitBlockEntry
    {
        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("notes")]
        public List<string>? Notes { get; init; }

        [JsonPropertyName("examples")]
        public List<List<string>>? Examples { get; init; }
    }
}
