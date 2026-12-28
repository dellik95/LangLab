using LangLab.BuildingBlocks.Domain.Constants;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Content.Domain.Authoring;

public static class LessonBlockKinds
{
    public const string Theory = "theory";
    public const string Vocabulary = "vocabulary";
    public const string GrammarTable = "grammar-table";
    public const string Dialogue = "dialogue";
    public const string Callout = "callout";
    public const string Media = "media";
    public const string Pronunciation = "pronunciation";
    public const string Alphabet = "alphabet";
    public const string Games = "games";
    public const string Practice = "practice";
    public const string Quiz = "quiz";
    public const string ReviewList = "review-list";
    public const string Mission = "mission";
    public const string TrueFalse = "true-false";
    public const string Categorize = "categorize";
    public const string Listening = "listening";
    public const string Accordion = "accordion";
    public const string Divider = "divider";
    public const string Custom = "custom";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Theory,
        Vocabulary,
        GrammarTable,
        Dialogue,
        Callout,
        Media,
        Pronunciation,
        Alphabet,
        Games,
        Practice,
        Quiz,
        ReviewList,
        Mission,
        TrueFalse,
        Categorize,
        Listening,
        Accordion,
        Divider,
        Custom
    };
}

public static class TargetAudiences
{
    public const string Kids = "kids";
    public const string Teens = "teens";
    public const string Adults = "adults";
    public const string Business = "business";

    public static string Normalize(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        Kids => Kids,
        Teens => Teens,
        Business => Business,
        _ => Adults
    };
}

public static class PedagogicalStyles
{
    public const string Playful = "playful";
    public const string Practical = "practical";
    public const string Academic = "academic";
    public const string TravelCulture = "travel-culture";

    public static string Normalize(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        Playful => Playful,
        Academic => Academic,
        TravelCulture => TravelCulture,
        _ => Practical
    };
}

/// <summary>
/// Rich domain entity representing a reusable custom lesson block template created by authors
/// in the Visual CMS Block Studio (can be global or scoped to a target language).
/// </summary>
public sealed class CustomBlockTemplate : Entity<Guid>
{
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Category { get; private set; } = LessonBlockKinds.Custom;
    public string IconName { get; private set; } = "layers";
    public string? TargetLanguage { get; private set; }
    public string BlockJson { get; private set; } = "{}";
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private CustomBlockTemplate() { }

    public static CustomBlockTemplate Create(
        string name,
        string? description,
        string? category,
        string? iconName,
        string? targetLanguage,
        string blockJson,
        Guid? createdBy,
        DateTimeOffset nowUtc)
    {
        var cleanName = (name ?? string.Empty).Trim();
        if (cleanName.Length is < 2 or > 120)
        {
            throw new ArgumentException("Template name must be between 2 and 120 characters.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(blockJson))
        {
            throw new ArgumentException("Template blockJson must not be empty.", nameof(blockJson));
        }

        var normalizedCat = string.IsNullOrWhiteSpace(category)
            ? LessonBlockKinds.Custom
            : category.Trim().ToLowerInvariant();
        if (!LessonBlockKinds.Allowed.Contains(normalizedCat))
        {
            normalizedCat = LessonBlockKinds.Custom;
        }

        return new CustomBlockTemplate
        {
            Id = Guid.CreateVersion7(),
            Name = cleanName,
            Description = (description ?? string.Empty).Trim(),
            Category = normalizedCat,
            IconName = string.IsNullOrWhiteSpace(iconName) ? "layers" : iconName.Trim().ToLowerInvariant(),
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? null : targetLanguage.Trim().ToLowerInvariant(),
            BlockJson = blockJson.Trim(),
            CreatedBy = createdBy,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
    }

    public void Update(
        string name,
        string? description,
        string? category,
        string? iconName,
        string blockJson,
        DateTimeOffset nowUtc)
    {
        var cleanName = (name ?? string.Empty).Trim();
        if (cleanName.Length is < 2 or > 120)
        {
            throw new ArgumentException("Template name must be between 2 and 120 characters.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(blockJson))
        {
            throw new ArgumentException("Template blockJson must not be empty.", nameof(blockJson));
        }

        Name = cleanName;
        Description = (description ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(category) && LessonBlockKinds.Allowed.Contains(category.Trim()))
        {
            Category = category.Trim().ToLowerInvariant();
        }
        if (!string.IsNullOrWhiteSpace(iconName))
        {
            IconName = iconName.Trim().ToLowerInvariant();
        }
        BlockJson = blockJson.Trim();
        UpdatedAtUtc = nowUtc;
    }
}

/// <summary>
/// Rich domain Value Object representing extracted source material from uploaded presentations,
/// documents, PDFs, or notes prior to AI Course Blueprint synthesis.
/// </summary>
public sealed record SourceDocumentExtraction(
    string FileName,
    string SourceFormat,
    int UnitCount,
    string UnitLabel,
    string ExtractedText,
    int CharacterCount,
    bool WasTruncated,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Rich domain Value Object enforcing invariants on a Course Blueprint before atomic CMS commit.
/// </summary>
public sealed partial record CourseBlueprint
{

    public string Title { get; }
    public string Slug { get; }
    public string Summary { get; }
    public string TargetLanguage { get; }
    public string InstructionLocale { get; }
    public string LevelCode { get; }
    public string TargetAudience { get; }
    public string PedagogicalStyle { get; }
    public IReadOnlyList<BlueprintModule> Modules { get; }

    private CourseBlueprint(
        string title,
        string slug,
        string summary,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string targetAudience,
        string pedagogicalStyle,
        IReadOnlyList<BlueprintModule> modules)
    {
        Title = title;
        Slug = slug;
        Summary = summary;
        TargetLanguage = targetLanguage;
        InstructionLocale = instructionLocale;
        LevelCode = levelCode;
        TargetAudience = targetAudience;
        PedagogicalStyle = pedagogicalStyle;
        Modules = modules;
    }

    public static CourseBlueprint Create(
        string title,
        string? slug,
        string summary,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string? targetAudience,
        string? pedagogicalStyle,
        IReadOnlyList<BlueprintModule> modules)
    {
        var cleanTitle = (title ?? string.Empty).Trim();
        if (cleanTitle.Length is < 2 or > 180)
        {
            throw new ArgumentException("Course title must be between 2 and 180 characters.", nameof(title));
        }

        if (modules.Count == 0)
        {
            throw new ArgumentException("Course blueprint must contain at least one module.", nameof(modules));
        }

        var normalizedLang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        var normalizedLocale = string.Equals(instructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
        var normalizedLevel = NormalizeCefr(levelCode);
        var normalizedSlug = BuildSafeSlug(string.IsNullOrWhiteSpace(slug) ? cleanTitle : slug);

        return new CourseBlueprint(
            cleanTitle,
            normalizedSlug,
            (summary ?? string.Empty).Trim(),
            normalizedLang,
            normalizedLocale,
            normalizedLevel,
            TargetAudiences.Normalize(targetAudience),
            PedagogicalStyles.Normalize(pedagogicalStyle),
            modules);
    }

    private static string NormalizeCefr(string? raw) =>
        ProficiencyLevels.IsCefr(raw?.Trim()) ? raw!.Trim().ToUpperInvariant() : ProficiencyLevels.Cefr[0];

    public static string BuildSafeSlug(string input)
    {
        var lower = input.Trim().ToLowerInvariant();
        var slug = NonAlphaNumRegex().Replace(lower, "-").Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = $"course-{Guid.CreateVersion7().ToString("N")[..8]}";
        }

        return slug.Length > 80 ? slug[..80].TrimEnd('-') : slug;
    }

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonAlphaNumRegex();
}

public sealed record BlueprintModule(
    string Title,
    string Summary,
    IReadOnlyList<BlueprintLesson> Lessons);

public sealed record BlueprintLesson(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText);
