using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Application.Features.Curriculum.Import;

namespace LangLab.ContentImporter;

internal sealed class PackageImages
{
    private readonly Dictionary<string, ImportImage> images = new(StringComparer.OrdinalIgnoreCase);
    public List<MediaAsset> Additions { get; } = [];
    public HashSet<Guid> LibraryImageIds { get; } = [];

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".webp", ".jpg", ".jpeg", ".png"
    };

    private static readonly JsonSerializerOptions WriteJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task<IReadOnlyList<ImportedCourseInput>> BindAsync(IContentImportRepository repository,
        IReadOnlyList<ImportedCourseInput> courses, string sourcePath, string targetLanguage, DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var imagesRoot = ResolveImagesRoot(sourcePath);
        if (imagesRoot is null || courses.Count == 0) return courses;
        var lang = targetLanguage.Trim().ToLowerInvariant();
        var requested = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var libraryUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var course in courses)
        {
            if (course.CoverUrl is not null) requested.Add(course.CoverUrl.Trim());
            foreach (var libraryUrl in course.LibraryImageUrls)
            {
                var trimmed = libraryUrl.Trim();
                if (trimmed.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
                {
                    requested.Add(trimmed);
                    libraryUrls.Add(trimmed);
                }
            }
            foreach (var lesson in course.Modules.SelectMany(x => x.Lessons))
                if (lesson.ContentJson is { } content && content.Contains("/images/", StringComparison.OrdinalIgnoreCase))
                    CollectUrls(JsonNode.Parse(content), requested);
        }

        requested.RemoveWhere(url => !url.StartsWith("/images/", StringComparison.OrdinalIgnoreCase));
        if (requested.Count == 0) return courses;
        var existing = await repository.FindImagesAsync(lang, cancellationToken);
        var byHash = existing.DistinctBy(x => x.Sha256, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Sha256, StringComparer.OrdinalIgnoreCase);
        var search = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var filePath in Directory.EnumerateFiles(imagesRoot, "*", search)
            .Where(f => SupportedExtensions.Contains(Path.GetExtension(f))).Order(StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(imagesRoot, filePath).Replace('\\', '/');
            var url = $"/images/{relative}";
            if (!requested.Contains(url)) continue;
            var fileName = Path.GetFileName(filePath);
            var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
            var scan = MagicByteMediaScanner.Scan(bytes, fileName, null);
            if (!scan.IsSafe || scan.Kind != MediaAssetKind.Image)
                throw new InvalidDataException($"Invalid package image '{relative}'.");
            if (!byHash.TryGetValue(scan.Sha256, out var image))
            {
                var id = Guid.CreateVersion7();
                var asset = MediaAsset.Create(id, $"seed/images/{lang}/{scan.Sha256}", $"/api/media/{id}", fileName,
                    scan.DetectedMimeType, bytes.LongLength, scan.Sha256, MediaAssetKind.Image, BuildAltText(relative),
                    lang, null, null, MediaScanStatus.Clean, null, nowUtc, Convert.ToBase64String(bytes));
                Additions.Add(asset);
                image = new(id, scan.Sha256, asset.PublicUrl);
                byHash.Add(scan.Sha256, image);
            }
            images[url] = image;
            if (libraryUrls.Contains(url)) LibraryImageIds.Add(image.Id);
        }
        return courses.Select(BindCourse).ToArray();
    }

    private ImportedCourseInput BindCourse(ImportedCourseInput course)
    {
        var cover = images.GetValueOrDefault(course.CoverUrl?.Trim() ?? string.Empty);
        return course with
        {
            CoverAssetId = cover?.Id,
            CoverUrl = cover?.PublicUrl ?? course.CoverUrl,
            Modules = course.Modules.Select(module => module with
            {
                Lessons = module.Lessons.Select(BindLesson).ToArray()
            }).ToArray()
        };
    }

    private static void CollectUrls(JsonNode? node, HashSet<string> urls)
    {
        if (node is JsonArray array)
            foreach (var child in array) CollectUrls(child, urls);
        if (node is not JsonObject obj) return;
        foreach (var (key, value) in obj)
        {
            if (IsImageKey(key) && value is JsonValue scalar && scalar.TryGetValue<string>(out var url))
                urls.Add(url.Trim());
            else CollectUrls(value, urls);
        }
    }

    private static bool IsImageKey(string key) =>
        key.Equals("url", StringComparison.OrdinalIgnoreCase) || key.Equals("heroImageUrl", StringComparison.OrdinalIgnoreCase);

    private ImportedLessonInput BindLesson(ImportedLessonInput lesson)
    {
        if (lesson.ContentJson is not { } json || !json.Contains("/images/", StringComparison.OrdinalIgnoreCase)
            || JsonNode.Parse(json) is not { } root) return lesson;

        var ids = new HashSet<Guid>();
        return RewriteNode(root, ids)
            ? lesson with { ContentJson = root.ToJsonString(WriteJsonOptions), ImageIds = ids }
            : lesson;
    }

    private bool RewriteNode(JsonNode node, HashSet<Guid> ids)
    {
        var changed = false;
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(kv => kv.Key).ToList())
                {
                    var child = obj[key];
                    if (child is null)
                    {
                        continue;
                    }

                    if (IsImageKey(key) &&
                        child is JsonValue val &&
                        val.TryGetValue<string>(out var rawUrl) &&
                        !string.IsNullOrWhiteSpace(rawUrl) &&
                        images.TryGetValue(rawUrl.Trim(), out var asset))
                    {
                        obj[key] = asset.PublicUrl;
                        ids.Add(asset.Id);
                        changed = true;
                    }
                    else
                    {
                        changed |= RewriteNode(child, ids);
                    }
                }
                break;

            case JsonArray arr:
                foreach (var item in arr)
                {
                    if (item is not null)
                    {
                        changed |= RewriteNode(item, ids);
                    }
                }
                break;
        }

        return changed;
    }

    private static string? ResolveImagesRoot(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) return null;
        var containerImages = Path.Combine(sourcePath, "public", "images");
        if (Directory.Exists(containerImages))
        {
            return containerImages;
        }

        for (var dir = new DirectoryInfo(Path.GetFullPath(sourcePath)); dir is not null; dir = dir.Parent)
        {
            if (!File.Exists(Path.Combine(dir.FullName, "backend", "LangLab.slnx")))
            {
                continue;
            }

            var localImages = Path.Combine(dir.FullName, "frontend", "langlab-web", "public", "images");
            if (Directory.Exists(localImages))
            {
                return localImages;
            }

            break;
        }

        return null;
    }

    private static string BuildAltText(string relPosixPath)
    {
        var withoutExt = Path.ChangeExtension(relPosixPath, null) ?? relPosixPath;
        var parts = withoutExt.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var category = parts.Length > 1 ? parts[0] : "brand";
        var slug = parts[^1].Replace('-', ' ').Replace('_', ' ');
        var title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(slug);
        return category switch
        {
            "cities" => $"{title}, Spain — city hero illustration",
            "lessons" => $"{title} — Spanish lesson illustration",
            _ => $"{title} — LangLab visual asset"
        };
    }
}
