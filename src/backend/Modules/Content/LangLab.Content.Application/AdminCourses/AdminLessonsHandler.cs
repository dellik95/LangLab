using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.AdminCourses;

public sealed record CreateLessonRequest(
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int? Position = null);

public sealed record UpdateLessonRequest(
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position,
    PublicationStatus Status,
    int ExpectedVersion);

public sealed record AdminLessonPreviewDto(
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
    PublicationStatus Status,
    int Version,
    string? ContentJson = null);

public sealed class AdminLessonsHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminLessonDetailDto>> CreateAsync(
        Guid moduleId,
        CreateLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var module = await repository.FindModuleWithLessonsAsync(moduleId, cancellationToken);
        if (module is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ModuleNotFound, "Module not found.");
        }

        var slugOutcome = Slug.Create(request.Slug);
        if (slugOutcome.Value is DomainFailure slugFailure)
        {
            return slugFailure;
        }

        var slug = (Slug)slugOutcome.Value!;
        if (await repository.LessonSlugExistsInModuleAsync(moduleId, slug.Value, null, cancellationToken))
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LessonDuplicateSlug,
                $"Lesson with slug '{slug.Value}' already exists in this module.");
        }

        var position = request.Position is > 0
            ? request.Position.Value
            : await repository.GetNextLessonPositionAsync(moduleId, cancellationToken);

        var lessonOutcome = Lesson.Create(
            moduleId,
            slug,
            request.Title,
            request.Summary,
            request.TheoryText,
            request.ExamplesText,
            position);

        if (lessonOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var lesson = (Lesson)lessonOutcome.Value!;
        await repository.AddLessonAsync(lesson, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }

    public async Task<Outcome<AdminLessonDetailDto>> UpdateAsync(
        Guid lessonId,
        UpdateLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var lesson = await repository.FindLessonByIdAsync(lessonId, cancellationToken);
        if (lesson is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var updateOutcome = lesson.Update(
            request.Title,
            request.Summary,
            request.TheoryText,
            request.ExamplesText,
            request.Position,
            request.Status,
            request.ExpectedVersion,
            markManuallyEdited: true);

        if (updateOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.MarkImportManuallyEditedAsync(lesson.Id, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }

    public async Task<CommandOutcome> DeleteAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await repository.FindLessonByIdAsync(lessonId, cancellationToken);
        if (lesson is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        await repository.RemoveLessonAsync(lesson, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return Success.Value;
    }

    public async Task<Outcome<AdminLessonPreviewDto>> GetPreviewAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var preview = await repository.FindLessonPreviewAsync(lessonId, cancellationToken);
        if (preview is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        return preview;
    }

    public static AdminLessonDetailDto MapLesson(Lesson lesson) =>
        new(
            lesson.Id,
            lesson.ModuleId,
            lesson.Slug,
            lesson.Title,
            lesson.Summary,
            lesson.TheoryText,
            lesson.ExamplesText,
            lesson.Position,
            lesson.Status,
            lesson.Version,
            lesson.ContentJson,
            lesson.ReviewStatus,
            lesson.ReviewComment,
            lesson.IsDemoPreview);
}
