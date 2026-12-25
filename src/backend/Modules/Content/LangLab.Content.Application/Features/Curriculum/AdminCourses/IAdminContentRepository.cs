using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public interface IAdminContentRepository
{
    Task<PagedCoursesResponse> SearchCoursesAsync(AdminCoursesQuery query, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseWithTreeAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseByIdAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<bool> CourseSlugExistsAsync(string slug, CancellationToken cancellationToken = default);
    Task<bool> HasPublishedVisibleLessonAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task AddCourseAsync(Course course, CancellationToken cancellationToken = default);
    Task<CourseModule?> FindModuleWithLessonsAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseModule>> GetCourseModulesOrderedAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task RemoveModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task ReorderModulesAsync(IReadOnlyList<CourseModule> orderedModules, CancellationToken cancellationToken = default);
    Task<Lesson?> FindLessonByIdAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<bool> LessonSlugExistsInModuleAsync(Guid moduleId, string slug, Guid? excludeLessonId, CancellationToken cancellationToken = default);
    Task<int> GetNextLessonPositionAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task RemoveLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task<AdminLessonPreviewDto?> FindLessonPreviewAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task MarkImportManuallyEditedAsync(Guid targetId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default);
}
