using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Domain.Entities;

public sealed class StudyPlanItem
{
    public Guid Id { get; private set; }
    public Guid StudyPlanId { get; private set; }
    public DateOnly ScheduledDate { get; private set; }
    public int DayIndex { get; private set; }
    public int Position { get; private set; }
    public string ActivityType { get; private set; } = "lesson";
    public string Title { get; private set; } = string.Empty;
    public Guid? ContentId { get; private set; }
    public string RoutePath { get; private set; } = "/app/courses";
    public int Minutes { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public bool IsCompleted { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    private StudyPlanItem() { }

    public static StudyPlanItem Create(
        Guid studyPlanId,
        DateOnly scheduledDate,
        int dayIndex,
        int position,
        string activityType,
        string title,
        Guid? contentId,
        string routePath,
        int minutes,
        string reason) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            StudyPlanId = studyPlanId,
            ScheduledDate = scheduledDate,
            DayIndex = dayIndex,
            Position = position,
            ActivityType = activityType.Trim().ToLowerInvariant(),
            Title = title.Trim(),
            ContentId = contentId,
            RoutePath = routePath.Trim(),
            Minutes = Math.Max(1, minutes),
            Reason = reason.Trim(),
            IsCompleted = false
        };

    public void ToggleCompleted(DateTimeOffset nowUtc)
    {
        IsCompleted = !IsCompleted;
        CompletedAtUtc = IsCompleted ? nowUtc : null;
    }
}
