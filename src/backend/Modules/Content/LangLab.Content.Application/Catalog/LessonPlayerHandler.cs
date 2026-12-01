using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Catalog;

public sealed record PublishedLessonDto(
    Guid Id,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string TargetLanguage,
    Guid ModuleId,
    string ModuleTitle,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    Guid? PreviousLessonId,
    Guid? NextLessonId,
    IReadOnlyList<PublicSyllabusModuleDto> Syllabus);

public interface ILessonPlayerRepository
{
    Task<Course?> FindPublishedCourseContainingLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
}

public sealed class LessonPlayerHandler(ILessonPlayerRepository repository)
{
    public async Task<Outcome<PublishedLessonDto>> GetPublishedLessonAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseContainingLessonAsync(lessonId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var publishedModules = course.Modules
            .Where(m => m.Status == PublicationStatus.Published)
            .OrderBy(m => m.Position)
            .ToArray();

        var orderedVisibleLessons = new List<(CourseModule Module, Lesson Lesson)>();
        var syllabus = new List<PublicSyllabusModuleDto>();

        foreach (var module in publishedModules)
        {
            var visibleLessons = module.Lessons
                .Where(l => l.Status == PublicationStatus.Published)
                .OrderBy(l => l.Position)
                .ToArray();

            if (visibleLessons.Length == 0)
            {
                continue;
            }

            foreach (var lesson in visibleLessons)
            {
                orderedVisibleLessons.Add((module, lesson));
            }

            syllabus.Add(new PublicSyllabusModuleDto(
                module.Id,
                module.Title,
                module.Summary,
                module.Position,
                visibleLessons.Select(l => new PublicSyllabusLessonDto(
                    l.Id,
                    l.Slug,
                    l.Title,
                    l.Summary,
                    l.Position)).ToArray()));
        }

        var currentIndex = orderedVisibleLessons.FindIndex(item => item.Lesson.Id == lessonId);
        if (currentIndex < 0)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (currentModule, currentLesson) = orderedVisibleLessons[currentIndex];
        Guid? prevId = currentIndex > 0 ? orderedVisibleLessons[currentIndex - 1].Lesson.Id : null;
        Guid? nextId = currentIndex + 1 < orderedVisibleLessons.Count
            ? orderedVisibleLessons[currentIndex + 1].Lesson.Id
            : null;

        return new PublishedLessonDto(
            currentLesson.Id,
            course.Id,
            course.Slug,
            course.Title,
            course.TargetLanguage.Value,
            currentModule.Id,
            currentModule.Title,
            currentLesson.Slug,
            currentLesson.Title,
            currentLesson.Summary,
            currentLesson.TheoryText,
            currentLesson.ExamplesText,
            prevId,
            nextId,
            syllabus);
    }
}
