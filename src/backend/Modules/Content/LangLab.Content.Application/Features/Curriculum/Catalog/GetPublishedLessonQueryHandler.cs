using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Curriculum.Catalog.LessonPlayerMapping;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

public sealed class GetPublishedLessonQueryHandler(
    ILessonPlayerRepository repository,
    IUserSessionAccessor? userSession = null)
{
    public async Task<Outcome<PublishedLessonDto>> HandleAsync(
        Guid lessonId,
        Guid? userId = null,
        CancellationToken cancellationToken = default,
        string? locale = null)
    {
        var course = await repository.FindPublishedCourseContainingLessonAsync(lessonId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var publishedModules = course.Modules
            .Where(m => m.Status == PublicationStatus.Published)
            .OrderBy(m => m.Position)
            .ThenBy(m => m.Id)
            .ToArray();

        var normalizedLocale = !string.IsNullOrWhiteSpace(locale)
            ? locale.Trim().ToLowerInvariant()
            : userSession?.Current.UiLocale;
        IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string> locMap =
            new Dictionary<(string EntityType, Guid EntityId, string Field), string>();

        if (normalizedLocale is not null &&
            !string.Equals(normalizedLocale, course.InstructionLocale, StringComparison.OrdinalIgnoreCase))
        {
            var entityIds = new List<Guid> { course.Id };
            foreach (var mod in publishedModules)
            {
                entityIds.Add(mod.Id);
                foreach (var les in mod.Lessons.Where(l => l.Status == PublicationStatus.Published))
                {
                    entityIds.Add(les.Id);
                }
            }

            locMap = await repository.FindLocalizedTextsAsync(entityIds, normalizedLocale, cancellationToken);
        }

        string Resolve(string entityType, Guid entityId, string field, string fallback) =>
            locMap.TryGetValue((entityType, entityId, field), out var value) && !string.IsNullOrWhiteSpace(value)
                ? value
                : fallback;

        var orderedVisibleLessons = new List<(CourseModule Module, Lesson Lesson)>();
        var syllabus = new List<PublicSyllabusModuleDto>();

        foreach (var module in publishedModules)
        {
            var visibleLessons = module.Lessons
                .Where(l => l.Status == PublicationStatus.Published)
                .OrderBy(l => l.Position)
                .ThenBy(l => l.Id)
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
                Resolve("Module", module.Id, "title", module.Title),
                Resolve("Module", module.Id, "summary", module.Summary),
                module.Position,
                visibleLessons.Select(l => new PublicSyllabusLessonDto(
                    l.Id,
                    l.Slug,
                    Resolve("Lesson", l.Id, "title", l.Title),
                    Resolve("Lesson", l.Id, "summary", l.Summary),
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
            Resolve("Course", course.Id, "title", course.Title),
            course.TargetLanguage.Value,
            currentModule.Id,
            Resolve("Module", currentModule.Id, "title", currentModule.Title),
            currentLesson.Slug,
            Resolve("Lesson", currentLesson.Id, "title", currentLesson.Title),
            Resolve("Lesson", currentLesson.Id, "summary", currentLesson.Summary),
            currentLesson.TheoryText,
            currentLesson.ExamplesText,
            currentLesson.ContentJson,
            prevId,
            nextId,
            syllabus,
            progressDto,
            completedLessonIds,
            currentLesson.Version);
    }
}
