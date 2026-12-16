using System.Text.Json;

namespace LangLab.Content.Application.Vocabulary.Lookup;

internal static class HandbookLookup
{
    internal sealed record Card(string Translation, string? Ipa);

    // Keep the order used by handbookFlashcards. Do not search quiz solutions or other locales.
    internal static Card? Find(PublishedLookupLesson published, string term, string locale)
    {
        if (string.IsNullOrWhiteSpace(published.Lesson.ContentJson)) return null;
        try
        {
            using var document = JsonDocument.Parse(published.Lesson.ContentJson);
            var root = document.RootElement;
            if (Text(root, "schema") != "langlab.handbook.v1") return null;
            var localized = Property(Property(root, "localizations"), locale);
            var content = localized.ValueKind == JsonValueKind.Object ? localized
                : locale.Equals(published.InstructionLocale, StringComparison.OrdinalIgnoreCase) ? root : default;

            var sections = Items(content, "sections");
            return Match(sections.SelectMany(s => Items(s, "blocks")).SelectMany(b => Items(b, "examples")), "target", "translation")
                ?? Match(Items(content, "reviewLists").SelectMany(l => Items(l, "items")), "term", "meaning")
                ?? Match(sections.SelectMany(s => Items(s, "letters")), "word", "translation");
        }
        catch (JsonException)
        {
            // Legacy free-form lessons still have dictionary lookup.
            return null;
        }

        Card? Match(IEnumerable<JsonElement> items, string source, string destination)
        {
            foreach (var item in items)
            {
                if (term.Equals(Text(item, source), StringComparison.OrdinalIgnoreCase)
                    && Text(item, destination) is { Length: > 0 } translation)
                    return new Card(translation, Text(item, "ipa"));
            }
            return null;
        }
    }

    private static JsonElement Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString()?.Trim() : null;

    private static IEnumerable<JsonElement> Items(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];
}
