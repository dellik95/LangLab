using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface ICoursePackages : ICmsChanges, IMediaReferences
{
    Task<Course?> FindCourseTreeByIdAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseTreeBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task AddCourseAsync(Course course, CancellationToken cancellationToken = default);
    Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task AddImportJobAsync(ContentImportJob job, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ContentImportJob>> GetRecentImportJobsAsync(int limit, CancellationToken cancellationToken = default);
}
