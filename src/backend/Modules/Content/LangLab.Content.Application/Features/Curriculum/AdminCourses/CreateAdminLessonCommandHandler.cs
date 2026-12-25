using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminLessonMapping;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class CreateAdminLessonCommandHandler(IAdminContentRepository repository, ICmsRepository cms)
{
    public async Task<Outcome<AdminLessonDetailDto>> HandleAsync(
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

        if (module.Lessons.Any(l => l.Position == position))
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.ModuleVersionConflict, "Lesson position is occupied.");

        var contentError = await LessonBlocksValidator.ValidateAsync(request.ContentJson, cms, cancellationToken);
        if (contentError is not null) return (DomainFailure)ValidationFailure.ForField("contentJson", contentError);

        var lessonOutcome = Lesson.Create(
            moduleId,
            slug,
            request.Title,
            request.Summary,
            request.TheoryText,
            request.ExamplesText,
            position, contentJson: request.ContentJson);

        if (lessonOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var lesson = (Lesson)lessonOutcome.Value!;
        module.RecordLessonOrderChange();
        await repository.AddLessonAsync(lesson, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
