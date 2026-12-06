using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Catalog;

public sealed record LessonProgressDto(
    Guid LessonId,
    int ProgressPercent,
    bool IsCompleted,
    string StateJson,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? LastSectionId = null,
    int ActiveDurationSec = 0);

public sealed record SaveLessonProgressRequest(
    int ProgressPercent,
    bool IsCompleted,
    string StateJson,
    string? LastSectionId = null);

public sealed record CourseProgressSummaryDto(
    Guid CourseId,
    string CourseSlug,
    int TotalLessons,
    int CompletedLessons,
    int ProgressPercent,
    IReadOnlyList<Guid> CompletedLessonIds);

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
    string? ContentJson,
    Guid? PreviousLessonId,
    Guid? NextLessonId,
    IReadOnlyList<PublicSyllabusModuleDto> Syllabus,
    LessonProgressDto? Progress,
    IReadOnlyList<Guid> CompletedLessonIds);

public interface ILessonPlayerRepository
{
    Task<Course?> FindPublishedCourseContainingLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<Course?> FindPublishedCourseBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> FindCompletedLessonIdsForCourseAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task<LessonProgress> UpsertLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc,
        string? lastSectionId = null,
        CancellationToken cancellationToken = default);
}

public sealed class LessonPlayerHandler(
    ILessonPlayerRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<PublishedLessonDto>> GetPublishedLessonAsync(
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

    public async Task<Outcome<LessonProgressDto>> SaveProgressAsync(
        Guid userId,
        Guid lessonId,
        SaveLessonProgressRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.StateJson.Length > ContentLimits.MaxProgressStateJsonLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "stateJson",
                $"Progress payload must be at most {ContentLimits.MaxProgressStateJsonLength} characters.");
        }

        var course = await repository.FindPublishedCourseContainingLessonAsync(lessonId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var saved = await repository.UpsertLessonProgressAsync(
            userId,
            lessonId,
            request.ProgressPercent,
            request.IsCompleted,
            request.StateJson,
            _timeProvider.GetUtcNow(),
            request.LastSectionId,
            cancellationToken);

        return ToDto(saved);
    }

    public async Task<Outcome<CourseProgressSummaryDto>> GetCourseProgressAsync(
        Guid userId,
        string courseSlug,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseBySlugAsync(courseSlug, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var visibleLessonIds = course.Modules
            .Where(m => m.Status == PublicationStatus.Published)
            .SelectMany(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .Select(l => l.Id)
            .ToHashSet();

        var completedIds = (await repository.FindCompletedLessonIdsForCourseAsync(userId, course.Id, cancellationToken))
            .Where(visibleLessonIds.Contains)
            .ToArray();

        var totalLessons = visibleLessonIds.Count;
        var percent = totalLessons == 0
            ? 0
            : (int)Math.Round((completedIds.Length * 100.0) / totalLessons, MidpointRounding.AwayFromZero);

        return new CourseProgressSummaryDto(
            course.Id,
            course.Slug,
            totalLessons,
            completedIds.Length,
            Math.Clamp(percent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent),
            completedIds);
    }

    private static LessonProgressDto ToDto(LessonProgress progress) =>
        new(
            progress.LessonId,
            progress.ProgressPercent,
            progress.IsCompleted,
            progress.StateJson,
            progress.UpdatedAtUtc,
            progress.CompletedAtUtc,
            progress.LastSectionId,
            progress.ActiveDurationSec);
}
