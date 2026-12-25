namespace LangLab.Content.Contracts;

public sealed record CourseAudioPrewarmSourceDto(string TargetLanguage, IReadOnlyList<string> Texts);
public sealed record LexemeAudioSourceDto(Guid LexemeId, string Text, string TargetLanguage);

public interface ISpeechSourceCatalogReader
{
    Task<CourseAudioPrewarmSourceDto?> GetCoursePrewarmSourceAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<LexemeAudioSourceDto?> GetLexemeAudioSourceAsync(Guid lexemeId, CancellationToken cancellationToken = default);
}
