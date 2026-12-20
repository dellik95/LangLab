using System.Globalization;
using System.Text.Json;

namespace LangLab.Content.Application.Progress;

/// <summary>Validate the trainer slots rendered by prepareHandbook, including offline attempts in another locale.</summary>
internal readonly record struct HandbookGames(int Pairs, int Sentences)
{
    private const int MinPairs = 3;
    private const int MaxPairs = 5;
    private const int MaxTargetLength = 42;
    private const int MaxTranslationLength = 54;
    private const int MaxSentences = 3;
    private const int MinWords = 3;
    private const int MaxWords = 7;
    private const int MaxCards = 14;
    private const int LetterFallbackThreshold = 6;

    internal static IEnumerable<HandbookGames> PublishedVariants(JsonElement content)
    {
        yield return From(content, default);
        if (Property(content, "localizations") is not { ValueKind: JsonValueKind.Object } variants) yield break;
        foreach (var variant in variants.EnumerateObject())
            if (variant.Value.ValueKind == JsonValueKind.Object)
                yield return From(content, variant.Value);
    }

    internal bool MatchesCompleted(JsonElement answers)
    {
        if (Pairs < MinPairs || answers.EnumerateObject().Count() != Pairs) return false;
        for (var id = 1; id <= Pairs; id++)
            if (!answers.TryGetProperty(id.ToString(CultureInfo.InvariantCulture), out var answer) ||
                answer.ValueKind != JsonValueKind.Number || !answer.TryGetInt32(out var pair) || pair != id)
                return false;
        return true;
    }

    internal bool SentencesCompleted(JsonElement answers)
    {
        if (Sentences == 0 || answers.EnumerateObject().Count() != Sentences) return false;
        for (var index = 0; index < Sentences; index++)
            if (!answers.TryGetProperty(index.ToString(CultureInfo.InvariantCulture), out var answer) ||
                Property(answer, "solved").ValueKind != JsonValueKind.True)
                return false;
        return true;
    }

    private static HandbookGames From(JsonElement content, JsonElement overlay)
    {
        var sections = Items(overlay, "sections").ToArray();
        if (sections.Length == 0) sections = Items(content, "sections").ToArray();
        var lists = Property(overlay, "reviewLists").ValueKind == JsonValueKind.Array ? overlay : content;
        var practice = Property(overlay, "practice");
        if (practice.ValueKind == JsonValueKind.Undefined) practice = Property(content, "practice");

        var cards = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void AddCards(IEnumerable<JsonElement> items, string target, string translation)
        {
            foreach (var item in items)
            {
                if (cards.Count >= MaxCards) break;
                if (Text(item, target) is { Length: > 0 } term && Text(item, translation) is { Length: > 0 } meaning)
                    cards.TryAdd(term, meaning);
            }
        }

        AddCards(sections.SelectMany(s => Items(s, "blocks")).SelectMany(b => Items(b, "examples")), "target", "translation");
        AddCards(Items(lists, "reviewLists").SelectMany(l => Items(l, "items")), "term", "meaning");
        if (cards.Count < LetterFallbackThreshold)
        {
            var alphabet = sections.FirstOrDefault(s => Items(s, "letters").Any());
            AddCards(Items(alphabet, "letters"), "word", "translation");
        }

        var pairs = cards.Count(c => c.Key.Length <= MaxTargetLength && c.Value.Length <= MaxTranslationLength);
        var sentences = Items(practice, "translations").Where(t => Text(t, "prompt") is { Length: > 0 })
            .Select(t => Text(t, "solution")).OfType<string>().Concat(cards.Keys)
            .Where(s => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length is >= MinWords and <= MaxWords)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxSentences).Count();
        return new(Math.Min(pairs, MaxPairs), sentences);
    }

    private static JsonElement Property(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : default;

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        Property(parent, name) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];

    private static string? Text(JsonElement parent, string name) =>
        Property(parent, name) is { ValueKind: JsonValueKind.String } text ? text.GetString()?.Trim() : null;
}
