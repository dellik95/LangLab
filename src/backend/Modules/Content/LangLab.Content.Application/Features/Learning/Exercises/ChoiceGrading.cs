using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using static LangLab.Content.Application.Features.Learning.Exercises.GradingRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

internal static class ChoiceGrading
{
    internal static Outcome<GradeResultDto> GradeMultipleChoice(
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

    internal static Outcome<GradeResultDto> GradeTrueFalse(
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

    internal static Outcome<GradeResultDto> GradeReadingComprehension(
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
}
