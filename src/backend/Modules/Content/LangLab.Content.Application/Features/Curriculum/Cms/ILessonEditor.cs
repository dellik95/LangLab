using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface ILessonEditor : ILessonContext, ICmsChanges, IMediaReferences
{
    Task<(CourseModule Module, Course Course)?> FindModuleWithCourseAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Lesson>> GetModuleLessonsOrderedAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<int> GetNextRevisionNumberAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task AddRevisionAsync(LessonRevision revision, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LessonRevision>> GetLessonRevisionsAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<LessonRevision?> FindRevisionByIdAsync(Guid lessonId, Guid revisionId, CancellationToken cancellationToken = default);
}
