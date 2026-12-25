using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Notifications.Domain.Entities;

public sealed class ReminderDelivery : Entity<Guid>
{
    public const string DailyStudy = "DailyStudy";
    private const string EmailChannel = "Email";
    private const string AllLanguages = "*";

    public Guid UserId { get; private set; }
    public string ReminderType { get; private set; } = DailyStudy;
    public string TargetLanguage { get; private set; } = DefaultLocales.Spanish;
    public string LocalDate { get; private set; } = string.Empty;
    public string Channel { get; private set; } = EmailChannel;
    public DateTimeOffset SentAtUtc { get; private set; }

    private ReminderDelivery() { }

    public static string DateKey(DateOnly day) =>
        day.ToString("O", System.Globalization.CultureInfo.InvariantCulture);

    public static ReminderDelivery ForStudyEmail(Guid userId, DateOnly day, DateTimeOffset sentAtUtc) =>
        Create(userId, DailyStudy, AllLanguages, DateKey(day), EmailChannel, sentAtUtc);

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
        TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? DefaultLocales.Spanish : targetLanguage.Trim().ToLowerInvariant(),
        LocalDate = localDate.Trim(),
        Channel = channel.Trim(),
        SentAtUtc = sentAtUtc
    };
}
