namespace LangLab.Api.Health;

public sealed record DependencyHealthDto(
    string Name,
    string Status,
    long LatencyMs,
    string Detail);
public sealed record SystemHealthSnapshotDto(
    string OverallStatus,
    DateTimeOffset CheckedAtUtc,
    IReadOnlyList<DependencyHealthDto> Dependencies);
public sealed record SystemStorageSnapshotDto(
    long MediaBytes,
    int MediaFilesCount,
    int UsersCount,
    int CoursesCount,
    int LessonsCount,
    int KnowledgeChunksCount,
    int AuditEntriesCount,
    DateTimeOffset CheckedAtUtc);
