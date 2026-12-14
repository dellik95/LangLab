namespace LangLab.BuildingBlocks.Domain.Learning;

/// <summary>
/// Strongly typed, extensible metadata for a learner's primary <see cref="LearningGoal"/>,
/// including localized labels, pedagogical themes, matching keywords, and linked interests.
/// </summary>
public sealed record LearningGoalDescriptor(
    LearningGoal Goal,
    string Code,
    IReadOnlyDictionary<string, string> LocalizedLabels,
    IReadOnlyDictionary<string, IReadOnlyList<string>> LocalizedTopics,
    IReadOnlyDictionary<string, IReadOnlyList<string>> LocalizedKeywords,
    IReadOnlyList<LearningInterest> RelatedInterests,
    string RecommendedRoleplayScenarioId)
{
    public string GetLabel(string? locale)
    {
        var key = NormalizeLocale(locale);
        return LocalizedLabels.TryGetValue(key, out var label)
            ? label
            : LocalizedLabels["en"];
    }

    public IReadOnlyList<string> GetTopics(string? locale)
    {
        var key = NormalizeLocale(locale);
        return LocalizedTopics.TryGetValue(key, out var topics)
            ? topics
            : LocalizedTopics["en"];
    }

    public IReadOnlyList<string> GetKeywords(string? locale = null)
    {
        if (!string.IsNullOrWhiteSpace(locale))
        {
            var key = NormalizeLocale(locale);
            if (LocalizedKeywords.TryGetValue(key, out var scoped))
            {
                return scoped;
            }
        }

        return LocalizedKeywords.Values
            .SelectMany(list => list)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public int ScoreTextMatch(string? text, string? locale = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var score = 0;
        foreach (var keyword in GetKeywords(locale))
        {
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                score++;
            }
        }

        return score;
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "uk", StringComparison.OrdinalIgnoreCase) ? "uk" : "en";
}
