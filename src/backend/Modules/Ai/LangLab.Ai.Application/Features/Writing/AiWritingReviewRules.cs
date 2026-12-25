using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Writing;

public static class AiWritingReviewRules
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static readonly HashSet<string> SupportedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "grammar", "spelling", "vocabulary", "style"
    };

    /// <summary>
    /// Validates and anchors annotation UTF-16 ranges against exact sourceText bounds (#89).
    /// Out-of-bounds, mismatched, or overlapping ranges are safely dropped rather than highlighting wrong text.
    /// </summary>
    public static IReadOnlyList<WritingAnnotationDto> ValidateAndAnchorAnnotations(
        string sourceText,
        IReadOnlyList<RawWritingAnnotation> rawAnnotations)
    {
        if (string.IsNullOrEmpty(sourceText) || rawAnnotations.Count == 0)
        {
            return [];
        }

        var candidates = new List<WritingAnnotationDto>();

        foreach (var raw in rawAnnotations)
        {
            if (string.IsNullOrWhiteSpace(raw.Explanation))
            {
                continue;
            }

            var category = NormalizeCategory(raw.Category);
            var replacement = (raw.Replacement ?? string.Empty).Trim();
            var explanation = raw.Explanation.Trim();
            var expectedOriginal = raw.OriginalText?.Trim();

            var start = raw.Start;
            var length = raw.Length;
            var validBounds = start >= 0 && length > 0 && start + length <= sourceText.Length;

            if (validBounds && !string.IsNullOrEmpty(expectedOriginal))
            {
                var slice = sourceText.Substring(start, length);
                if (!string.Equals(slice, expectedOriginal, StringComparison.OrdinalIgnoreCase))
                {
                    // Offset drifted slightly — try to re-anchor exact originalText in sourceText
                    var anchoredIndex = FindAnchoredIndex(sourceText, expectedOriginal, start);
                    if (anchoredIndex >= 0)
                    {
                        start = anchoredIndex;
                        length = expectedOriginal.Length;
                    }
                    else
                    {
                        // Cannot anchor safely — drop instead of highlighting wrong text
                        continue;
                    }
                }
            }
            else if (!validBounds)
            {
                if (!string.IsNullOrEmpty(expectedOriginal))
                {
                    var anchoredIndex = FindAnchoredIndex(sourceText, expectedOriginal, 0);
                    if (anchoredIndex >= 0)
                    {
                        start = anchoredIndex;
                        length = expectedOriginal.Length;
                    }
                    else
                    {
                        continue;
                    }
                }
                else
                {
                    continue;
                }
            }

            var actualOriginal = sourceText.Substring(start, length);
            candidates.Add(new WritingAnnotationDto(
                Start: start,
                Length: length,
                OriginalText: actualOriginal,
                Category: category,
                Replacement: replacement,
                Explanation: explanation));
        }

        // Sort by start offset and eliminate overlapping spans
        var nonOverlapping = new List<WritingAnnotationDto>();
        var cursor = 0;
        foreach (var item in candidates.OrderBy(c => c.Start).ThenByDescending(c => c.Length))
        {
            if (item.Start < cursor)
            {
                continue;
            }

            nonOverlapping.Add(item);
            cursor = item.Start + item.Length;
        }

        return nonOverlapping;
    }

    internal static int FindAnchoredIndex(string sourceText, string needle, int preferredStart)
    {
        var idx = sourceText.IndexOf(needle, Math.Clamp(preferredStart, 0, sourceText.Length), StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            return idx;
        }

        return sourceText.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
    }

    internal static string NormalizeCategory(string? category)
    {
        var normalized = (category ?? string.Empty).Trim().ToLowerInvariant();
        return SupportedCategories.Contains(normalized) ? normalized : "grammar";
    }

    internal static WritingReviewDto MapDto(WritingReview review) =>
        new(
            review.Id,
            review.TargetLanguage,
            review.InstructionLocale,
            review.LevelCode,
            review.WritingType,
            review.SourceText,
            review.SourceVersion,
            review.CorrectedText,
            review.OverallScore,
            review.GrammarScore,
            review.VocabularyScore,
            review.CoherenceScore,
            review.StyleScore,
            review.SummaryFeedback,
            ParseAnnotations(review.AnnotationsJson),
            review.PromptVersion,
            review.Model,
            review.TraceId,
            review.CreatedAtUtc);

    internal static IReadOnlyList<WritingAnnotationDto> ParseAnnotations(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<WritingAnnotationDto[]>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
