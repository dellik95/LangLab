using LangLab.Content.Application.Speech;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Speech;

public sealed class SpeechCatalogReader(ContentDbContext dbContext) : ISpeechCatalogReader
{
    private async Task<IReadOnlyList<string>> GetCourseListenableTextsAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var lessonIds = await dbContext.Lessons
            .AsNoTracking()
            .Where(l => dbContext.Modules.Any(m => m.Id == l.ModuleId && m.CourseId == courseId))
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        if (lessonIds.Count == 0)
        {
            return [];
        }

        var lexemes = await dbContext.LessonLexemes
            .AsNoTracking()
            .Where(ll => lessonIds.Contains(ll.LessonId))
            .Join(
                dbContext.Lexemes.AsNoTracking(),
                ll => ll.LexemeId,
                lex => lex.Id,
                (ll, lex) => new { lex.Lemma, ll.ContextExample })
            .ToListAsync(cancellationToken);

        var texts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in lexemes)
        {
            if (!string.IsNullOrWhiteSpace(item.Lemma))
                texts.Add(item.Lemma.Trim());
            if (!string.IsNullOrWhiteSpace(item.ContextExample))
                texts.Add(item.ContextExample.Trim());
        }

        return texts.ToArray();
    }

    public async Task<CourseAudioPrewarmSourceDto?> GetCoursePrewarmSourceAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId)
            .Select(c => new { c.Id, TargetLanguage = c.TargetLanguage.Value })
            .SingleOrDefaultAsync(cancellationToken);

        if (course is null)
        {
            return null;
        }

        var texts = new HashSet<string>(await GetCourseListenableTextsAsync(courseId, cancellationToken), StringComparer.Ordinal);

        // Also include dictation exercise texts linked to the course (#119 [TTS])
        var lessonIds = await dbContext.Lessons
            .AsNoTracking()
            .Where(l => dbContext.Modules.Any(m => m.Id == l.ModuleId && m.CourseId == courseId))
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        if (lessonIds.Count > 0)
        {
            var dictationKeys = await dbContext.LessonExercises
                .AsNoTracking()
                .Where(le => lessonIds.Contains(le.LessonId))
                .Join(
                    dbContext.Exercises.AsNoTracking().Where(e => e.Type == Domain.Enums.ExerciseType.Dictation),
                    le => le.ExerciseId,
                    e => e.Id,
                    (_, e) => e.AnswerKeyJson)
                .ToListAsync(cancellationToken);

            foreach (var keyJson in dictationKeys)
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(keyJson) ? "{}" : keyJson);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("audioText", out var at) && at.ValueKind == System.Text.Json.JsonValueKind.String && !string.IsNullOrWhiteSpace(at.GetString()))
                    {
                        texts.Add(at.GetString()!.Trim());
                    }
                    else if (root.TryGetProperty("acceptedAnswers", out var arr) && arr.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        var first = arr.EnumerateArray().FirstOrDefault(x => x.ValueKind == System.Text.Json.JsonValueKind.String).GetString();
                        if (!string.IsNullOrWhiteSpace(first))
                        {
                            texts.Add(first.Trim());
                        }
                    }
                }
                catch (System.Text.Json.JsonException) { }
            }
        }

        return new CourseAudioPrewarmSourceDto(course.TargetLanguage, texts.ToArray());
    }

    public async Task<LexemeAudioSourceDto?> GetLexemeAudioSourceAsync(
        Guid lexemeId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Lexemes
            .AsNoTracking()
            .Where(l => l.Id == lexemeId)
            .Select(l => new LexemeAudioSourceDto(l.Id, l.Lemma, l.TargetLanguage.Value))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
