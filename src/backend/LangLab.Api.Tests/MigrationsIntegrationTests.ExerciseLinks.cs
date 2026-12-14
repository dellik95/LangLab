using System.Data.Common;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class MigrationsIntegrationTests
{
    private sealed class LinkQueryCounter : DbCommandInterceptor
    {
        public int Reads { get; set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Reads++;
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Lesson_links_use_one_read_per_nonempty_batch_and_include_uncommitted_replacements()
    {
        var counter = new LinkQueryCounter();
        var options = new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(_sqlContainer.GetConnectionString(),
            sql => sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;
        var measured = new DbContextOptionsBuilder<ContentDbContext>(options).AddInterceptors(counter).Options;
        await using var db = new ContentDbContext(measured);
        await db.Database.MigrateAsync();
        var language = LanguageCode.FromTrusted(DefaultLocales.Spanish);
        var level = Level.FromTrusted(DefaultLocales.CefrScale, "A1");
        var course = Assert.IsType<Course>(Course.Create(Slug.FromTrusted("exercise-links"), language,
            DefaultLocales.Ukrainian, level, "Course", "Intro").Value);
        var module = Assert.IsType<CourseModule>(CourseModule.Create(course.Id, "Lessons", "", 1).Value);
        var lessons = Enumerable.Range(1, 24).Select(i => Assert.IsType<Lesson>(Lesson.Create(module.Id,
            Slug.FromTrusted($"lesson-{i}"), $"Lesson {i}", "", "Theory", "Example", i).Value)).ToArray();
        var exercises = Enumerable.Range(1, 5).Select(i => Assert.IsType<Exercise>(Exercise.Create(language,
            DefaultLocales.Ukrainian, level, ExerciseType.FillInBlank, ExerciseDifficulty.Easy,
            AccentPolicy.Lenient, "topic", $"Prompt {i}", null, "", "{}", "{}").Value)).ToArray();
        db.AddRange(course, module);
        db.AddRange(lessons);
        db.AddRange(exercises);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repo = new ExerciseRepository(db);
        var ids = lessons.Select(l => l.Id).ToArray();
        var first = exercises[0].Id;
        var second = exercises[1].Id;
        var third = exercises[2].Id;
        counter.Reads = 0;
        await repo.AddLessonLinksAsync(first, []);
        Assert.Equal(0, counter.Reads);
        await repo.AddLessonLinksAsync(first, [.. ids, ids[0]]);
        Assert.Equal(1, counter.Reads);
        await repo.AddLessonLinksAsync(first, ids);
        await repo.AddLessonLinksAsync(second, ids);
        Assert.Equal(3, counter.Reads);
        await repo.SaveChangesAsync();
        Assert.Equal(2 * ids.Length, await db.LessonExercises.CountAsync());

        await repo.AddLessonLinksAsync(third, [ids[0]]);
        await repo.ReplaceLessonLinksAsync(ids[0], [second, second]);
        counter.Reads = 0;
        await repo.AddLessonLinksAsync(first, ids);
        Assert.Equal(1, counter.Reads);
        await repo.SaveChangesAsync();
        Assert.Equal([second, first], (await repo.GetPublishedExercisesAsync(language, ids[0])).Select(x => x.Id).ToArray());
        Assert.Equal([first, second], (await repo.GetPublishedExercisesAsync(language, ids[1])).Select(x => x.Id).ToArray());

        // Stage two appends from the same snapshot. Equal positions must be read deterministically.
        await using var left = new ContentDbContext(options);
        await using var right = new ContentDbContext(options);
        var a = new ExerciseRepository(left);
        var b = new ExerciseRepository(right);
        await Task.WhenAll(a.AddLessonLinksAsync(exercises[3].Id, ids), b.AddLessonLinksAsync(exercises[4].Id, ids));
        await Task.WhenAll(a.SaveChangesAsync(), b.SaveChangesAsync());
        var expected = await db.LessonExercises.AsNoTracking().Where(x => x.LessonId == ids[0])
            .OrderBy(x => x.Position).ThenBy(x => x.ExerciseId).Select(x => x.ExerciseId).ToArrayAsync();
        Assert.Equal(4, expected.Length);
        Assert.Equal(expected, (await repo.GetPublishedExercisesAsync(language, ids[0])).Select(x => x.Id).ToArray());
        Assert.Equal(4 * ids.Length, await db.LessonExercises.CountAsync());
    }
}
