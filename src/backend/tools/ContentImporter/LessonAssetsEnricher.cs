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

/// <summary>
/// Idempotently enriches imported handbook lessons (<c>langlab.handbook.v1</c>) with linked
/// Practice Center exercises (MultipleChoice, FillInBlank, Translation) and per-lesson vocabulary lexemes,
/// and links the curated multi-mode exercise/lexeme seed banks to published lessons.
/// </summary>
public sealed partial class LessonAssetsEnricher(ContentDbContext dbContext)
{
    private const int MaxLexemesPerLesson = 12;
    private const int MaxLexemeLemmaLength = 60;

    private static readonly JsonSerializerOptions ReadJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions WriteJsonOptions = new(JsonSerializerDefaults.Web);

    private const int FirstGeneratedPosition = 100;
    private sealed class Counts
    {
        public int CreatedExercises, LinkedExercises, CreatedLexemes, LinkedLexemes;
    }

    public async Task<LessonEnrichmentReport> EnrichAsync(
        string targetLanguage,
        string? levelFilter = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedLang = targetLanguage.Trim().ToLowerInvariant();
        var langCode = LanguageCode.FromTrusted(normalizedLang);

        var counts = new Counts();
        if (string.Equals(normalizedLang, SpanishLanguageSeed.Code, StringComparison.OrdinalIgnoreCase))
        {
            counts.CreatedExercises += await SpanishExerciseBankSeeder.SeedAsync(dbContext, cancellationToken);
            counts.CreatedLexemes += await SpanishLexemeBankSeeder.SeedAsync(dbContext, cancellationToken);
        }

        var lessons = await ReadLessonsAsync(langCode, levelFilter, cancellationToken);
        var index = await ReadIndexAsync(langCode, cancellationToken);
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
            var exercisePos = FirstGeneratedPosition;
            AddExercises(lesson, handbook, lesson.InstructionLocale, lessonKey, topic, langCode, level, difficulty, index, counts, ref exercisePos);
            AddVocabulary(lesson, handbook, langCode, normalizer, index, counts);

            if (handbook.Localizations is { Count: > 0 })
            {
                foreach (var (rawLoc, locDoc) in handbook.Localizations)
                {
                    var locCode = rawLoc.Trim().ToLowerInvariant();
                    if (string.IsNullOrWhiteSpace(locCode) || string.Equals(locCode, lesson.InstructionLocale, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    AddExercises(lesson, locDoc, locCode, $"{lessonKey}:{locCode}", topic, langCode, level, difficulty, index, counts, ref exercisePos);
                }
            }
        }

        if (dbContext.ChangeTracker.HasChanges()) await dbContext.SaveChangesAsync(cancellationToken);
        return new(counts.CreatedExercises, counts.LinkedExercises, counts.CreatedLexemes, counts.LinkedLexemes);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd();
}
