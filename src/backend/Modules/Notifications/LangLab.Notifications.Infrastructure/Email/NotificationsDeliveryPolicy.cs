namespace LangLab.Notifications.Infrastructure.Email;

internal static class NotificationsDeliveryPolicy
{
    internal const string LeaseIdColumn = "EmailLeaseId";
    internal const string LeaseExpiryColumn = "EmailLeaseUntilUtc";
    internal const string DispatchStartedColumn = "EmailDispatchStarted";
    internal const string Uncertain = "DeliveryUncertain";
    internal const string MessageIdDomain = "mail.langlab";
    internal static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan SendTimeout = TimeSpan.FromMinutes(2);
    internal static readonly TimeSpan ReminderLifetime = TimeSpan.FromHours(1);
}
