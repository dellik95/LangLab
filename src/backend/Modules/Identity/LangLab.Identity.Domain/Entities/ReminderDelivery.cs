using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class ReminderDelivery : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string ReminderType { get; private set; } = "DailyStudy";
    public string TargetLanguage { get; private set; } = "es";
    public string LocalDate { get; private set; } = string.Empty;
    public string Channel { get; private set; } = "Email";
    public DateTimeOffset SentAtUtc { get; private set; }

    private ReminderDelivery() { }

    public static ReminderDelivery Create(
        Guid userId,
        string reminderType,
        string targetLanguage,
        string localDate,
        string channel,
        DateTimeOffset sentAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        ReminderType = reminderType.Trim(),
        TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
        LocalDate = localDate.Trim(),
        Channel = channel.Trim(),
        SentAtUtc = sentAtUtc
    };
}
