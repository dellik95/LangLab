using System.Text.Json;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LangLab.Billing.Infrastructure.Outbox;

public sealed class BillingPlanDispatcher(
    BillingDbContext db,
    IUserBillingPlanSync receiver,
    IClock clock,
    ILogger<BillingPlanDispatcher> logger) : IBillingPlanDispatcher
{
    private const int MaxBackoffSeconds = 900;
    private const int InitialBackoffSeconds = 5;
    private const int MaxBackoffExponent = 8;
    private const int JitterSeconds = 5;

    public async Task<bool> TryDeliverAsync(Guid messageId, CancellationToken cancellationToken)
    {
        try
        {
            var message = await db.OutboxMessages.FindAsync([messageId], cancellationToken);
            if (message is null || message.Type != BillingPlanMessages.Type) return false;
            if (message.ProcessedAtUtc.HasValue) return true;
            var entry = db.Entry(message);
            if (entry.Property<bool>(BillingPlanMessages.Review).CurrentValue
                || entry.Property<DateTimeOffset?>(BillingPlanMessages.NextAttempt).CurrentValue > clock.UtcNow)
                return false;

            var update = Parse(message);
            if (update is null)
                return await RecordFailureAsync(message, "InvalidPayload", review: true, cancellationToken);

            BillingPlanResult result;
            try
            {
                result = await receiver.ApplyAsync(update, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                return await RecordFailureAsync(message, ex.GetType().Name, review: false, cancellationToken);
            }

            if (result is not (BillingPlanResult.Applied or BillingPlanResult.AlreadyHandled or BillingPlanResult.Superseded))
                return await RecordFailureAsync(message, result.ToString(), review: true, cancellationToken);

            // Never acknowledge delivery before Identity has committed its inbox entry.
            var receipt = await db.WebhookEvents.FindAsync([messageId], cancellationToken);
            if (receipt?.Status == BillingWebhookEvent.PendingPlanSync)
                receipt.MarkProcessed(clock.UtcNow);

            message.ProcessedAtUtc = clock.UtcNow;
            message.Error = null;
            entry.Property<DateTimeOffset?>(BillingPlanMessages.NextAttempt).CurrentValue = null;
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A second replica may have acknowledged the message or scheduled a retry.
            db.ChangeTracker.Clear();
            return await db.OutboxMessages.AsNoTracking().AnyAsync(m =>
                m.Id == messageId && m.ProcessedAtUtc != null, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A failed acknowledgement must never be saved later with unrelated changes.
            db.ChangeTracker.Clear();
            logger.LogWarning("Billing delivery {MessageId} remains unconfirmed after {ErrorType}",
                messageId, ex.GetType().Name);
            return false;
        }
    }

    private static BillingPlanUpdate? Parse(OutboxMessage message)
    {
        try
        {
            var update = JsonSerializer.Deserialize<BillingPlanUpdate>(message.PayloadJson);
            return update is { Revision: > 0 } && update.MessageId == message.Id
                && update.UserId != Guid.Empty && update.ChangedSubscriptionId != Guid.Empty
                && PlanCodes.IsValid(update.PlanCode) ? update : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<bool> RecordFailureAsync(OutboxMessage message, string reason, bool review, CancellationToken ct)
    {
        message.Error = reason;
        message.RetryCount++;
        DateTimeOffset? next = review ? null : clock.UtcNow.AddSeconds(
            Math.Min(MaxBackoffSeconds, InitialBackoffSeconds << Math.Min(message.RetryCount - 1, MaxBackoffExponent))
            + Random.Shared.Next(JitterSeconds));
        db.Entry(message).Property<DateTimeOffset?>(BillingPlanMessages.NextAttempt).CurrentValue = next;
        db.Entry(message).Property<bool>(BillingPlanMessages.Review).CurrentValue = review;
        await db.SaveChangesAsync(ct);
        logger.LogWarning("Billing delivery {MessageId} attempt {Attempt} failed with {Reason}. Review {Review}, next {NextAttempt}",
            message.Id, message.RetryCount, reason, review, next);
        return false;
    }
}
