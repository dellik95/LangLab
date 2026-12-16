using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class LearningActivity : Entity<Guid>, ILanguageScoped
{
    private LearningActivity() { }

    public Guid UserId { get; private set; }
    public Guid? LessonId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public LearningActivityKind Kind { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateOnly LocalDate { get; private set; }
    public string Timezone { get; private set; } = "UTC";
    public int DurationSec { get; private set; }
    public string? PayloadHash { get; private set; }
    public string EventId { get; private set; } = string.Empty;

    public static LearningActivity Create(
        Guid userId,
        Guid? lessonId,
        LanguageCode targetLanguage,
        LearningActivityKind kind,
        DateTimeOffset occurredAtUtc,
        DateOnly localDate,
        string timezone,
        int durationSec,
        string eventId,
        string? payloadHash = null) => new()
    {
        Id = Guid.CreateVersion7(),
        PayloadHash = payloadHash,
        UserId = userId,
        LessonId = lessonId,
        TargetLanguage = targetLanguage,
        Kind = kind,
        OccurredAtUtc = occurredAtUtc,
        LocalDate = localDate,
        Timezone = string.IsNullOrWhiteSpace(timezone) ? "UTC" : timezone.Trim(),
        DurationSec = Math.Clamp(durationSec, 0, ContentLimits.MaxActiveIntervalSeconds),
        EventId = eventId.Trim()
    };
}
