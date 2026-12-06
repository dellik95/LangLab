namespace LangLab.Ai.Contracts;

public sealed record KnowledgeIndexDocument(
    Guid CourseId,
    Guid LessonId,
    Guid? RevisionId,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Visibility,
    string Title,
    string FullText);

public sealed record KnowledgeSearchHitDto(
    Guid ChunkId,
    Guid CourseId,
    Guid LessonId,
    Guid? RevisionId,
    string TargetLanguage,
    string LevelCode,
    string Title,
    string Excerpt,
    double Score);

public interface IKnowledgeIndexSynchronizer
{
    Task<int> UpsertLessonAsync(KnowledgeIndexDocument document, CancellationToken cancellationToken = default);
    Task<int> ArchiveLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
}
