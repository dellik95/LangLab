using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using LangLab.Notifications.Application.Common.Constants;
using LangLab.Notifications.Application.Features.Reminders;
using LangLab.Notifications.Domain.Entities;
using LangLab.Notifications.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Notifications.Infrastructure.Email;

public sealed class NotificationsOutboxProcessor(
    NotificationsDbContext dbContext,
    IEmailSender emailSender,
    INotificationRecipientReader recipients,
    IOptions<PublicAppOptions> publicAppOptions,
    IClock clock,
    ILogger<NotificationsOutboxProcessor> logger) : INotificationsOutboxProcessor
{
    private const string EmailHandlerName = nameof(NotificationsOutboxProcessor);

    public async Task<int> ProcessPendingBatchAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var pending = await dbContext.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && m.Type == NotificationsOutboxConstants.StudyReminder &&
                (EF.Property<DateTimeOffset?>(m, NotificationsDeliveryPolicy.LeaseExpiryColumn) == null ||
                 EF.Property<DateTimeOffset?>(m, NotificationsDeliveryPolicy.LeaseExpiryColumn) <= now) &&
                m.RetryCount < NotificationsOutboxConstants.MaxOutboxRetries)
            .OrderBy(m => m.OccurredAtUtc).ThenBy(m => m.Id)
            .Take(NotificationsOutboxConstants.MaxOutboxBatchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0) return 0;
        var ids = pending.Select(m => m.Id).ToArray();
        var processed = await dbContext.ProcessedMessages.AsNoTracking()
            .Where(p => ids.Contains(p.MessageId) && p.HandlerName == EmailHandlerName)
            .Select(p => p.MessageId).ToHashSetAsync(cancellationToken);
        logger.LogInformation("Notification email batch size {Count}, oldest pending age {AgeSeconds}s",
            pending.Count, (now - pending[0].OccurredAtUtc).TotalSeconds);
        var count = 0;
        foreach (var message in pending)
        {
            if (await ProcessAsync(message, processed.Contains(message.Id), cancellationToken)) count++;
        }

        return count;
    }

    private async Task<bool> ProcessAsync(OutboxMessage message, bool handled, CancellationToken ct)
    {
        var entry = dbContext.Entry(message);
        var lease = entry.Property<Guid?>(NotificationsDeliveryPolicy.LeaseIdColumn);
        var expiry = entry.Property<DateTimeOffset?>(NotificationsDeliveryPolicy.LeaseExpiryColumn);
        var dispatch = entry.Property<bool?>(NotificationsDeliveryPolicy.DispatchStartedColumn);
        var uncertain = dispatch.CurrentValue == true;
        lease.CurrentValue = Guid.NewGuid();
        expiry.CurrentValue = clock.UtcNow + NotificationsDeliveryPolicy.LeaseDuration;
        dispatch.CurrentValue = uncertain;
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            return false;
        }

        string? failure = null;
        ReminderDelivery? delivery = null;
        if (!handled && uncertain)
        {
            failure = NotificationsDeliveryPolicy.Uncertain;
        }
        else if (!handled)
        {
            try
            {
                (var email, delivery) = await PrepareReminderAsync(message, ct);
                if (email is not null)
                {
                    dispatch.CurrentValue = true;
                    await dbContext.SaveChangesAsync(ct);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(NotificationsDeliveryPolicy.SendTimeout);
                    await emailSender.SendAsync(
                        email with { MessageId = $"{message.Id:N}@{NotificationsDeliveryPolicy.MessageIdDomain}" },
                        timeout.Token);
                }
            }
            catch (DbUpdateException)
            {
                throw;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var isTransportUncertain = ex is IOException or OperationCanceledException or
                    TimeoutException or System.Net.Sockets.SocketException ||
                    string.Equals(ex.GetType().FullName, "MailKit.Net.Smtp.SmtpProtocolException", StringComparison.Ordinal);
                failure = dispatch.CurrentValue == true && isTransportUncertain
                    ? NotificationsDeliveryPolicy.Uncertain
                    : ex.GetType().Name;
            }
        }

        var now = clock.UtcNow;
        if (failure is null)
        {
            message.ProcessedAtUtc = now;
            message.Error = null;
            if (delivery is not null) dbContext.ReminderDeliveries.Add(delivery);
            if (!handled)
                dbContext.ProcessedMessages.Add(new ProcessedMessage
                    { MessageId = message.Id, HandlerName = EmailHandlerName, ProcessedAtUtc = now });
        }
        else
        {
            message.RetryCount++;
            message.Error = failure;
            if (failure == NotificationsDeliveryPolicy.Uncertain)
                message.RetryCount = NotificationsOutboxConstants.MaxOutboxRetries;
            logger.LogWarning("Notification outbox {MessageId} delivery failed with {Error}", message.Id, failure);
        }

        lease.CurrentValue = null;
        expiry.CurrentValue = null;
        dispatch.CurrentValue = null;
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return failure is null && !handled;
    }

    private async Task<(TransactionalEmailMessage?, ReminderDelivery?)> PrepareReminderAsync(
        OutboxMessage message, CancellationToken ct)
    {
        var payload = JsonSerializer.Deserialize<StudyReminder>(message.PayloadJson)
            ?? throw new JsonException("Missing reminder.");
        var pref = await dbContext.ReminderPreferences.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == payload.UserId && p.EmailEnabled, ct);
        var now = clock.UtcNow;
        if (pref is null || message.OccurredAtUtc < now - NotificationsDeliveryPolicy.ReminderLifetime ||
            ReminderSchedule.DueDate(message.OccurredAtUtc, pref.Timezone, pref.PreferredLocalTime, pref.DaysOfWeekCsv) != payload.ScheduledDate ||
            ReminderSchedule.IsQuiet(now, pref)) return (null, null);
        var recipient = await recipients.FindActiveRecipientAsync(payload.UserId, ct);
        if (recipient is null) return (null, null);
        var url = publicAppOptions.Value.BaseUrl;
        var email = RemindersRules.BuildStudyReminderEmail(recipient.Email, recipient.DisplayName, recipient.UiLocale,
            url, RemindersRules.BuildUnsubscribeUrl(url, pref.UnsubscribeToken));
        return (email, ReminderDelivery.ForStudyEmail(payload.UserId, payload.ScheduledDate, clock.UtcNow));
    }
}
