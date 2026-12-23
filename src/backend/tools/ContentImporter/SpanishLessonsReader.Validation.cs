using System.Text;
using System.Text.Json;
using LangLab.Content.Domain.Constants;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsReader
{
    private static T Parse<T>(string file, string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, ReadJsonOptions)
                ?? throw new InvalidDataException($"{file} $: empty document.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{file} {ex.Path}: {ex.Message}", ex);
        }
    }

    private static void ValidateManifest(CoursesManifestDocument manifest, string root)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Check(bool valid, string path)
        {
            if (!valid) throw new InvalidDataException($"{CoursesManifestFileName} {path}: missing, invalid or duplicate value.");
        }

        Check(manifest.Courses is { Count: > 0 }, "$.courses");
        foreach (var (mi, imageUrl) in (manifest.MediaLibraryImages ?? []).Index())
            ValidateMedia(root, imageUrl, $"{CoursesManifestFileName} $.mediaLibraryImages[{mi}]");
        foreach (var (ci, course) in manifest.Courses!.Index())
        {
            var cp = $"$.courses[{ci}]";
            Check(course is { Modules.Count: > 0 } && !string.IsNullOrWhiteSpace(course.Slug), cp);
            Check(!string.IsNullOrWhiteSpace(course!.Title), cp + ".title");
            Check(keys.Add(course.SourceKey?.Trim() ?? course.Slug), cp + ".sourceKey");
            foreach (var (index, key) in course.ArchiveSourceKeys.Index())
                Check(!string.IsNullOrWhiteSpace(key) && keys.Add(key.Trim()), $"{cp}.archiveSourceKeys[{index}]");
            ValidateMedia(root, course.CoverUrl, CoursesManifestFileName + " " + cp + ".coverUrl");
            if (course.InstructionLocale != null) Check(IsLocale(course.InstructionLocale), cp + ".instructionLocale");
            var locales = course.Localizations?.Keys.ToArray() ?? [];
            Check(locales.Distinct(StringComparer.OrdinalIgnoreCase).Count() == locales.Length, cp + ".localizations");
            foreach (var locale in locales)
                Check(IsLocale(locale) && !string.IsNullOrWhiteSpace(course.Localizations![locale]?.Title), cp + ".localizations." + locale);
            foreach (var (mi, module) in course.Modules!.Index())
            {
                var mp = $"{cp}.modules[{mi}]";
                Check(module is { Lessons.Count: > 0 }, mp + ".lessons");
                Check(!string.IsNullOrWhiteSpace(module!.Title), mp + ".title");
                Check(!string.IsNullOrWhiteSpace(module.SourceKey ?? module.Key) &&
                    keys.Add(module.SourceKey?.Trim() ?? module.Key), mp + ".sourceKey");
                foreach (var locale in locales)
                    Check(!string.IsNullOrWhiteSpace(module.Localizations?.GetValueOrDefault(locale)?.Title), mp + ".localizations." + locale);
                foreach (var (li, lesson) in module.Lessons!.Index())
                {
                    var lp = $"{mp}.lessons[{li}]";
                    Check(lesson != null && !string.IsNullOrWhiteSpace(lesson.Title), lp);
                    if (lesson!.SourceKey != null) Check(keys.Add(lesson.SourceKey.Trim()), lp + ".sourceKey");
                    if (lesson.Id != null) Check(ids.Add(lesson.Id), lp + ".id");
                    if (lesson.File != null) Check(files.Add(lesson.File.Trim()), lp + ".file");
                    ValidateMedia(root, lesson.HeroImage, CoursesManifestFileName + " " + lp + ".heroImage");
                    foreach (var locale in locales.Union(lesson.Localizations?.Keys.AsEnumerable() ?? [])
                                 .Union(lesson.LocalizedFiles?.Keys.AsEnumerable() ?? []))
                    {
                        Check(IsLocale(locale) && !string.IsNullOrWhiteSpace(lesson.Localizations?.GetValueOrDefault(locale)?.Title),
                            lp + ".localizations." + locale);
                        var file = lesson.LocalizedFiles?.GetValueOrDefault(locale);
                        Check(!string.IsNullOrWhiteSpace(file) && files.Add(file.Trim()), lp + ".localizedFiles." + locale);
                    }
                }
            }
        }
    }

    private static bool IsLocale(string value) =>
        System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.AllCultures)
            .Any(c => c.Name.Length > 0 && c.Name.Equals(value, StringComparison.OrdinalIgnoreCase));

    private static string ResolveRequiredFile(string root, string? relative, string field)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) ||
            relative.Contains(':') || relative.Split('/', '\\').Any(part => part is ".." or "." or ""))
            throw new InvalidDataException($"{field}: invalid path '{relative}'.");
        if (Directory.Exists(root) && File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException($"{field}: linked source directory.");
        var path = root;
        foreach (var part in relative.Split('/', '\\'))
        {
            path = Path.Combine(path, part);
            if ((File.Exists(path) || Directory.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException($"{field}: linked path '{relative}'.");
        }
        if (!File.Exists(path)) throw new InvalidDataException($"{field}: missing file '{relative}'.");
        return path;
    }

    private static void ValidateMedia(string source, string? raw, string field)
    {
        if (raw is null) return;
        if (raw.Contains(':') && !raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            && !raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{field}: invalid asset URI.");
        var url = NormalizeMediaUrl(raw);
        if (url == null || url.StartsWith("//", StringComparison.Ordinal) || url.Contains('\\') || url.Contains("..", StringComparison.Ordinal))
            throw new InvalidDataException($"{field}: invalid asset '{raw}'.");
        if (!url.StartsWith('/'))
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var remote) && remote.Scheme is "http" or "https") return;
            throw new InvalidDataException($"{field}: invalid asset '{raw}'.");
        }
        var assets = Path.Combine(source, "public");
        if (!Directory.Exists(assets))
        {
            for (var dir = new DirectoryInfo(source); dir != null; dir = dir.Parent)
            {
                if (!File.Exists(Path.Combine(dir.FullName, "backend", "LangLab.slnx"))) continue;
                assets = Path.Combine(dir.FullName, "frontend", "langlab-web", "public");
                break;
            }
        }
        ResolveRequiredFile(assets, url.TrimStart('/'), field);
    }

    private static async Task<UnitDetailDocument> ReadUnitAsync(string path, string unitsDir, CancellationToken ct)
    {
        var unit = Parse<UnitDetailDocument>(path, await File.ReadAllTextAsync(path, Encoding.UTF8, ct));
        void Require(bool valid, string field)
        {
            if (!valid) throw new InvalidDataException($"{path} $.{field}: invalid or missing value.");
        }

        Require(unit.Schema is null or ImportConstants.HandbookSchemaVersion, "schema");
        var root = Path.GetDirectoryName(unitsDir)!;
        ValidateMedia(root, unit.HeroImage ?? unit.Image, $"{path} $.heroImage");
        Require(unit.Blocks is { Count: > 0 }, "blocks");
        foreach (var (i, block) in unit.Blocks!.Index())
        {
            var field = $"blocks[{i}]";
            Require(!string.IsNullOrWhiteSpace(block?.Title), field + ".title");
            Require(block!.Kind is null or "theory" or "grammar-table" or "dialogue" or "vocabulary"
                or "pronunciation" or "culture" or "alphabet", field + ".kind");
            Require(block.Notes?.All(n => !string.IsNullOrWhiteSpace(n)) != false, field + ".notes");
            Require(block.Callout == null || !string.IsNullOrWhiteSpace(block.Callout.Body), field + ".callout.body");
            foreach (var (j, table) in (block.Tables ?? []).Index())
            {
                Require(table?.Headers is { Count: > 0 } && !table.Headers.Any(string.IsNullOrWhiteSpace),
                    $"{field}.tables[{j}].headers");
                Require(table!.Rows is { Count: > 0 } && table.Rows.All(row =>
                    row?.Count == table.Headers!.Count && !row.Any(cell => cell == null)), $"{field}.tables[{j}].rows");
            }
            Require(block.Dialogue?.All(d => !string.IsNullOrWhiteSpace(d?.Target) &&
                !string.IsNullOrWhiteSpace(d.Translation)) != false, field + ".dialogue");
            Require(block.Notes is { Count: > 0 } || block.Dialogue is { Count: > 0 } || block.Examples is { Count: > 0 }
                || block.Tables is { Count: > 0 } || block.Callout != null || block.Media != null, field);
            Require(block.Examples?.All(e => e is { Count: >= 2 } && !string.IsNullOrWhiteSpace(e[0])
                && !string.IsNullOrWhiteSpace(e[1])) != false, field + ".examples");
            if (block.Media != null)
            {
                Require(block.Media.MediaKind is "image" or "video" or "audio" && !string.IsNullOrWhiteSpace(block.Media.Url), field + ".media");
                ValidateMedia(root, block.Media.Url, $"{path} $.{field}.media.url");
            }
        }
        foreach (var (i, q) in (unit.Questions ?? []).Index())
        {
            Require(!string.IsNullOrWhiteSpace(q?.Prompt) && q.Options is { Count: >= ExerciseLimits.MinOptionsCount and <= ExerciseLimits.MaxOptionsCount }
                && !q.Options.Any(string.IsNullOrWhiteSpace), $"questions[{i}]");
            Require(q!.Answer >= 0 && q.Answer < q.Options!.Count, $"questions[{i}].answer");
        }
        foreach (var (i, gap) in (unit.Practice?.Gaps ?? []).Index())
            Require(gap?.Prompt?.Contains("___", StringComparison.Ordinal) == true && !string.IsNullOrWhiteSpace(gap.Solution), $"practice.gaps[{i}]");
        foreach (var (i, item) in (unit.Practice?.Translations ?? []).Index())
            Require(!string.IsNullOrWhiteSpace(item?.Prompt) && !string.IsNullOrWhiteSpace(item.Solution), $"practice.translations[{i}]");
        return unit;
    }

    private static void ValidateTranslation(UnitDetailDocument source, UnitDetailDocument translated, string file)
    {
        static bool SameTasks(List<PromptSolutionEntry>? left, List<PromptSolutionEntry>? right) =>
            (left ?? []).Select(x => NormalizeNfc(x.Solution).Trim())
                .SequenceEqual((right ?? []).Select(x => NormalizeNfc(x.Solution).Trim()), StringComparer.OrdinalIgnoreCase);

        if (source.Id != translated.Id || !source.Blocks!.Select(b => b.Kind).SequenceEqual(translated.Blocks!.Select(b => b.Kind)) ||
            !(source.Questions ?? []).Select(q => (q.Answer, q.Options!.Count))
                .SequenceEqual((translated.Questions ?? []).Select(q => (q.Answer, q.Options!.Count))) ||
            !SameTasks(source.Practice?.Translations, translated.Practice?.Translations) ||
            !SameTasks(source.Practice?.Gaps, translated.Practice?.Gaps))
            throw new InvalidDataException($"{file} $: localized lesson structure differs from source.");
    }
}
