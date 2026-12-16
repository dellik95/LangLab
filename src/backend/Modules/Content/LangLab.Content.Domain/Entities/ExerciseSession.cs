using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ExerciseSession : Entity<Guid>, ILanguageScoped
{
    private readonly List<ExerciseSessionItem> _items = [];
    private readonly List<ExerciseAttempt> _attempts = [];

    private ExerciseSession() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid? LessonId { get; private set; }
    public string? CourseSlug { get; private set; }
    public string Mode { get; private set; } = "mixed";
    public ExerciseSessionStatus Status { get; private set; } = ExerciseSessionStatus.InProgress;
    public Guid? SourceSessionId { get; private set; }
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset LastActivityAtUtc { get; private set; }
    public int TotalItems { get; private set; }
    public int CorrectItems { get; private set; }
    public int ScorePercent { get; private set; }
    public int XpAwarded { get; private set; }

    public IReadOnlyCollection<ExerciseSessionItem> Items => _items.AsReadOnly();
    public IReadOnlyCollection<ExerciseAttempt> Attempts => _attempts.AsReadOnly();

    public static ExerciseSession Create(
        Guid userId,
        LanguageCode targetLanguage,
        string mode,
        DateTimeOffset nowUtc,
        Guid? lessonId = null,
        string? courseSlug = null,
        Guid? sourceSessionId = null,
        Guid? sessionId = null) => new()
    {
        Id = sessionId ?? Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        LessonId = lessonId,
        CourseSlug = string.IsNullOrWhiteSpace(courseSlug) ? null : courseSlug.Trim(),
        Mode = string.IsNullOrWhiteSpace(mode) ? "mixed" : mode.Trim().ToLowerInvariant(),
        Status = ExerciseSessionStatus.InProgress,
        SourceSessionId = sourceSessionId,
        StartedAtUtc = nowUtc,
        LastActivityAtUtc = nowUtc,
        TotalItems = 0,
        CorrectItems = 0,
        ScorePercent = 0,
        XpAwarded = 0
    };

    public ExerciseSessionItem AddItem(
        Guid exerciseId,
        int exerciseVersion,
        ExerciseType exerciseType,
        AccentPolicy accentPolicy,
        string promptSnapshotJson,
        string answerKeySnapshotJson,
        int position)
    {
        var item = ExerciseSessionItem.Create(
            Id,
            exerciseId,
            exerciseVersion,
            exerciseType,
            accentPolicy,
            promptSnapshotJson,
            answerKeySnapshotJson,
            position);
        _items.Add(item);
        TotalItems = _items.Count;
        return item;
    }

    public void Touch(DateTimeOffset nowUtc)
    {
        LastActivityAtUtc = nowUtc;
    }

    public void MarkAbandonedIfExpired(DateTimeOffset nowUtc)
    {
        if (Status == ExerciseSessionStatus.InProgress &&
            nowUtc - LastActivityAtUtc > TimeSpan.FromDays(ExerciseLimits.SessionAbandonDays))
        {
            Status = ExerciseSessionStatus.Abandoned;
        }
    }

    public void Complete(int correctItems, int scorePercent, int xpAwarded, DateTimeOffset nowUtc)
    {
        Status = ExerciseSessionStatus.Completed;
        CorrectItems = Math.Clamp(correctItems, 0, TotalItems);
        ScorePercent = Math.Clamp(scorePercent, 0, 100);
        XpAwarded = Math.Max(0, xpAwarded);
        CompletedAtUtc ??= nowUtc;
        LastActivityAtUtc = nowUtc;
    }
}
