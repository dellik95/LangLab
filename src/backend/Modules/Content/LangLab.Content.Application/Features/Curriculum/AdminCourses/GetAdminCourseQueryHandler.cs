using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminCoursesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class GetAdminCourseQueryHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminCourseDetailDto>> HandleAsync(Guid courseId, CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseWithTreeAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return MapDetail(course);
    }
}
