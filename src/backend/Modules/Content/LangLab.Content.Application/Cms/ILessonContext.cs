using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public interface ILessonContext
{
    Task<(Lesson Lesson, CourseModule Module, Course Course)?> FindLessonWithContextAsync(Guid lessonId, CancellationToken cancellationToken = default);
}
