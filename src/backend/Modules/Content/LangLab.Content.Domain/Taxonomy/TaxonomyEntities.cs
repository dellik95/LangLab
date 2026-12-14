using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Content.Domain.Taxonomy;

public sealed partial class ContentCategory : Entity<Guid>
{
    public string Slug { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public int DisplayOrder { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentCategory() { }

    public static ContentCategory Create(string name, string? slug, string? description, int displayOrder, DateTimeOffset nowUtc)
    {
        var cleanName = (name ?? string.Empty).Trim();
        if (cleanName.Length is < 2 or > 80)
        {
            throw new ArgumentException("Category name must be between 2 and 80 characters.", nameof(name));
        }

        return new ContentCategory
        {
            Id = Guid.CreateVersion7(),
            Slug = NormalizeSlug(string.IsNullOrWhiteSpace(slug) ? cleanName : slug),
            Name = cleanName,
            Description = (description ?? string.Empty).Trim(),
            DisplayOrder = Math.Max(0, displayOrder),
            CreatedAtUtc = nowUtc
        };
    }

    public void Update(string name, string? description, int displayOrder)
    {
        var cleanName = (name ?? string.Empty).Trim();
        if (cleanName.Length is < 2 or > 80)
        {
            throw new ArgumentException("Category name must be between 2 and 80 characters.", nameof(name));
        }

        Name = cleanName;
        Description = (description ?? string.Empty).Trim();
        DisplayOrder = Math.Max(0, displayOrder);
    }

    public static string NormalizeSlug(string raw)
    {
        var s = NonSlugRegex().Replace(raw.Trim().ToLowerInvariant(), "-").Trim('-');
        if (string.IsNullOrWhiteSpace(s)) s = $"cat-{Guid.CreateVersion7().ToString("N")[..6]}";
        return s.Length > 64 ? s[..64].TrimEnd('-') : s;
    }

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonSlugRegex();
}

public sealed class ContentTag : Entity<Guid>
{
    public string Slug { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentTag() { }

    public static ContentTag Create(string name, string? slug, DateTimeOffset nowUtc)
    {
        var cleanName = (name ?? string.Empty).Trim();
        if (cleanName.Length is < 2 or > 60)
        {
            throw new ArgumentException("Tag name must be between 2 and 60 characters.", nameof(name));
        }

        return new ContentTag
        {
            Id = Guid.CreateVersion7(),
            Slug = ContentCategory.NormalizeSlug(string.IsNullOrWhiteSpace(slug) ? cleanName : slug),
            Name = cleanName,
            CreatedAtUtc = nowUtc
        };
    }
}

public sealed class ContentTagLink : Entity<Guid>
{
    public string EntityType { get; private set; } = "Course";
    public Guid EntityId { get; private set; }
    public Guid TagId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentTagLink() { }

    public static ContentTagLink Create(string entityType, Guid entityId, Guid tagId, DateTimeOffset nowUtc)
    {
        var normalizedType = NormalizeEntityType(entityType);
        return new ContentTagLink
        {
            Id = Guid.CreateVersion7(),
            EntityType = normalizedType,
            EntityId = entityId,
            TagId = tagId,
            CreatedAtUtc = nowUtc
        };
    }

    public static string NormalizeEntityType(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "lesson" => "Lesson",
        "module" => "Module",
        _ => "Course"
    };
}

public sealed class ContentCategoryLink : Entity<Guid>
{
    public Guid CourseId { get; private set; }
    public Guid CategoryId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentCategoryLink() { }

    public static ContentCategoryLink Create(Guid courseId, Guid categoryId, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        CourseId = courseId,
        CategoryId = categoryId,
        CreatedAtUtc = nowUtc
    };
}

/// <summary>
/// Stores instruction-language localizations (e.g., uk / en) for Course, Module, or Lesson metadata fields.
/// Empty or missing values fall back to the entity's base text cleanly (#85 [H02]).
/// </summary>
public sealed class LocalizedText : Entity<Guid>
{
    public string EntityType { get; private set; } = "Course";
    public Guid EntityId { get; private set; }
    public string Field { get; private set; } = "title";
    public string Locale { get; private set; } = "en";
    public string Value { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private LocalizedText() { }

    public static LocalizedText Create(
        string entityType,
        Guid entityId,
        string field,
        string locale,
        string value,
        DateTimeOffset nowUtc)
    {
        var cleanField = NormalizeField(field);
        var cleanLocale = NormalizeLocale(locale);
        return new LocalizedText
        {
            Id = Guid.CreateVersion7(),
            EntityType = ContentTagLink.NormalizeEntityType(entityType),
            EntityId = entityId,
            Field = cleanField,
            Locale = cleanLocale,
            Value = (value ?? string.Empty).Trim(),
            UpdatedAtUtc = nowUtc
        };
    }

    public void UpdateValue(string value, DateTimeOffset nowUtc)
    {
        Value = (value ?? string.Empty).Trim();
        UpdatedAtUtc = nowUtc;
    }

    public static string NormalizeField(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "summary" => "summary",
        "program" => "program",
        _ => "title"
    };

    public static string NormalizeLocale(string? raw) =>
        string.Equals((raw ?? string.Empty).Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
}
