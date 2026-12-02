using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Writing;

public sealed record RawWritingAnnotation(
    int Start,
    int Length,
    string? OriginalText,
    string Category,
    string Replacement,
    string Explanation);

public sealed record WritingCoachAgentOutput(
    string CorrectedText,
    int OverallScore,
    int GrammarScore,
    int VocabularyScore,
    int CoherenceScore,
    int StyleScore,
    string SummaryFeedback,
    IReadOnlyList<RawWritingAnnotation> Annotations);

public sealed class AiWritingReviewHandler(
    IAgentRunner agentRunner,
    IWritingReviewRepository repository,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> SupportedWritingTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "essay", "email", "message", "story"
    };

    private static readonly HashSet<string> SupportedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    private static readonly HashSet<string> SupportedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "grammar", "spelling", "vocabulary", "style"
    };

    public async Task<IReadOnlyList<WritingReviewSummaryDto>> ListReviewsAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var reviews = await repository.GetUserReviewsAsync(userId, clamped, cancellationToken);
        return reviews.Select(MapSummary).ToArray();
    }

    public async Task<Outcome<WritingReviewDto>> GetReviewAsync(
        Guid userId,
        Guid reviewId,
        CancellationToken cancellationToken = default)
    {
        var review = await repository.FindReviewByIdAsync(reviewId, cancellationToken);
        if (review is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.WritingReviewNotFound,
                "Writing review was not found.");
        }

        if (review.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.WritingReviewForbidden,
                "You do not have access to this writing review.");
        }

        return MapDto(review);
    }

    public async Task<Outcome<WritingReviewDto>> CreateReviewAsync(
        Guid userId,
        CreateWritingReviewRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var sourceText = (request.SourceText ?? string.Empty).Trim();
        if (sourceText.Length < AiLimits.WritingTextMinLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "sourceText",
                $"Please enter at least {AiLimits.WritingTextMinLength} characters to review.",
                AiErrorCodes.TextRequired);
        }

        if (sourceText.Length > AiLimits.WritingTextMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "sourceText",
                $"Text must not exceed {AiLimits.WritingTextMaxLength} characters.",
                AiErrorCodes.TextTooLong);
        }

        var targetLang = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
        if (!string.Equals(targetLang, "es", StringComparison.OrdinalIgnoreCase))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        var locale = string.Equals(request.InstructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
        var levelCode = SupportedLevels.Contains(request.LevelCode?.Trim() ?? string.Empty)
            ? request.LevelCode!.Trim().ToUpperInvariant()
            : "A2";
        var writingType = SupportedWritingTypes.Contains(request.WritingType?.Trim() ?? string.Empty)
            ? request.WritingType!.Trim().ToLowerInvariant()
            : "essay";
        var sourceVersion = Math.Max(1, request.SourceVersion);

        var requestId = string.IsNullOrWhiteSpace(request.RequestId)
            ? $"writing:{userId:N}:{Guid.NewGuid():N}"
            : $"writing:{request.RequestId.Trim()}";
        if (requestId.Length > AiLimits.RequestIdMaxLength)
        {
            requestId = requestId[..AiLimits.RequestIdMaxLength];
        }

        var promptParams = new PromptRenderParameters(
            TargetLanguage: targetLang,
            TargetVariant: "es-ES",
            InstructionLocale: locale,
            LevelScale: "CEFR",
            LevelCode: levelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<WritingCoachAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.WritingCoach,
                RequestId: requestId,
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "LEARNER_WRITING",
                UntrustedUserText: sourceText,
                ExtraPromptMetadata: $"Instruction locale for all explanations: {locale}\nWRITING_TYPE={writingType}\nSOURCE_VERSION={sourceVersion}",
                EstimatedTokens: 1100,
                MaxOutputTokens: 1000),
            schemaValidator: ValidateCoachOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var runResult = (AgentRunResult<WritingCoachAgentOutput>)runOutcome.Value;
        var output = runResult.Output;

        // Strictly validate & anchor UTF-16 spans so invalid ranges can NEVER highlight wrong text (#89)
        var validatedAnnotations = ValidateAndAnchorAnnotations(sourceText, output.Annotations ?? []);

        var nowUtc = clock.UtcNow;
        var entity = WritingReview.Create(
            ownerUserId: userId,
            targetLanguage: targetLang,
            instructionLocale: locale,
            levelCode: levelCode,
            writingType: writingType,
            sourceText: sourceText,
            sourceVersion: sourceVersion,
            correctedText: string.IsNullOrWhiteSpace(output.CorrectedText) ? sourceText : output.CorrectedText.Trim(),
            overallScore: output.OverallScore,
            grammarScore: output.GrammarScore,
            vocabularyScore: output.VocabularyScore,
            coherenceScore: output.CoherenceScore,
            styleScore: output.StyleScore,
            summaryFeedback: output.SummaryFeedback.Trim(),
            annotationsJson: JsonSerializer.Serialize(validatedAnnotations, JsonOptions),
            promptVersion: runResult.PromptVersion,
            model: runResult.Model,
            traceId: runResult.TraceId,
            nowUtc: nowUtc);

        await repository.AddReviewAsync(entity, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(entity);
    }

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

    private static int FindAnchoredIndex(string sourceText, string needle, int preferredStart)
    {
        var idx = sourceText.IndexOf(needle, Math.Clamp(preferredStart, 0, sourceText.Length), StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            return idx;
        }

        return sourceText.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeCategory(string? category)
    {
        var normalized = (category ?? string.Empty).Trim().ToLowerInvariant();
        return SupportedCategories.Contains(normalized) ? normalized : "grammar";
    }

    private static bool ValidateCoachOutput(WritingCoachAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.SummaryFeedback);

    private static WritingReviewSummaryDto MapSummary(WritingReview review)
    {
        var annotations = ParseAnnotations(review.AnnotationsJson);
        var preview = review.SourceText.Length > 100
            ? review.SourceText[..100].TrimEnd() + "…"
            : review.SourceText;

        return new WritingReviewSummaryDto(
            review.Id,
            review.TargetLanguage,
            review.InstructionLocale,
            review.LevelCode,
            review.WritingType,
            review.SourceVersion,
            preview,
            review.OverallScore,
            annotations.Count,
            review.CreatedAtUtc);
    }

    private static WritingReviewDto MapDto(WritingReview review) =>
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

    private static IReadOnlyList<WritingAnnotationDto> ParseAnnotations(string? json)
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
