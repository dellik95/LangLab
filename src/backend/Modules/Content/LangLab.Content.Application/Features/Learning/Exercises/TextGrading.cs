using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using static LangLab.Content.Application.Features.Learning.Exercises.GradingRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

internal static class TextGrading
{
    internal static Outcome<GradeResultDto> GradeFillInBlank(
        LanguageNormalizerRegistry normalizerRegistry,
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

    internal static Outcome<GradeResultDto> GradeTranslation(
        LanguageNormalizerRegistry normalizerRegistry,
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

    internal static Outcome<GradeResultDto> GradeDictation(
        LanguageNormalizerRegistry normalizerRegistry,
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

    internal static Outcome<GradeResultDto> GradeErrorCorrection(
        LanguageNormalizerRegistry normalizerRegistry,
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
}
