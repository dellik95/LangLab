namespace LangLab.Notifications.Infrastructure.Email;

public interface INotificationsOutboxProcessor
{
    Task<int> ProcessPendingBatchAsync(CancellationToken cancellationToken = default);
}
