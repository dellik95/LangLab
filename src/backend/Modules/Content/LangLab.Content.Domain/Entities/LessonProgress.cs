using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Events;

namespace LangLab.Content.Domain.Entities;

public sealed class LessonProgress : Entity<Guid>
{
    private LessonProgress() { }

    public Guid UserId { get; private set; }
    public Guid LessonId { get; private set; }
    public int ProgressPercent { get; private set; }
    public bool IsCompleted { get; private set; }
    public string? LastSectionId { get; private set; }
    public int ActiveDurationSec { get; private set; }
    public int Version { get; private set; } = 1;
    public Guid TrainerGeneration { get; private set; }
    public string StateJson { get; private set; } = "{}";
    public DateTimeOffset? LastActionAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public static LessonProgress Create(
        Guid userId,
        Guid lessonId,
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc,
        string? lastSectionId = null,
        int activeDurationSec = 0)
    {
        var clampedPercent = Math.Clamp(progressPercent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
        var completed = isCompleted || clampedPercent >= ContentLimits.MaxProgressPercent;
        var progress = new LessonProgress
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            LessonId = lessonId,
            ProgressPercent = completed ? ContentLimits.MaxProgressPercent : clampedPercent,
            IsCompleted = completed,
            LastSectionId = NormalizeSection(lastSectionId),
            ActiveDurationSec = Math.Clamp(activeDurationSec, 0, ContentLimits.MaxActiveIntervalSeconds),
            Version = 1,
            StateJson = string.IsNullOrWhiteSpace(stateJson) ? "{}" : stateJson,
            UpdatedAtUtc = nowUtc,
            CompletedAtUtc = completed ? nowUtc : null
        };
        if (completed)
        {
            progress.RaiseDomainEvent(new LessonCompletedDomainEvent(Guid.CreateVersion7(), userId, lessonId, nowUtc));
        }
        return progress;
    }

    public bool Update(
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc,
        string? lastSectionId = null,
        int additionalDurationSec = 0,
        bool resetTrainer = false)
    {
        var clampedPercent = Math.Clamp(progressPercent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
        var wasCompleted = IsCompleted;
        var completed = (wasCompleted && !resetTrainer) || isCompleted || clampedPercent >= ContentLimits.MaxProgressPercent;

        // Only an explicit trainer reset can reopen a lesson or lower its saved percentage.
        ProgressPercent = completed
            ? ContentLimits.MaxProgressPercent
            : Math.Max(resetTrainer ? 0 : ProgressPercent, clampedPercent);
        IsCompleted = completed;

        if (!string.IsNullOrWhiteSpace(lastSectionId))
        {
            LastSectionId = NormalizeSection(lastSectionId);
        }

        if (additionalDurationSec > 0)
        {
            ActiveDurationSec += Math.Min(additionalDurationSec, ContentLimits.MaxActiveIntervalSeconds);
        }

        if (!string.IsNullOrWhiteSpace(stateJson))
        {
            StateJson = stateJson;
        }

        UpdatedAtUtc = nowUtc;
        Version++;

        CompletedAtUtc = completed ? CompletedAtUtc ?? nowUtc : null;

        var newlyCompleted = !wasCompleted && completed;
        if (newlyCompleted)
        {
            RaiseDomainEvent(new LessonCompletedDomainEvent(Guid.CreateVersion7(), UserId, LessonId, nowUtc));
        }
        return newlyCompleted;
    }

    public void RecordActionTime(DateTimeOffset timestamp, bool reset = false, string? eventId = null)
    {
        LastActionAtUtc = timestamp.ToUniversalTime();
        if (reset) TrainerGeneration = Guid.TryParse(eventId, out var id) && id != Guid.Empty ? id : Guid.CreateVersion7();
    }

    private static string? NormalizeSection(string? section)
    {
        if (string.IsNullOrWhiteSpace(section))
        {
            return null;
        }

        var trimmed = section.Trim();
        return trimmed.Length <= ContentLimits.LastSectionIdMaxLength
            ? trimmed
            : trimmed[..ContentLimits.LastSectionIdMaxLength];
    }
}
