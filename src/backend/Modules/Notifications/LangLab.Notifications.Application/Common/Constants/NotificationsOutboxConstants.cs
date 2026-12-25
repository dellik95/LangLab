namespace LangLab.Notifications.Application.Common.Constants;

public static class NotificationsOutboxConstants
{
    public const int MaxOutboxBatchSize = 50;
    public const int MaxOutboxRetries = 5;
    public const string StudyReminder = "notifications.email.daily_study";

    public static string StudyPrefix(Guid userId) => $"study:{userId:N}:";
}
