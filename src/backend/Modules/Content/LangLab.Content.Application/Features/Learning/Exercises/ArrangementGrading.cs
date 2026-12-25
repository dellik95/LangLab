using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using static LangLab.Content.Application.Features.Learning.Exercises.GradingRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

internal static class ArrangementGrading
{
    internal static Outcome<GradeResultDto> GradeWordOrder(
        LanguageNormalizerRegistry normalizerRegistry,
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        string explanation,
        bool usedHint)
    {
        var expectedTokens = ReadStringArrayProperty(keyRoot, "orderedTokens");
        if (expectedTokens.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Word-order exercise has no orderedTokens.");
        }

        var submittedTokens = ReadSubmittedStringList(submitted, "orderedTokens", null);
        if (submittedTokens is null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Word-order answer must provide an 'orderedTokens' array.");
        }

        var normalizer = normalizerRegistry.Resolve(targetLanguage);
        var feedback = new List<GradeItemFeedbackDto>(expectedTokens.Count);
        var correctPositions = 0;
        var anyAccentWarning = false;

        for (var i = 0; i < expectedTokens.Count; i++)
        {
            var expectedToken = expectedTokens[i];
            var subToken = i < submittedTokens.Count ? submittedTokens[i] : string.Empty;
            var cmp = normalizer.Compare(subToken, expectedToken, accentPolicy);

            if (cmp.IsMatch)
            {
                correctPositions++;
                if (cmp.AccentWarning)
                {
                    anyAccentWarning = true;
                }
            }

            feedback.Add(new GradeItemFeedbackDto(i, cmp.IsMatch, cmp.AccentWarning, subToken, expectedToken));
        }

        // Extra stray tokens prevent full credit
        var lengthMatches = submittedTokens.Count == expectedTokens.Count;
        var isCorrect = lengthMatches && correctPositions == expectedTokens.Count;
        var rawScore = lengthMatches
            ? RoundPartialScore(correctPositions, expectedTokens.Count)
            : RoundPartialScore(correctPositions, Math.Max(expectedTokens.Count, submittedTokens.Count));

        var finalScore = ApplyHintPenalty(rawScore, usedHint);
        var canonical = string.Join(" ", expectedTokens);

        return new GradeResultDto(
            isCorrect,
            finalScore,
            1.0,
            anyAccentWarning,
            usedHint,
            canonical,
            [canonical],
            explanation,
            feedback);
    }

    internal static Outcome<GradeResultDto> GradeMatching(
        LanguageNormalizerRegistry normalizerRegistry,
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        string explanation,
        bool usedHint)
    {
        var expectedPairs = ReadPairs(keyRoot);
        if (expectedPairs.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Matching exercise has no expected pairs.");
        }

        var submittedPairs = ReadPairs(submitted);
        if (submittedPairs.Count == 0 && submitted.ValueKind == JsonValueKind.Object && !submitted.TryGetProperty("pairs", out _))
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Matching answer must provide a 'pairs' array.");
        }

        var normalizer = normalizerRegistry.Resolve(targetLanguage);
        var submittedByLeft = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (left, right) in submittedPairs)
        {
            submittedByLeft[left.Trim()] = right.Trim();
        }

        var feedback = new List<GradeItemFeedbackDto>(expectedPairs.Count);
        var correctCount = 0;

        for (var i = 0; i < expectedPairs.Count; i++)
        {
            var (left, expectedRight) = expectedPairs[i];
            submittedByLeft.TryGetValue(left.Trim(), out var subRight);
            var matched = !string.IsNullOrWhiteSpace(subRight) &&
                          normalizer.Compare(subRight, expectedRight, accentPolicy).IsMatch;
            if (matched)
            {
                correctCount++;
            }

            feedback.Add(new GradeItemFeedbackDto(
                i,
                matched,
                AccentWarning: false,
                subRight ?? string.Empty,
                $"{left} → {expectedRight}"));
        }

        var isCorrect = correctCount == expectedPairs.Count;
        var rawScore = RoundPartialScore(correctCount, expectedPairs.Count);
        var finalScore = ApplyHintPenalty(rawScore, usedHint);
        var canonical = string.Join("; ", expectedPairs.Select(p => $"{p.Left} = {p.Right}"));

        return new GradeResultDto(
            isCorrect,
            finalScore,
            1.0,
            AccentWarning: false,
            usedHint,
            canonical,
            expectedPairs.Select(p => $"{p.Left} = {p.Right}").ToArray(),
            explanation,
            feedback);
    }

    internal static Outcome<GradeResultDto> GradeConjugation(
        LanguageNormalizerRegistry normalizerRegistry,
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        string explanation,
        bool usedHint)
    {
        if (!keyRoot.TryGetProperty("rows", out var rowsProp) || rowsProp.ValueKind != JsonValueKind.Array || rowsProp.GetArrayLength() == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Conjugation exercise has no expected rows.");
        }

        var expectedRows = new List<(string Pronoun, List<string> Accepted)>();
        foreach (var row in rowsProp.EnumerateArray())
        {
            var pronoun = row.TryGetProperty("pronoun", out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString()!.Trim()
                : string.Empty;
            var accepted = ReadFlatAcceptedAnswers(row);
            if (accepted.Count == 0 && row.TryGetProperty("expected", out var exp) && exp.ValueKind == JsonValueKind.String)
            {
                var expStr = exp.GetString()!.Trim();
                if (expStr.Length > 0) accepted.Add(expStr);
            }

            if (accepted.Count > 0)
            {
                expectedRows.Add((pronoun, accepted));
            }
        }

        if (expectedRows.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Conjugation rows must define acceptedAnswers.");
        }

        var submittedValues = ReadSubmittedStringList(submitted, "answers", null);
        if (submittedValues is null && submitted.ValueKind == JsonValueKind.Object &&
            submitted.TryGetProperty("rows", out var subRows) && subRows.ValueKind == JsonValueKind.Array)
        {
            submittedValues = [];
            foreach (var sr in subRows.EnumerateArray())
            {
                if (sr.ValueKind == JsonValueKind.Object && sr.TryGetProperty("answer", out var ans) && ans.ValueKind == JsonValueKind.String)
                {
                    submittedValues.Add(ans.GetString() ?? string.Empty);
                }
                else if (sr.ValueKind == JsonValueKind.String)
                {
                    submittedValues.Add(sr.GetString() ?? string.Empty);
                }
            }
        }

        if (submittedValues is null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Conjugation answer must include an 'answers' array.");
        }

        var normalizer = normalizerRegistry.Resolve(targetLanguage);
        var feedback = new List<GradeItemFeedbackDto>(expectedRows.Count);
        var correctCount = 0;
        var anyAccentWarning = false;

        for (var i = 0; i < expectedRows.Count; i++)
        {
            var (pronoun, alternatives) = expectedRows[i];
            var sub = i < submittedValues.Count ? submittedValues[i] : string.Empty;
            var match = MatchAgainstAlternatives(normalizer, sub, alternatives, accentPolicy);
            if (match.IsMatch)
            {
                correctCount++;
                if (match.AccentWarning) anyAccentWarning = true;
            }

            var expectedLabel = string.IsNullOrWhiteSpace(pronoun) ? alternatives[0] : $"{pronoun}: {alternatives[0]}";
            feedback.Add(new GradeItemFeedbackDto(i, match.IsMatch, match.AccentWarning, sub.Trim(), expectedLabel));
        }

        var isCorrect = correctCount == expectedRows.Count;
        var rawScore = RoundPartialScore(correctCount, expectedRows.Count);
        var finalScore = ApplyHintPenalty(rawScore, usedHint);
        var canonical = string.Join("; ", expectedRows.Select(r => string.IsNullOrWhiteSpace(r.Pronoun) ? r.Accepted[0] : $"{r.Pronoun} → {r.Accepted[0]}"));

        return new GradeResultDto(
            isCorrect,
            finalScore,
            1.0,
            anyAccentWarning,
            usedHint,
            canonical,
            expectedRows.Select(r => r.Accepted[0]).ToArray(),
            explanation,
            feedback);
    }
}
