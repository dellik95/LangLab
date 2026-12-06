using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Exercises;

/// <summary>
/// Server-side type-dispatched grading engine (#23 [L04]) backed by LanguageNormalizerRegistry (#112 [ML03]).
/// Implements partial scoring (correct_items / total_items rounded to 0.1) and 25% hint penalty.
/// </summary>
public sealed class ExerciseGradingService(LanguageNormalizerRegistry normalizerRegistry)
{
    public Outcome<GradeResultDto> Grade(
        ExerciseType type,
        string targetLanguage,
        AccentPolicy accentPolicy,
        TranslationDirection? direction,
        string answerKeyJson,
        string explanation,
        JsonElement submittedAnswer,
        bool usedHint)
    {
        if (submittedAnswer.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Answer payload is required.");
        }

        using var keyDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson);
        var keyRoot = keyDoc.RootElement;

        return type switch
        {
            ExerciseType.MultipleChoice => GradeMultipleChoice(keyRoot, submittedAnswer, explanation, usedHint),
            ExerciseType.TrueFalse => GradeTrueFalse(keyRoot, submittedAnswer, explanation, usedHint),
            ExerciseType.FillInBlank => GradeFillInBlank(keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Translation => GradeTranslation(keyRoot, submittedAnswer, targetLanguage, accentPolicy, direction, explanation, usedHint),
            ExerciseType.WordOrder => GradeWordOrder(keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Matching => GradeMatching(keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Conjugation => GradeConjugation(keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Dictation => GradeDictation(keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.ReadingComprehension => GradeReadingComprehension(keyRoot, submittedAnswer, explanation, usedHint),
            ExerciseType.ErrorCorrection => GradeErrorCorrection(keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            _ => (DomainFailure)ValidationFailure.ForField("type", $"Unsupported deterministic exercise type '{type}'.")
        };
    }

    private Outcome<GradeResultDto> GradeMultipleChoice(
        JsonElement keyRoot,
        JsonElement submitted,
        string explanation,
        bool usedHint)
    {
        var correctIndex = keyRoot.TryGetProperty("correctIndex", out var idxProp) && idxProp.TryGetInt32(out var ci)
            ? ci
            : -1;
        var correctText = keyRoot.TryGetProperty("correctText", out var textProp) ? textProp.GetString() ?? string.Empty : string.Empty;

        int? selectedIndex = null;
        if (submitted.ValueKind == JsonValueKind.Number && submitted.TryGetInt32(out var directNum))
        {
            selectedIndex = directNum;
        }
        else if (submitted.ValueKind == JsonValueKind.Object &&
                 submitted.TryGetProperty("selectedIndex", out var selProp) &&
                 selProp.TryGetInt32(out var objNum))
        {
            selectedIndex = objNum;
        }

        if (selectedIndex is null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Multiple choice answer must include a numeric selectedIndex.");
        }

        var isCorrect = selectedIndex.Value == correctIndex;
        var score = ApplyHintPenalty(isCorrect ? 1.0 : 0.0, usedHint);
        var canonical = string.IsNullOrWhiteSpace(correctText) ? correctIndex.ToString() : correctText;

        return new GradeResultDto(
            isCorrect,
            score,
            1.0,
            AccentWarning: false,
            usedHint,
            canonical,
            [canonical],
            explanation,
            [new GradeItemFeedbackDto(0, isCorrect, false, selectedIndex.Value.ToString(), canonical)]);
    }

    private Outcome<GradeResultDto> GradeTrueFalse(
        JsonElement keyRoot,
        JsonElement submitted,
        string explanation,
        bool usedHint)
    {
        var expected = keyRoot.TryGetProperty("correct", out var cProp) && cProp.ValueKind == JsonValueKind.True;

        bool? submittedBool = null;
        if (submitted.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            submittedBool = submitted.GetBoolean();
        }
        else if (submitted.ValueKind == JsonValueKind.Object &&
                 submitted.TryGetProperty("value", out var valProp) &&
                 valProp.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            submittedBool = valProp.GetBoolean();
        }

        if (submittedBool is null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "True/False answer must include a boolean value.");
        }

        var isCorrect = submittedBool.Value == expected;
        var score = ApplyHintPenalty(isCorrect ? 1.0 : 0.0, usedHint);
        var canonical = expected ? "true" : "false";

        return new GradeResultDto(
            isCorrect,
            score,
            1.0,
            AccentWarning: false,
            usedHint,
            canonical,
            [canonical],
            explanation,
            [new GradeItemFeedbackDto(0, isCorrect, false, submittedBool.Value ? "true" : "false", canonical)]);
    }

    private Outcome<GradeResultDto> GradeFillInBlank(
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        string explanation,
        bool usedHint)
    {
        var expectedSlots = ReadBlankAcceptedAnswers(keyRoot);
        if (expectedSlots.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Exercise answer key has no expected blank answers.");
        }

        var submittedValues = ReadSubmittedStringList(submitted, "answers", "text");
        if (submittedValues is null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Fill-in-the-blank answer must provide an 'answers' array or 'text' value.");
        }

        var normalizer = normalizerRegistry.Resolve(targetLanguage);
        var feedback = new List<GradeItemFeedbackDto>(expectedSlots.Count);
        var correctCount = 0;
        var anyAccentWarning = false;

        for (var i = 0; i < expectedSlots.Count; i++)
        {
            var alternatives = expectedSlots[i];
            var sub = i < submittedValues.Count ? submittedValues[i] : string.Empty;
            var bestMatch = MatchAgainstAlternatives(normalizer, sub, alternatives, accentPolicy);

            if (bestMatch.IsMatch)
            {
                correctCount++;
                if (bestMatch.AccentWarning)
                {
                    anyAccentWarning = true;
                }
            }

            feedback.Add(new GradeItemFeedbackDto(
                i,
                bestMatch.IsMatch,
                bestMatch.AccentWarning,
                sub.Trim(),
                alternatives[0]));
        }

        var rawScore = RoundPartialScore(correctCount, expectedSlots.Count);
        var isCorrect = correctCount == expectedSlots.Count;
        var finalScore = ApplyHintPenalty(rawScore, usedHint);
        var canonical = string.Join(" / ", expectedSlots.Select(s => s[0]));
        var allAccepted = expectedSlots.SelectMany(s => s).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        return new GradeResultDto(
            isCorrect,
            finalScore,
            1.0,
            anyAccentWarning,
            usedHint,
            canonical,
            allAccepted,
            explanation,
            feedback);
    }

    private Outcome<GradeResultDto> GradeTranslation(
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        TranslationDirection? direction,
        string explanation,
        bool usedHint)
    {
        var alternatives = ReadFlatAcceptedAnswers(keyRoot);
        if (alternatives.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Translation answer key has no accepted answers.");
        }

        string? text = null;
        if (submitted.ValueKind == JsonValueKind.String)
        {
            text = submitted.GetString();
        }
        else if (submitted.ValueKind == JsonValueKind.Object &&
                 submitted.TryGetProperty("text", out var textProp) &&
                 textProp.ValueKind == JsonValueKind.String)
        {
            text = textProp.GetString();
        }

        if (text is null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Translation answer must provide a 'text' string.");
        }

        // Target-language normalizer when student writes target language; fallback default when writing instruction language
        var gradingLang = direction == TranslationDirection.TargetToInstruction ? null : targetLanguage;
        var normalizer = normalizerRegistry.Resolve(gradingLang);
        var match = MatchAgainstAlternatives(normalizer, text, alternatives, accentPolicy);

        var score = ApplyHintPenalty(match.IsMatch ? 1.0 : 0.0, usedHint);
        return new GradeResultDto(
            match.IsMatch,
            score,
            1.0,
            match.AccentWarning,
            usedHint,
            alternatives[0],
            alternatives,
            explanation,
            [new GradeItemFeedbackDto(0, match.IsMatch, match.AccentWarning, text.Trim(), alternatives[0])]);
    }

    private Outcome<GradeResultDto> GradeWordOrder(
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

    private Outcome<GradeResultDto> GradeMatching(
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

    private Outcome<GradeResultDto> GradeConjugation(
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

    private Outcome<GradeResultDto> GradeDictation(
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        string explanation,
        bool usedHint)
    {
        var accepted = ReadFlatAcceptedAnswers(keyRoot);
        var audioText = keyRoot.TryGetProperty("audioText", out var at) && at.ValueKind == JsonValueKind.String
            ? at.GetString()!.Trim()
            : null;
        if (accepted.Count == 0 && !string.IsNullOrWhiteSpace(audioText))
        {
            accepted.Add(audioText);
        }

        if (accepted.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Dictation exercise has no acceptedAnswers.");
        }

        var submittedList = ReadSubmittedStringList(submitted, "answers", "text");
        if (submittedList is null || submittedList.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Dictation answer must provide 'text'.");
        }

        var subText = submittedList[0];
        var normalizer = normalizerRegistry.Resolve(targetLanguage);
        var match = MatchAgainstAlternatives(normalizer, subText, accepted, accentPolicy);
        if (!match.IsMatch && accentPolicy == AccentPolicy.Lenient)
        {
            var strippedSub = subText.Replace(",", " ", StringComparison.Ordinal).Replace(";", " ", StringComparison.Ordinal);
            var strippedAccepted = accepted
                .Select(a => a.Replace(",", " ", StringComparison.Ordinal).Replace(";", " ", StringComparison.Ordinal))
                .ToArray();
            match = MatchAgainstAlternatives(normalizer, strippedSub, strippedAccepted, accentPolicy);
        }

        var finalScore = ApplyHintPenalty(match.IsMatch ? 1.0 : 0.0, usedHint);
        var canonical = audioText ?? accepted[0];

        return new GradeResultDto(
            match.IsMatch,
            finalScore,
            1.0,
            match.AccentWarning,
            usedHint,
            canonical,
            accepted,
            explanation,
            [new GradeItemFeedbackDto(0, match.IsMatch, match.AccentWarning, subText.Trim(), canonical)],
            Transcript: canonical);
    }

    private Outcome<GradeResultDto> GradeReadingComprehension(
        JsonElement keyRoot,
        JsonElement submitted,
        string explanation,
        bool usedHint)
    {
        if (!keyRoot.TryGetProperty("questions", out var qProp) || qProp.ValueKind != JsonValueKind.Array || qProp.GetArrayLength() == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Reading comprehension exercise has no questions.");
        }

        var expectedQuestions = new List<(int CorrectIndex, string CorrectText)>();
        foreach (var q in qProp.EnumerateArray())
        {
            var idx = q.TryGetProperty("correctIndex", out var ci) && ci.TryGetInt32(out var ciVal) ? ciVal : -1;
            var txt = q.TryGetProperty("correctText", out var ct) && ct.ValueKind == JsonValueKind.String ? ct.GetString() ?? string.Empty : idx.ToString();
            expectedQuestions.Add((idx, txt));
        }

        var submittedIndices = new List<int>();
        if (submitted.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in submitted.EnumerateArray())
            {
                submittedIndices.Add(el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n) ? n : -1);
            }
        }
        else if (submitted.ValueKind == JsonValueKind.Object &&
                 submitted.TryGetProperty("answers", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in arr.EnumerateArray())
            {
                submittedIndices.Add(el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n) ? n : -1);
            }
        }
        else
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Reading comprehension answer must provide an 'answers' array of selected indices.");
        }

        var feedback = new List<GradeItemFeedbackDto>(expectedQuestions.Count);
        var correctCount = 0;

        for (var i = 0; i < expectedQuestions.Count; i++)
        {
            var (expectedIdx, expectedText) = expectedQuestions[i];
            var subIdx = i < submittedIndices.Count ? submittedIndices[i] : -1;
            var isMatch = subIdx == expectedIdx;
            if (isMatch) correctCount++;

            feedback.Add(new GradeItemFeedbackDto(i, isMatch, false, subIdx >= 0 ? subIdx.ToString() : "-", expectedText));
        }

        var isCorrect = correctCount == expectedQuestions.Count;
        var rawScore = RoundPartialScore(correctCount, expectedQuestions.Count);
        var finalScore = ApplyHintPenalty(rawScore, usedHint);
        var canonical = string.Join(" | ", expectedQuestions.Select((q, i) => $"{i + 1}. {q.CorrectText}"));

        return new GradeResultDto(
            isCorrect,
            finalScore,
            1.0,
            AccentWarning: false,
            usedHint,
            canonical,
            expectedQuestions.Select(q => q.CorrectText).ToArray(),
            explanation,
            feedback);
    }

    private Outcome<GradeResultDto> GradeErrorCorrection(
        JsonElement keyRoot,
        JsonElement submitted,
        string targetLanguage,
        AccentPolicy accentPolicy,
        string explanation,
        bool usedHint)
    {
        var accepted = ReadFlatAcceptedAnswers(keyRoot);
        if (keyRoot.TryGetProperty("correctedFragment", out var frag) && frag.ValueKind == JsonValueKind.String)
        {
            var fragVal = frag.GetString()!.Trim();
            if (fragVal.Length > 0 && !accepted.Contains(fragVal, StringComparer.OrdinalIgnoreCase))
            {
                accepted.Add(fragVal);
            }
        }

        if (accepted.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField("answerKey", "Error correction exercise has no acceptedAnswers.");
        }

        string? subText = null;
        if (submitted.ValueKind == JsonValueKind.String)
        {
            subText = submitted.GetString();
        }
        else if (submitted.ValueKind == JsonValueKind.Object)
        {
            if (submitted.TryGetProperty("correctedText", out var ct) && ct.ValueKind == JsonValueKind.String)
                subText = ct.GetString();
            else if (submitted.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                subText = t.GetString();
        }

        if (string.IsNullOrWhiteSpace(subText))
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Error correction answer must provide 'text' or 'correctedText'.");
        }

        var normalizer = normalizerRegistry.Resolve(targetLanguage);
        var match = MatchAgainstAlternatives(normalizer, subText, accepted, accentPolicy);
        var finalScore = ApplyHintPenalty(match.IsMatch ? 1.0 : 0.0, usedHint);
        var canonical = accepted[0];

        return new GradeResultDto(
            match.IsMatch,
            finalScore,
            1.0,
            match.AccentWarning,
            usedHint,
            canonical,
            accepted,
            explanation,
            [new GradeItemFeedbackDto(0, match.IsMatch, match.AccentWarning, subText.Trim(), canonical)]);
    }

    private static TextComparisonResult MatchAgainstAlternatives(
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

    private static double RoundPartialScore(int correct, int total)
    {
        if (total <= 0)
        {
            return 0.0;
        }

        return Math.Round((double)correct / total, 1, MidpointRounding.AwayFromZero);
    }

    private static double ApplyHintPenalty(double rawScore, bool usedHint)
    {
        if (!usedHint || rawScore <= 0)
        {
            return Math.Round(rawScore, 1, MidpointRounding.AwayFromZero);
        }

        return Math.Round(rawScore * ExerciseLimits.HintScoreMultiplier, 1, MidpointRounding.AwayFromZero);
    }

    private static List<List<string>> ReadBlankAcceptedAnswers(JsonElement keyRoot)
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

    private static List<string> ReadFlatAcceptedAnswers(JsonElement keyRoot)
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

    private static List<string> ReadStringArrayProperty(JsonElement root, string propertyName)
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

    private static List<string>? ReadSubmittedStringList(JsonElement submitted, string arrayPropName, string? fallbackStringProp)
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

    private static List<(string Left, string Right)> ReadPairs(JsonElement root)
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
