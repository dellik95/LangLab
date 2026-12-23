using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsReader
{
    private sealed class CoursesManifestDocument
    {
        [JsonPropertyName("mediaLibraryImages")]
        public List<string>? MediaLibraryImages { get; init; }

        [JsonPropertyName("courses")]
        public List<ManifestCourseEntry>? Courses { get; init; }
    }

    private sealed class ManifestLocalizationEntry
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("summary")]
        public string? Summary { get; init; }

        [JsonPropertyName("program")]
        public string? Program { get; init; }
    }

    private sealed class ManifestCourseEntry
    {
        public List<string> ArchiveSourceKeys { get; init; } = [];

        [JsonPropertyName("sourceKey")]
        public string? SourceKey { get; init; }

        [JsonPropertyName("slug")]
        public string Slug { get; init; } = string.Empty;

        [JsonPropertyName("levelCode")]
        public string LevelCode { get; init; } = "A1";

        [JsonPropertyName("levelScale")]
        public string? LevelScale { get; init; }

        [JsonPropertyName("instructionLocale")]
        public string? InstructionLocale { get; init; }

        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("summary")]
        public string Summary { get; init; } = string.Empty;

        [JsonPropertyName("coverUrl")]
        public string? CoverUrl { get; init; }

        [JsonPropertyName("program")]
        public string? Program { get; init; }

        [JsonPropertyName("localizations")]
        public Dictionary<string, ManifestLocalizationEntry>? Localizations { get; init; }

        [JsonPropertyName("modules")]
        public List<ManifestModuleEntry>? Modules { get; init; }
    }

    private sealed class ManifestModuleEntry
    {
        [JsonPropertyName("key")]
        public string Key { get; init; } = string.Empty;

        [JsonPropertyName("sourceKey")]
        public string? SourceKey { get; init; }

        [JsonPropertyName("position")]
        public int? Position { get; init; }

        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("summary")]
        public string Summary { get; init; } = string.Empty;

        [JsonPropertyName("localizations")]
        public Dictionary<string, ManifestLocalizationEntry>? Localizations { get; init; }

        [JsonPropertyName("lessons")]
        public List<ManifestLessonEntry>? Lessons { get; init; }
    }

    private sealed class ManifestLessonEntry
    {
        [JsonPropertyName("number")]
        public int? Number { get; init; }

        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("sourceKey")]
        public string? SourceKey { get; init; }

        [JsonPropertyName("slug")]
        public string? Slug { get; init; }

        [JsonPropertyName("courseDocId")]
        public string? CourseDocId { get; init; }

        [JsonPropertyName("file")]
        public string? File { get; init; }

        [JsonPropertyName("localizedFiles")]
        public Dictionary<string, string>? LocalizedFiles { get; init; }

        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("summary")]
        public string? Summary { get; init; }

        [JsonPropertyName("place")]
        public string? Place { get; init; }

        [JsonPropertyName("heroImage")]
        public string? HeroImage { get; init; }

        [JsonPropertyName("isDemoPreview")]
        public bool IsDemoPreview { get; init; }

        [JsonPropertyName("localizations")]
        public Dictionary<string, ManifestLocalizationEntry>? Localizations { get; init; }
    }
}
