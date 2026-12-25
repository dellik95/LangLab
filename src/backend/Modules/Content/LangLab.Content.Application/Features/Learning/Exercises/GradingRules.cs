using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Features.Learning.Exercises;

internal static class GradingRules
{
    internal static TextComparisonResult MatchAgainstAlternatives(
        ITextNormalizer normalizer,
        string submitted,
        IReadOnlyList<string> alternatives,
        AccentPolicy policy)
    {
        var accentWarningMatch = false;
        foreach (var expected in alternatives)
        {
            var cmp = normalizer.Compare(submitted, expected, policy);
            if (cmp.IsMatch && !cmp.AccentWarning)
            {
                return new TextComparisonResult(true, false);
            }

            if (cmp.IsMatch && cmp.AccentWarning)
            {
                accentWarningMatch = true;
            }
        }

        return accentWarningMatch
            ? new TextComparisonResult(true, AccentWarning: true)
            : new TextComparisonResult(false, false);
    }

    internal static double RoundPartialScore(int correct, int total)
    {
        if (total <= 0)
        {
            return 0.0;
        }

        return Math.Round((double)correct / total, 1, MidpointRounding.AwayFromZero);
    }

    internal static double ApplyHintPenalty(double rawScore, bool usedHint)
    {
        if (!usedHint || rawScore <= 0)
        {
            return Math.Round(rawScore, 1, MidpointRounding.AwayFromZero);
        }

        return Math.Round(rawScore * ExerciseLimits.HintScoreMultiplier, 1, MidpointRounding.AwayFromZero);
    }

    internal static List<List<string>> ReadBlankAcceptedAnswers(JsonElement keyRoot)
    {
        var result = new List<List<string>>();
        if (!keyRoot.TryGetProperty("acceptedAnswers", out var prop) || prop.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array)
            {
                var slot = item.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString()!.Trim())
                    .Where(s => s.Length > 0)
                    .ToList();
                if (slot.Count > 0)
                {
                    result.Add(slot);
                }
            }
            else if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString()!.Trim();
                if (s.Length > 0)
                {
                    if (result.Count == 0)
                    {
                        result.Add([]);
                    }

                    result[0].Add(s);
                }
            }
        }

        return result;
    }

    internal static List<string> ReadFlatAcceptedAnswers(JsonElement keyRoot)
    {
        var result = new List<string>();
        if (!keyRoot.TryGetProperty("acceptedAnswers", out var prop) || prop.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString()!.Trim();
                if (s.Length > 0)
                {
                    result.Add(s);
                }
            }
        }

        return result;
    }

    internal static List<string> ReadStringArrayProperty(JsonElement root, string propertyName)
    {
        var list = new List<string>();
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(propertyName, out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    list.Add(item.GetString()!.Trim());
                }
            }
        }

        return list;
    }

    internal static List<string>? ReadSubmittedStringList(JsonElement submitted, string arrayPropName, string? fallbackStringProp)
    {
        if (submitted.ValueKind == JsonValueKind.Array)
        {
            return submitted.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString() ?? string.Empty)
                .ToList();
        }

        if (submitted.ValueKind == JsonValueKind.String && fallbackStringProp is not null)
        {
            return [submitted.GetString() ?? string.Empty];
        }

        if (submitted.ValueKind == JsonValueKind.Object)
        {
            if (submitted.TryGetProperty(arrayPropName, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                return arr.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString() ?? string.Empty)
                    .ToList();
            }

            if (fallbackStringProp is not null &&
                submitted.TryGetProperty(fallbackStringProp, out var txt) &&
                txt.ValueKind == JsonValueKind.String)
            {
                return [txt.GetString() ?? string.Empty];
            }
        }

        return null;
    }

    internal static List<(string Left, string Right)> ReadPairs(JsonElement root)
    {
        var pairs = new List<(string Left, string Right)>();
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("pairs", out var pairsProp) ||
            pairsProp.ValueKind != JsonValueKind.Array)
        {
            return pairs;
        }

        foreach (var item in pairsProp.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty("left", out var leftProp) &&
                item.TryGetProperty("right", out var rightProp) &&
                leftProp.ValueKind == JsonValueKind.String &&
                rightProp.ValueKind == JsonValueKind.String)
            {
                pairs.Add((leftProp.GetString()!.Trim(), rightProp.GetString()!.Trim()));
            }
        }

        return pairs;
    }
}
