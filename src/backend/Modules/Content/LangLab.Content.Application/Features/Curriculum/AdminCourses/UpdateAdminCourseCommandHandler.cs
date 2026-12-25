using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminCoursesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class UpdateAdminCourseCommandHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminCourseDetailDto>> HandleAsync(
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseWithTreeAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var levelOutcome = Level.Create(request.LevelScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var instructionLocale = NormalizeInstructionLocale(request.InstructionLocale);
        if (instructionLocale is null)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.InstructionLocale,
                "Instruction locale must be 'uk' or 'en'.");
        }

        var updateOutcome = course.UpdateMetadata(
            request.Title,
            request.Summary,
            (Level)levelOutcome.Value!,
            instructionLocale,
            request.CoverUrl,
            request.ExpectedVersion,
            request.Program);

        if (updateOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return MapDetail(course);
    }
}
