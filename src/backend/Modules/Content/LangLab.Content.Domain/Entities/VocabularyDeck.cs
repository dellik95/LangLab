using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Domain.Entities;

public sealed class VocabularyDeck : Entity<Guid>, ILanguageScoped
{
    private static readonly HashSet<string> AllowedColors = new(StringComparer.OrdinalIgnoreCase)
    {
        "primary", "warm", "sky", "success", "rose", "violet"
    };

    private readonly List<VocabularyDeckItem> _items = [];

    private VocabularyDeck() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Icon { get; private set; } = "book-open";
    public string Color { get; private set; } = "primary";
    public bool IsPinned { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<VocabularyDeckItem> Items => _items;

    public static Outcome<VocabularyDeck> Create(
        Guid userId,
        LanguageCode targetLanguage,
        string title,
        string? description,
        string? icon,
        string? color,
        DateTimeOffset nowUtc)
    {
        var trimmedTitle = title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > VocabularyLimits.DeckTitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("title", "Study module title is required.");
        }

        var trimmedDescription = (description ?? string.Empty).Trim();
        if (trimmedDescription.Length > VocabularyLimits.DeckDescriptionMaxLength)
        {
            trimmedDescription = trimmedDescription[..VocabularyLimits.DeckDescriptionMaxLength];
        }

        var normalizedIcon = NormalizeIcon(icon);
        var normalizedColor = NormalizeColor(color);

        return new VocabularyDeck
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TargetLanguage = targetLanguage,
            Title = trimmedTitle,
            Description = trimmedDescription,
            Icon = normalizedIcon,
            Color = normalizedColor,
            IsPinned = false,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
    }

    public Outcome<VocabularyDeck> Update(
        string? title,
        string? description,
        string? icon,
        string? color,
        bool? isPinned,
        DateTimeOffset nowUtc)
    {
        if (title is not null)
        {
            var trimmed = title.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > VocabularyLimits.DeckTitleMaxLength)
            {
                return (DomainFailure)ValidationFailure.ForField("title", "Study module title is required.");
            }

            Title = trimmed;
        }

        if (description is not null)
        {
            var trimmedDesc = description.Trim();
            Description = trimmedDesc.Length > VocabularyLimits.DeckDescriptionMaxLength
                ? trimmedDesc[..VocabularyLimits.DeckDescriptionMaxLength]
                : trimmedDesc;
        }

        if (!string.IsNullOrWhiteSpace(icon))
        {
            Icon = NormalizeIcon(icon);
        }

        if (!string.IsNullOrWhiteSpace(color))
        {
            Color = NormalizeColor(color);
        }

        if (isPinned.HasValue)
        {
            IsPinned = isPinned.Value;
        }

        UpdatedAtUtc = nowUtc;
        return this;
    }

    public bool AddWord(Guid userWordId, DateTimeOffset nowUtc)
    {
        if (_items.Any(i => i.UserWordId == userWordId))
        {
            return false;
        }

        var nextPosition = _items.Count == 0 ? 1 : _items.Max(i => i.Position) + 1;
        _items.Add(VocabularyDeckItem.Create(Id, userWordId, nextPosition, nowUtc));
        UpdatedAtUtc = nowUtc;
        return true;
    }

    public bool RemoveWord(Guid userWordId, DateTimeOffset nowUtc)
    {
        var item = _items.FirstOrDefault(i => i.UserWordId == userWordId);
        if (item is null)
        {
            return false;
        }

        _items.Remove(item);
        UpdatedAtUtc = nowUtc;
        return true;
    }

    private static string NormalizeIcon(string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon))
        {
            return "book-open";
        }

        var trimmed = icon.Trim().ToLowerInvariant();
        return trimmed.Length > VocabularyLimits.DeckIconMaxLength
            ? trimmed[..VocabularyLimits.DeckIconMaxLength]
            : trimmed;
    }

    private static string NormalizeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return "primary";
        }

        var trimmed = color.Trim().ToLowerInvariant();
        return AllowedColors.Contains(trimmed) ? trimmed : "primary";
    }
}
