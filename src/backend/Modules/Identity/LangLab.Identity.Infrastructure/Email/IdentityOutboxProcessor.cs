using LangLab.BuildingBlocks.Application.Configuration;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Application.Reminders;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Email;

public sealed class IdentityOutboxProcessor(
    IdentityDbContext dbContext,
    IEmailSender emailSender,
    ILocalizationService localizationService,
    IOptions<PublicAppOptions> publicAppOptions,
    IClock clock,
    ILogger<IdentityOutboxProcessor> logger) : IIdentityOutboxProcessor
{
    private const string EmailHandlerName = nameof(IdentityOutboxProcessor);

    public async Task<int> ProcessPendingBatchAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var pending = await dbContext.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && OutboxMessageTypes.EmailTypes.Contains(m.Type) &&
                (EF.Property<DateTimeOffset?>(m, EmailDeliveryPolicy.LeaseExpiryColumn) == null ||
                 EF.Property<DateTimeOffset?>(m, EmailDeliveryPolicy.LeaseExpiryColumn) <= now) &&
                (m.RetryCount < IdentityApplicationConstants.MaxOutboxRetries ||
                 dbContext.SystemJobRuns.Any(j => j.Id == m.Id && (j.Status == nameof(SystemJobStatus.Queued) || j.Status == nameof(SystemJobStatus.Running)))))
            .OrderBy(m => m.OccurredAtUtc).ThenBy(m => m.Id)
            .Take(IdentityApplicationConstants.MaxOutboxBatchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0) return 0;
        var ids = pending.Select(m => m.Id).ToArray();
        var processed = await dbContext.ProcessedMessages.AsNoTracking()
            .Where(p => ids.Contains(p.MessageId) && p.HandlerName == EmailHandlerName)
            .Select(p => p.MessageId).ToHashSetAsync(cancellationToken);
        var jobs = await dbContext.SystemJobRuns.Where(j => ids.Contains(j.Id))
            .ToDictionaryAsync(j => j.Id, cancellationToken);
        logger.LogInformation("Email batch size {Count}, oldest pending age {AgeSeconds}s",
            pending.Count, (now - pending[0].OccurredAtUtc).TotalSeconds);
        var count = 0;
        foreach (var message in pending)
        {
            if (await ProcessAsync(message, jobs.GetValueOrDefault(message.Id), processed.Contains(message.Id), cancellationToken)) count++;
        }

        return count;
    }

    private async Task<bool> ProcessAsync(OutboxMessage message, SystemJobRun? job, bool handled, CancellationToken ct)
    {
        var entry = dbContext.Entry(message);
        var lease = entry.Property<Guid?>(EmailDeliveryPolicy.LeaseIdColumn);
        var expiry = entry.Property<DateTimeOffset?>(EmailDeliveryPolicy.LeaseExpiryColumn);
        var dispatch = entry.Property<bool?>(EmailDeliveryPolicy.DispatchStartedColumn);
        var uncertain = dispatch.CurrentValue == true && job?.Status != nameof(SystemJobStatus.Queued);
        lease.CurrentValue = Guid.NewGuid();
        expiry.CurrentValue = clock.UtcNow + EmailDeliveryPolicy.LeaseDuration;
        dispatch.CurrentValue = uncertain;
        job?.Start(clock.UtcNow);
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            if (job is not null) dbContext.Entry(job).State = EntityState.Detached;
            return false;
        }

        string? failure = null;
        ReminderDelivery? delivery = null;
        if (!handled && uncertain)
        {
            failure = EmailDeliveryPolicy.Uncertain;
        }
        else if (!handled)
        {
            try
            {
                TransactionalEmailMessage? email;
                if (message.Type == OutboxMessageTypes.StudyReminder)
                {
                    (email, delivery) = await PrepareReminderAsync(message, ct);
                }
                else
                {
                    email = BuildEmail(message);
                }

                if (email is not null)
                {
                    dispatch.CurrentValue = true;
                    await dbContext.SaveChangesAsync(ct);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(EmailDeliveryPolicy.SendTimeout);
                    await emailSender.SendAsync(email with { MessageId = $"{message.Id:N}@{EmailDeliveryPolicy.MessageIdDomain}" }, timeout.Token);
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
                failure = dispatch.CurrentValue == true && ex is IOException or OperationCanceledException or
                    TimeoutException or System.Net.Sockets.SocketException or MailKit.Net.Smtp.SmtpProtocolException
                    ? EmailDeliveryPolicy.Uncertain : ex.GetType().Name;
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
            if (failure == EmailDeliveryPolicy.Uncertain) message.RetryCount = IdentityApplicationConstants.MaxOutboxRetries;
            if (message.RetryCount >= IdentityApplicationConstants.MaxOutboxRetries && job is null)
            {
                job = SystemJobRun.Create(SystemJobRun.EmailDelivery, SystemJobRun.EmailBusinessKey(message.Id), SystemJobRun.NotificationQueue,
                    nameof(SystemJobStatus.Failed), message.RetryCount, failure, message.Id.ToString("N"), message.OccurredAtUtc, now, message.Id);
                dbContext.SystemJobRuns.Add(job);
            }
            logger.LogWarning("Outbox {MessageId} delivery failed with {Error}", message.Id, failure);
        }

        job?.Finish(now, failure);
        lease.CurrentValue = null;
        expiry.CurrentValue = null;
        dispatch.CurrentValue = null;
        // Never reinterpret a lost acknowledgement as a pre-send failure.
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
        if (pref is null || message.OccurredAtUtc < now - EmailDeliveryPolicy.ReminderLifetime ||
            ReminderSchedule.DueDate(message.OccurredAtUtc, pref.Timezone, pref.PreferredLocalTime, pref.DaysOfWeekCsv) != payload.ScheduledDate ||
            ReminderSchedule.IsQuiet(now, pref)) return (null, null);
        var recipient = await new RemindersRepository(dbContext).FindUserRecipientAsync(payload.UserId, ct);
        if (recipient is not { } target) return (null, null);
        var url = publicAppOptions.Value.BaseUrl;
        var email = RemindersRules.BuildStudyReminderEmail(target.Email, target.DisplayName, target.UiLocale,
            url, RemindersRules.BuildUnsubscribeUrl(url, pref.UnsubscribeToken));
        return (email, ReminderDelivery.ForStudyEmail(payload.UserId, payload.ScheduledDate, clock.UtcNow));
    }

    private TransactionalEmailMessage? BuildEmail(OutboxMessage message)
    {
        var baseUrl = publicAppOptions.Value.BaseUrl;

        return message.Type switch
        {
            OutboxMessageTypes.ActivationEmail =>
                JsonSerializer.Deserialize<ActivationEmailOutboxPayload>(message.PayloadJson) is { } activation
                    ? IdentityEmailTemplates.BuildActivationEmail(activation, baseUrl, localizationService)
                    : null,

            OutboxMessageTypes.PasswordResetEmail =>
                JsonSerializer.Deserialize<PasswordResetEmailOutboxPayload>(message.PayloadJson) is { } reset
                    ? IdentityEmailTemplates.BuildPasswordResetEmail(reset, baseUrl, localizationService)
                    : null,

            _ => null
        };
    }
}
