using LangLab.Content.Contracts;

namespace LangLab.Content.Application.Speech;

public interface ISpeechCatalogReader
{
    Task<CourseAudioPrewarmSourceDto?> GetCoursePrewarmSourceAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<LexemeAudioSourceDto?> GetLexemeAudioSourceAsync(Guid lexemeId, CancellationToken cancellationToken = default);
}
