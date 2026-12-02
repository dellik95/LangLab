using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.ContentImporter;

public sealed record LessonEnrichmentReport(
    int CreatedExercises,
    int LinkedLessonExercises,
    int CreatedLexemes,
    int LinkedLessonLexemes);

/// <summary>
/// Idempotently enriches imported handbook lessons (<c>langlab.handbook.v1</c>) with linked
/// Practice Center exercises (MultipleChoice, FillInBlank, Translation) and per-lesson vocabulary lexemes,
/// and links the curated multi-mode exercise/lexeme seed banks to published lessons.
/// </summary>
public sealed class LessonAssetsEnricher(ContentDbContext dbContext)
{
    private const int MaxLexemesPerLesson = 12;
    private const int MaxLexemeLemmaLength = 60;

    private static readonly JsonSerializerOptions ReadJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions WriteJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<LessonEnrichmentReport> EnrichAsync(
        string targetLanguage,
        string? levelFilter = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedLang = targetLanguage.Trim().ToLowerInvariant();
        var langCode = LanguageCode.FromTrusted(normalizedLang);

        var createdExercises = 0;
        var linkedExercises = 0;
        var createdLexemes = 0;
        var linkedLexemes = 0;

        if (string.Equals(normalizedLang, SpanishLanguageSeed.Code, StringComparison.OrdinalIgnoreCase))
        {
            createdExercises += await SpanishExerciseBankSeeder.SeedAsync(dbContext, cancellationToken);
            createdLexemes += await SpanishLexemeBankSeeder.SeedAsync(dbContext, cancellationToken);
        }

        var lessonsQuery =
            from l in dbContext.Lessons.AsNoTracking()
            join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
            where c.TargetLanguage == langCode && l.ContentJson != null
            orderby c.LevelCode, m.Position, l.Position
            select new
            {
                l.Id,
                l.Title,
                l.SourceKey,
                l.ContentJson,
                c.LevelScale,
                c.LevelCode,
                c.InstructionLocale
            };

        var lessons = await lessonsQuery.ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(levelFilter))
        {
            lessons = lessons
                .Where(l => string.Equals(l.LevelCode, levelFilter.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (lessons.Count == 0)
        {
            return new LessonEnrichmentReport(createdExercises, linkedExercises, createdLexemes, linkedLexemes);
        }

        var existingExercisesBySourceKey = await dbContext.Exercises
            .AsNoTracking()
            .Where(e => e.SourceKey != null)
            .Select(e => new { e.Id, SourceKey = e.SourceKey! })
            .ToDictionaryAsync(x => x.SourceKey, x => x.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var existingLessonExercisePairs = (await dbContext.LessonExercises
            .AsNoTracking()
            .Select(le => new { le.LessonId, le.ExerciseId })
            .ToListAsync(cancellationToken))
            .Select(x => (x.LessonId, x.ExerciseId))
            .ToHashSet();

        var existingLexemesByKey = (await dbContext.Lexemes
            .AsNoTracking()
            .Where(l => l.TargetLanguage == langCode)
            .Select(l => new { l.Id, l.NormalizedLemma, l.PartOfSpeech })
            .ToListAsync(cancellationToken))
            .ToDictionary(
                x => $"{x.NormalizedLemma}|{x.PartOfSpeech}",
                x => x.Id,
                StringComparer.OrdinalIgnoreCase);

        var existingLessonLexemePairs = (await dbContext.LessonLexemes
            .AsNoTracking()
            .Select(ll => new { ll.LessonId, ll.LexemeId })
            .ToListAsync(cancellationToken))
            .Select(x => (x.LessonId, x.LexemeId))
            .ToHashSet();

        var normalizer = new SpanishTextNormalizer();

        foreach (var lesson in lessons)
        {
            HandbookDoc? handbook;
            try
            {
                handbook = JsonSerializer.Deserialize<HandbookDoc>(lesson.ContentJson!, ReadJsonOptions);
            }
            catch (JsonException)
            {
                continue;
            }

            if (handbook is null || !string.Equals(handbook.Schema, ImportConstants.HandbookSchemaVersion, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Level.Create(lesson.LevelScale, lesson.LevelCode).Value is not Level level)
            {
                continue;
            }

            var lessonKey = !string.IsNullOrWhiteSpace(lesson.SourceKey) ? lesson.SourceKey : lesson.Id.ToString("N");
            var topic = Truncate(lesson.Title, ExerciseLimits.TopicMaxLength);
            var difficulty = string.Equals(lesson.LevelCode, "A1", StringComparison.OrdinalIgnoreCase)
                ? ExerciseDifficulty.Easy
                : ExerciseDifficulty.Medium;
            var exercisePos = 100;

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
                        string.IsNullOrWhiteSpace(q.Why) ? $"Правильна відповідь: «{options[correctIdx]}»." : q.Why.Trim(),
                        ExerciseLimits.ExplanationMaxLength);

                    var (exId, wasCreated) = EnsureExercise(
                        sourceKey,
                        existingExercisesBySourceKey,
                        () => Exercise.Create(
                            langCode,
                            lesson.InstructionLocale,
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

                    if (wasCreated) createdExercises++;
                    if (exId.HasValue && existingLessonExercisePairs.Add((lesson.Id, exId.Value)))
                    {
                        dbContext.LessonExercises.Add(LessonExercise.Create(lesson.Id, exId.Value, exercisePos++));
                        linkedExercises++;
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
                    var prompt = Truncate($"Заповніть пропуск (урок «{lesson.Title}»):", ExerciseLimits.PromptMaxLength);
                    var explanation = Truncate($"Правильне слово для пропуску: «{solution}».", ExerciseLimits.ExplanationMaxLength);

                    var (exId, wasCreated) = EnsureExercise(
                        sourceKey,
                        existingExercisesBySourceKey,
                        () => Exercise.Create(
                            langCode,
                            lesson.InstructionLocale,
                            level,
                            ExerciseType.FillInBlank,
                            difficulty,
                            AccentPolicy.Lenient,
                            topic,
                            prompt,
                            null,
                            explanation,
                            JsonSerializer.Serialize(new { sentence, blankCount = 1 }, WriteJsonOptions),
                            JsonSerializer.Serialize(new { acceptedAnswers = new[] { new[] { solution } } }, WriteJsonOptions),
                            PublicationStatus.Published,
                            null,
                            sourceKey));

                    if (wasCreated) createdExercises++;
                    if (exId.HasValue && existingLessonExercisePairs.Add((lesson.Id, exId.Value)))
                    {
                        dbContext.LessonExercises.Add(LessonExercise.Create(lesson.Id, exId.Value, exercisePos++));
                        linkedExercises++;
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
                    var prompt = Truncate($"Перекладіть іспанською (тема «{lesson.Title}»):", ExerciseLimits.PromptMaxLength);
                    var explanation = Truncate($"Правильний переклад: «{solution}».", ExerciseLimits.ExplanationMaxLength);
                    var trimmedNoPunct = solution.TrimEnd('.', '!', '?');
                    var accepted = string.Equals(trimmedNoPunct, solution, StringComparison.Ordinal)
                        ? new[] { solution }
                        : new[] { solution, trimmedNoPunct };

                    var (exId, wasCreated) = EnsureExercise(
                        sourceKey,
                        existingExercisesBySourceKey,
                        () => Exercise.Create(
                            langCode,
                            lesson.InstructionLocale,
                            level,
                            ExerciseType.Translation,
                            difficulty,
                            AccentPolicy.Lenient,
                            topic,
                            prompt,
                            null,
                            explanation,
                            JsonSerializer.Serialize(new { sourceText, direction = TranslationDirection.InstructionToTarget.ToString() }, WriteJsonOptions),
                            JsonSerializer.Serialize(new { acceptedAnswers = accepted }, WriteJsonOptions),
                            PublicationStatus.Published,
                            TranslationDirection.InstructionToTarget,
                            sourceKey));

                    if (wasCreated) createdExercises++;
                    if (exId.HasValue && existingLessonExercisePairs.Add((lesson.Id, exId.Value)))
                    {
                        dbContext.LessonExercises.Add(LessonExercise.Create(lesson.Id, exId.Value, exercisePos++));
                        linkedExercises++;
                    }
                }
            }

            // 4. Vocabulary lexemes extracted from reviewLists, examples, and alphabet letters
            var candidates = ExtractLexemeCandidates(handbook);
            var lexPos = 100;
            foreach (var candidate in candidates.Take(MaxLexemesPerLesson))
            {
                var norm = normalizer.Normalize(candidate.Lemma);
                if (string.IsNullOrWhiteSpace(norm))
                {
                    continue;
                }

                var pos = InferPartOfSpeech(candidate.Lemma);
                var key = $"{norm}|{pos}";

                Guid lexemeId;
                if (existingLexemesByKey.TryGetValue(key, out var existingId))
                {
                    lexemeId = existingId;
                }
                else
                {
                    var ipa = string.IsNullOrWhiteSpace(candidate.Ipa)
                        ? null
                        : Truncate(
                            candidate.Ipa.StartsWith('/') ? candidate.Ipa : $"/{candidate.Ipa.Trim('/')}/",
                            VocabularyLimits.PronunciationMaxLength);

                    if (Lexeme.Create(langCode, candidate.Lemma, norm, pos, lesson.LevelCode, "{}", ipa).Value is not Lexeme lexeme)
                    {
                        continue;
                    }

                    lexeme.UpsertTranslation(
                        lesson.InstructionLocale,
                        Truncate(candidate.Translation, VocabularyLimits.TranslationMaxLength),
                        string.IsNullOrWhiteSpace(candidate.Notes) ? null : Truncate(candidate.Notes, VocabularyLimits.NotesMaxLength));

                    dbContext.Lexemes.Add(lexeme);
                    existingLexemesByKey[key] = lexeme.Id;
                    lexemeId = lexeme.Id;
                    createdLexemes++;
                }

                if (existingLessonLexemePairs.Add((lesson.Id, lexemeId)))
                {
                    var example = Truncate(candidate.ContextExample, VocabularyLimits.ExampleMaxLength);
                    dbContext.LessonLexemes.Add(LessonLexeme.Create(lesson.Id, lexemeId, lexPos++, example));
                    linkedLexemes++;
                }
            }
        }

        if (createdExercises > 0 || linkedExercises > 0 || createdLexemes > 0 || linkedLexemes > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new LessonEnrichmentReport(createdExercises, linkedExercises, createdLexemes, linkedLexemes);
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

    private static List<LexemeCandidate> ExtractLexemeCandidates(HandbookDoc handbook)
    {
        var results = new List<LexemeCandidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? rawTerm, string? rawTranslation, string? ipa, string? contextExample, string? notes = null)
        {
            var term = (rawTerm ?? string.Empty).Trim();
            var translation = (rawTranslation ?? string.Empty).Trim();
            if (term.Length < 2 || term.Length > MaxLexemeLemmaLength || string.IsNullOrWhiteSpace(translation))
            {
                return;
            }

            if (term.Contains("___", StringComparison.Ordinal) || term.Contains('—'))
            {
                return;
            }

            if (!seen.Add(term))
            {
                return;
            }

            results.Add(new LexemeCandidate(
                term,
                translation,
                ipa,
                string.IsNullOrWhiteSpace(contextExample) ? $"{term} — {translation}" : contextExample.Trim(),
                notes));
        }

        // Priority 1: explicit review checklists (e.g., Unit 1)
        foreach (var list in handbook.ReviewLists ?? [])
        {
            foreach (var item in list.Items ?? [])
            {
                TryAdd(item.Term, item.Meaning, null, $"{item.Term} — {item.Meaning}", list.Title);
            }
        }

        // Priority 2: handbook examples (words & concise phrases with IPA)
        foreach (var section in handbook.Sections ?? [])
        {
            foreach (var block in section.Blocks ?? [])
            {
                foreach (var ex in block.Examples ?? [])
                {
                    TryAdd(ex.Target, ex.Translation, ex.Ipa, ex.Target);
                }
            }
        }

        // Priority 3: alphabet sample words (Unit 1)
        foreach (var section in handbook.Sections ?? [])
        {
            foreach (var letter in section.Letters ?? [])
            {
                TryAdd(letter.Word, letter.Translation, null, $"{letter.Word} ({letter.Letter}) — {letter.Translation}", letter.Note);
            }
        }

        return results;
    }

    private static string InferPartOfSpeech(string lemma)
    {
        var lower = lemma.Trim().ToLowerInvariant();
        if (lower.StartsWith("el ", StringComparison.Ordinal) ||
            lower.StartsWith("la ", StringComparison.Ordinal) ||
            lower.StartsWith("los ", StringComparison.Ordinal) ||
            lower.StartsWith("las ", StringComparison.Ordinal) ||
            lower.StartsWith("un ", StringComparison.Ordinal) ||
            lower.StartsWith("una ", StringComparison.Ordinal))
        {
            return "noun";
        }

        if (!lower.Contains(' ') && !lower.Contains('¿') && !lower.Contains('¡'))
        {
            if (lower.EndsWith("ar", StringComparison.Ordinal) ||
                lower.EndsWith("er", StringComparison.Ordinal) ||
                lower.EndsWith("ir", StringComparison.Ordinal) ||
                lower.EndsWith("arse", StringComparison.Ordinal) ||
                lower.EndsWith("erse", StringComparison.Ordinal) ||
                lower.EndsWith("irse", StringComparison.Ordinal))
            {
                return "verb";
            }

            return "noun";
        }

        return "phrase";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd();

    private sealed record LexemeCandidate(
        string Lemma,
        string Translation,
        string? Ipa,
        string ContextExample,
        string? Notes);

    private sealed class HandbookDoc
    {
        [JsonPropertyName("schema")]
        public string? Schema { get; init; }

        [JsonPropertyName("sections")]
        public List<HandbookSec>? Sections { get; init; }

        [JsonPropertyName("practice")]
        public HandbookPrac? Practice { get; init; }

        [JsonPropertyName("quiz")]
        public List<HandbookQuiz>? Quiz { get; init; }

        [JsonPropertyName("reviewLists")]
        public List<HandbookReview>? ReviewLists { get; init; }
    }

    private sealed class HandbookSec
    {
        [JsonPropertyName("blocks")]
        public List<HandbookBlk>? Blocks { get; init; }

        [JsonPropertyName("letters")]
        public List<HandbookLtr>? Letters { get; init; }
    }

    private sealed class HandbookBlk
    {
        [JsonPropertyName("examples")]
        public List<HandbookEx>? Examples { get; init; }
    }

    private sealed class HandbookEx
    {
        [JsonPropertyName("target")]
        public string? Target { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("ipa")]
        public string? Ipa { get; init; }
    }

    private sealed class HandbookLtr
    {
        [JsonPropertyName("letter")]
        public string? Letter { get; init; }

        [JsonPropertyName("word")]
        public string? Word { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("note")]
        public string? Note { get; init; }
    }

    private sealed class HandbookPrac
    {
        [JsonPropertyName("translations")]
        public List<HandbookPrompt>? Translations { get; init; }

        [JsonPropertyName("gaps")]
        public List<HandbookPrompt>? Gaps { get; init; }
    }

    private sealed class HandbookPrompt
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("solution")]
        public string? Solution { get; init; }
    }

    private sealed class HandbookQuiz
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("options")]
        public List<string>? Options { get; init; }

        [JsonPropertyName("answer")]
        public int Answer { get; init; }

        [JsonPropertyName("why")]
        public string? Why { get; init; }
    }

    private sealed class HandbookReview
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("items")]
        public List<HandbookReviewItem>? Items { get; init; }
    }

    private sealed class HandbookReviewItem
    {
        [JsonPropertyName("term")]
        public string? Term { get; init; }

        [JsonPropertyName("meaning")]
        public string? Meaning { get; init; }
    }
}
