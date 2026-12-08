using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Catalog.LessonPlayerMapping;

namespace LangLab.Content.Application.Catalog;

public sealed class GetPublishedLessonQueryHandler(ILessonPlayerRepository repository)
{
    public async Task<Outcome<PublishedLessonDto>> HandleAsync(
        Guid lessonId,
        Guid? userId = null,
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

        LessonProgressDto? progressDto = null;
        IReadOnlyList<Guid> completedLessonIds = [];

        if (userId is { } authenticatedUserId)
        {
            var progress = await repository.FindLessonProgressAsync(authenticatedUserId, currentLesson.Id, cancellationToken);
            if (progress is not null)
            {
                progressDto = ToDto(progress);
            }

            completedLessonIds = await repository.FindCompletedLessonIdsForCourseAsync(authenticatedUserId, course.Id, cancellationToken);
        }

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
            currentLesson.ContentJson,
            prevId,
            nextId,
            syllabus,
            progressDto,
            completedLessonIds);
    }
}
