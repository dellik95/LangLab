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

public sealed partial class LessonAssetsEnricher
{
    private sealed record SourceLesson(Guid Id, string Title, string? SourceKey, string ContentJson,
        string LevelScale, string LevelCode, string InstructionLocale);

    private async Task<List<SourceLesson>> ReadLessonsAsync(LanguageCode langCode, string? levelFilter, CancellationToken cancellationToken)
    {
        var lessonsQuery =
            from l in dbContext.Lessons.AsNoTracking()
            join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
            where c.TargetLanguage == langCode && l.ContentJson != null && l.SourceManaged && l.Status != PublicationStatus.Archived && m.Status != PublicationStatus.Archived
            orderby c.LevelCode, m.Position, l.Position
            select new SourceLesson(
                l.Id,
                l.Title,
                l.SourceKey,
                l.ContentJson!,
                c.LevelScale,
                c.LevelCode,
                c.InstructionLocale);

        var lessons = await lessonsQuery.ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(levelFilter))
        {
            lessons = lessons.Where(l => string.Equals(l.LevelCode, levelFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return lessons;
    }

    private sealed record AssetIndex(Dictionary<string, Guid> Exercises, HashSet<(Guid, Guid)> ExerciseLinks,
        Dictionary<string, Guid> Lexemes, HashSet<(Guid, Guid)> LexemeLinks);

    private async Task<AssetIndex> ReadIndexAsync(LanguageCode langCode, CancellationToken cancellationToken)
    {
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

        return new(existingExercisesBySourceKey, existingLessonExercisePairs, existingLexemesByKey, existingLessonLexemePairs);
    }
}
