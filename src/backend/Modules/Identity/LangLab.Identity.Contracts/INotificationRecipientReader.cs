namespace LangLab.Identity.Contracts;

public sealed record NotificationRecipient(
    Guid UserId,
    string Email,
    string DisplayName,
    string UiLocale,
    string Timezone);

public interface INotificationRecipientReader
{
    Task<NotificationRecipient?> FindActiveRecipientAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, NotificationRecipient>> GetActiveRecipientsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
}
