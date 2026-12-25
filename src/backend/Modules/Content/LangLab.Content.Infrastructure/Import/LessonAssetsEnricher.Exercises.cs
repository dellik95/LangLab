using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

using LangLab.Content.Application.Features.Curriculum.Import;

namespace LangLab.Content.Infrastructure.Import;

internal sealed partial class LessonAssetsEnricher
{
    private void AddExercises(ImportLesson lesson, HandbookDoc handbook, string locale, string lessonKey,
        string topic, LanguageCode langCode, Level level, ExerciseDifficulty difficulty, AssetIndex index,
        Counts counts, ref int exercisePos)
    {
        var localized = locale != lesson.InstructionLocale;
        // 1. Quiz questions -> MultipleChoice exercises
        if (handbook.Quiz is { Count: > 0 })
        {
            for (var qIdx = 0; qIdx < handbook.Quiz.Count; qIdx++)
            {
                var q = handbook.Quiz[qIdx];
                var prompt = Truncate(q.Prompt?.Trim() ?? string.Empty, ExerciseLimits.PromptMaxLength);
                var options = (q.Options ?? [])
                    .Select(o => Truncate(o.Trim(), ExerciseLimits.OptionTextMaxLength))
                    .Where(o => o.Length > 0)
                    .Take(ExerciseLimits.MaxOptionsCount)
                    .ToArray();

                if (string.IsNullOrWhiteSpace(prompt) || options.Length < ExerciseLimits.MinOptionsCount)
                {
                    continue;
                }

                var correctIdx = Math.Clamp(q.Answer, 0, options.Length - 1);
                var sourceKey = Truncate($"{lessonKey}:quiz:{qIdx + 1}", ContentLimits.SourceKeyMaxLength);
                var explanation = Truncate(
                    string.IsNullOrWhiteSpace(q.Why) ? (localized ? $"Correct answer: \"{options[correctIdx]}\"." : $"Правильна відповідь: «{options[correctIdx]}».") : StripRichTextHtml(q.Why),
                    ExerciseLimits.ExplanationMaxLength);

                var (exId, wasCreated) = EnsureExercise(
                    sourceKey,
                    index.Exercises,
                    () => Exercise.Create(
                        langCode,
                        locale,
                        level,
                        ExerciseType.MultipleChoice,
                        difficulty,
                        AccentPolicy.Lenient,
                        topic,
                        prompt,
                        null,
                        explanation,
                        JsonSerializer.Serialize(new { options }, WriteJsonOptions),
                        JsonSerializer.Serialize(new { correctIndex = correctIdx, correctText = options[correctIdx] }, WriteJsonOptions),
                        PublicationStatus.Published,
                        null,
                        sourceKey,
                        options));

                if (wasCreated) counts.CreatedExercises++;
                if (exId.HasValue && index.ExerciseLinks.Add((lesson.Id, exId.Value)))
                {
                    dbContext.LessonExercises.Add(LessonExercise.Create(lesson.Id, exId.Value, exercisePos++));
                    counts.LinkedExercises++;
                }
            }
        }

        // 2. Practice gaps -> FillInBlank exercises
        if (handbook.Practice?.Gaps is { Count: > 0 })
        {
            for (var gIdx = 0; gIdx < handbook.Practice.Gaps.Count; gIdx++)
            {
                var gap = handbook.Practice.Gaps[gIdx];
                var sentence = gap.Prompt?.Trim() ?? string.Empty;
                var solution = gap.Solution?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(sentence) || string.IsNullOrWhiteSpace(solution) || !sentence.Contains("___", StringComparison.Ordinal))
                {
                    continue;
                }

                var sourceKey = Truncate($"{lessonKey}:gap:{gIdx + 1}", ContentLimits.SourceKeyMaxLength);
                var prompt = Truncate((localized ? $"Fill in the blank:" : $"Заповніть пропуск (урок «{lesson.Title}»):"), ExerciseLimits.PromptMaxLength);
                var hint = string.IsNullOrWhiteSpace(gap.Hint) ? null : Truncate(StripRichTextHtml(gap.Hint), ExerciseLimits.HintMaxLength);
                var explanation = Truncate(
                    !string.IsNullOrWhiteSpace(gap.Explanation)
                        ? StripRichTextHtml(gap.Explanation)
                        : (localized ? $"Correct answer: \"{solution}\"." : $"Правильне слово для пропуску: «{solution}»."),
                    ExerciseLimits.ExplanationMaxLength);
                var acceptedGapVariants = BuildAcceptedVariants(solution, gap.Accepted, stripTrailingPunct: false);

                var (exId, wasCreated) = EnsureExercise(
                    sourceKey,
                    index.Exercises,
                    () => Exercise.Create(
                        langCode,
                        locale,
                        level,
                        ExerciseType.FillInBlank,
                        difficulty,
                        AccentPolicy.Lenient,
                        topic,
                        prompt,
                        hint,
                        explanation,
                        JsonSerializer.Serialize(new { sentence, blankCount = 1 }, WriteJsonOptions),
                        JsonSerializer.Serialize(new { acceptedAnswers = new[] { acceptedGapVariants } }, WriteJsonOptions),
                        PublicationStatus.Published,
                        null,
                        sourceKey));

                if (wasCreated) counts.CreatedExercises++;
                if (exId.HasValue && index.ExerciseLinks.Add((lesson.Id, exId.Value)))
                {
                    dbContext.LessonExercises.Add(LessonExercise.Create(lesson.Id, exId.Value, exercisePos++));
                    counts.LinkedExercises++;
                }
            }
        }

        // 3. Practice translations -> Translation exercises
        if (handbook.Practice?.Translations is { Count: > 0 })
        {
            for (var tIdx = 0; tIdx < handbook.Practice.Translations.Count; tIdx++)
            {
                var tr = handbook.Practice.Translations[tIdx];
                var sourceText = tr.Prompt?.Trim() ?? string.Empty;
                var solution = tr.Solution?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(sourceText) || string.IsNullOrWhiteSpace(solution))
                {
                    continue;
                }

                var sourceKey = Truncate($"{lessonKey}:tr:{tIdx + 1}", ContentLimits.SourceKeyMaxLength);
                var prompt = Truncate((localized ? $"Translate into Spanish:" : $"Перекладіть іспанською (тема «{lesson.Title}»):"), ExerciseLimits.PromptMaxLength);
                var hint = string.IsNullOrWhiteSpace(tr.Hint) ? null : Truncate(StripRichTextHtml(tr.Hint), ExerciseLimits.HintMaxLength);
                var explanation = Truncate(
                    !string.IsNullOrWhiteSpace(tr.Explanation)
                        ? StripRichTextHtml(tr.Explanation)
                        : (localized ? $"Correct translation: \"{solution}\"." : $"Правильний переклад: «{solution}»."),
                    ExerciseLimits.ExplanationMaxLength);
                var accepted = BuildAcceptedVariants(solution, tr.Accepted, stripTrailingPunct: true);

                var (exId, wasCreated) = EnsureExercise(
                    sourceKey,
                    index.Exercises,
                    () => Exercise.Create(
                        langCode,
                        locale,
                        level,
                        ExerciseType.Translation,
                        difficulty,
                        AccentPolicy.Lenient,
                        topic,
                        prompt,
                        hint,
                        explanation,
                        JsonSerializer.Serialize(new { sourceText, direction = TranslationDirection.InstructionToTarget.ToString() }, WriteJsonOptions),
                        JsonSerializer.Serialize(new { acceptedAnswers = accepted }, WriteJsonOptions),
                        PublicationStatus.Published,
                        TranslationDirection.InstructionToTarget,
                        sourceKey));

                if (wasCreated) counts.CreatedExercises++;
                if (exId.HasValue && index.ExerciseLinks.Add((lesson.Id, exId.Value)))
                {
                    dbContext.LessonExercises.Add(LessonExercise.Create(lesson.Id, exId.Value, exercisePos++));
                    counts.LinkedExercises++;
                }
            }
        }
    }

    private (Guid? ExerciseId, bool Created) EnsureExercise(
        string sourceKey,
        Dictionary<string, Guid> existingByKey,
        Func<LangLab.BuildingBlocks.Domain.Outcomes.Outcome<Exercise>> factory)
    {
        if (existingByKey.TryGetValue(sourceKey, out var existingId))
        {
            return (existingId, false);
        }

        if (factory().Value is not Exercise ex)
        {
            return (null, false);
        }

        dbContext.Exercises.Add(ex);
        existingByKey[sourceKey] = ex.Id;
        return (ex.Id, true);
    }

    private static string[] BuildAcceptedVariants(string primary, List<string>? extraAccepted, bool stripTrailingPunct)
    {
        var list = new List<string> { primary };
        if (stripTrailingPunct)
        {
            var trimmed = primary.TrimEnd('.', '!', '?');
            if (!string.Equals(trimmed, primary, StringComparison.Ordinal))
            {
                list.Add(trimmed);
            }
        }

        if (extraAccepted is { Count: > 0 })
        {
            foreach (var alt in extraAccepted)
            {
                var clean = (alt ?? string.Empty).Trim();
                if (clean.Length > 0 && !list.Contains(clean, StringComparer.OrdinalIgnoreCase))
                {
                    list.Add(clean);
                    if (stripTrailingPunct)
                    {
                        var trimmedAlt = clean.TrimEnd('.', '!', '?');
                        if (!string.Equals(trimmedAlt, clean, StringComparison.Ordinal) &&
                            !list.Contains(trimmedAlt, StringComparer.OrdinalIgnoreCase))
                        {
                            list.Add(trimmedAlt);
                        }
                    }
                }
            }
        }

        return list.ToArray();
    }

    private static string StripRichTextHtml(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var withoutTags = HtmlTagRegex().Replace(input, " ");
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return WhitespaceRegex().Replace(decoded, " ").Trim();
    }

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex WhitespaceRegex();
}
