using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Content.Domain.Offline;

public sealed class OfflineSyncEvent : Entity<Guid>
{
    private OfflineSyncEvent() { }

    public Guid UserId { get; private set; }
    public string? PayloadHash { get; private set; }
    public string ClientEventId { get; private set; } = string.Empty;
    public Guid LessonId { get; private set; }
    public string Kind { get; private set; } = "lesson_progress"; // lesson_progress | exercise_attempt
    public string Status { get; private set; } = "Applied"; // Applied | Duplicate | RevokedAccess | StaleRevision | Invalid
    public string? Reason { get; private set; }
    public DateTimeOffset ProcessedAtUtc { get; private set; }

    public static OfflineSyncEvent Create(
        Guid userId,
        string clientEventId,
        Guid lessonId,
        string kind,
        string status,
        string? reason,
        DateTimeOffset processedAtUtc,
        string? payloadHash = null)
    {
        return new OfflineSyncEvent
        {
            Id = Guid.CreateVersion7(),
            PayloadHash = payloadHash,
            UserId = userId,
            ClientEventId = clientEventId.Trim(),
            LessonId = lessonId,
            Kind = string.IsNullOrWhiteSpace(kind) ? "lesson_progress" : kind.Trim().ToLowerInvariant(),
            Status = status,
            Reason = reason,
            ProcessedAtUtc = processedAtUtc
        };
    }
}
