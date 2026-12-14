using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Infrastructure.Persistence;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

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
        var pending = await dbContext.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && m.RetryCount < IdentityApplicationConstants.MaxOutboxRetries)
            .OrderBy(m => m.OccurredAtUtc)
            .Take(IdentityApplicationConstants.MaxOutboxBatchSize)
            .ToListAsync(cancellationToken);

        var processedCount = 0;

        foreach (var message in pending)
        {
            var alreadyHandled = await dbContext.ProcessedMessages.AsNoTracking()
                .AnyAsync(p => p.MessageId == message.Id && p.HandlerName == EmailHandlerName, cancellationToken);

            if (alreadyHandled)
            {
                message.ProcessedAtUtc = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                var email = BuildEmail(message);
                if (email is not null)
                {
                    await emailSender.SendAsync(email, cancellationToken);
                }

                var now = clock.UtcNow;
                message.ProcessedAtUtc = now;
                message.Error = null;
                dbContext.ProcessedMessages.Add(new ProcessedMessage
                {
                    MessageId = message.Id,
                    HandlerName = EmailHandlerName,
                    ProcessedAtUtc = now
                });

                await dbContext.SaveChangesAsync(cancellationToken);
                processedCount++;
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.Error = ex.GetType().Name;
                await dbContext.SaveChangesAsync(cancellationToken);

                logger.LogWarning(
                    "Outbox message {MessageId} of type {MessageType} failed attempt {RetryCount}: {ErrorType}",
                    message.Id,
                    message.Type,
                    message.RetryCount,
                    ex.GetType().Name);
            }
        }

        return processedCount;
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
