namespace LangLab.Content.Contracts;

public sealed record CachedSpeechAudioDto(
    string ContentHash,
    string ContentType,
    byte[] AudioData);

public sealed record SpeechPlaybackUrl(Uri Url, DateTimeOffset ExpiresAt);

public interface ISpeechBlobStore
{
    Task<int?> FindSizeAsync(string hash, CancellationToken ct);
    Task UploadAsync(string hash, byte[] audio, CancellationToken ct);
    Task<SpeechPlaybackUrl> GetPlaybackUrlAsync(string hash, CancellationToken ct);
}

public sealed record SaveSpeechAudioCommand(
    string ContentHash,
    string Language,
    string Voice,
    string NormalizedText,
    string ContentType,
    int ByteSize,
    string Provider,
    string? ExistingHash);

public sealed record LexemeAudioSourceDto(
    Guid LexemeId,
    string Text,
    string TargetLanguage);

public sealed record CourseAudioPrewarmSourceDto(
    string TargetLanguage,
    IReadOnlyList<string> Texts);

public interface ISpeechAudioCacheStore
{
    Task<IAsyncDisposable> LockAsync(string contentHash, CancellationToken cancellationToken);
    Task<CachedSpeechAudioDto?> FindByHashAsync(string contentHash, string legacyHash, string provider, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetExistingHashesAsync(IEnumerable<string> contentHashes, string provider, CancellationToken cancellationToken = default);
    Task SaveAsync(SaveSpeechAudioCommand command, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetCourseListenableTextsAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<CourseAudioPrewarmSourceDto?> GetCoursePrewarmSourceAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<LexemeAudioSourceDto?> GetLexemeAudioSourceAsync(Guid lexemeId, CancellationToken cancellationToken = default);
}

public sealed record PublishedLessonRefDto(
    Guid LessonId,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string LessonTitle,
    string LevelCode,
    int EstimatedMinutes);

/// <summary>
/// Cross-module read-only contract allowing AI Study Planner (#43) to validate generated
/// lesson references strictly against published courses and lessons.
/// </summary>
public interface IPublishedLessonCatalogReader
{
    Task<IReadOnlyList<PublishedLessonRefDto>> GetPublishedLessonsAsync(
        string targetLanguage,
        CancellationToken cancellationToken = default);
}
