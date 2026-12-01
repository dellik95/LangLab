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

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";
    public string Host { get; init; } = "localhost";
    public int Port { get; init; } = 1025;
    public string FromEmail { get; init; } = "no-reply@langlab.local";
    public string FromName { get; init; } = "LangLab";
    public string? Username { get; init; }
    public string? Password { get; init; }
    public bool UseSsl { get; init; }
}

public sealed class PublicAppOptions
{
    public const string SectionName = "PublicApp";
    public string BaseUrl { get; init; } = "http://localhost:4200";
}

public sealed record PasswordResetEmailOutboxPayload(
    Guid UserId,
    string Email,
    string DisplayName,
    string UiLocale,
    string RawToken,
    DateTimeOffset ExpiresAtUtc);

public sealed class MailKitEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default)
    {
        var cfg = options.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(cfg.FromName, cfg.FromEmail));
        mime.To.Add(MailboxAddress.Parse(message.ToEmail));
        mime.Subject = message.Subject;

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = message.HtmlBody,
            TextBody = message.TextBody
        };
        mime.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient();
        var socketOptions = cfg.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(cfg.Host, cfg.Port, socketOptions, cancellationToken);

        if (!string.IsNullOrWhiteSpace(cfg.Username))
        {
            await client.AuthenticateAsync(cfg.Username, cfg.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(new SendRequest(mime), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

public static class IdentityEmailTemplates
{
    private const string VerifyPath = "/auth/verify-email";
    private const string ResetPath = "/auth/reset-password";

    public static TransactionalEmailMessage BuildActivationEmail(
        ActivationEmailOutboxPayload payload,
        string publicBaseUrl)
    {
        var link = $"{publicBaseUrl.TrimEnd('/')}{VerifyPath}?token={Uri.EscapeDataString(payload.RawToken)}";
        var isEnglish = string.Equals(payload.UiLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase);

        var subject = isEnglish
            ? "Confirm your LangLab email address"
            : "Підтвердіть електронну пошту в LangLab";

        var textBody = isEnglish
            ? $"Hello {payload.DisplayName},\n\nConfirm your email by opening this link:\n{link}\n\nThis link expires in {IdentityApplicationConstants.VerificationTokenExpiryHours} hours."
            : $"Вітаємо, {payload.DisplayName}!\n\nПідтвердіть електронну пошту за посиланням:\n{link}\n\nПосилання дійсне {IdentityApplicationConstants.VerificationTokenExpiryHours} год.";

        var htmlBody = isEnglish
            ? $"<p>Hello {System.Net.WebUtility.HtmlEncode(payload.DisplayName)},</p><p><a href=\"{link}\">Confirm your email</a></p><p>Link expires in {IdentityApplicationConstants.VerificationTokenExpiryHours} hours.</p>"
            : $"<p>Вітаємо, {System.Net.WebUtility.HtmlEncode(payload.DisplayName)}!</p><p><a href=\"{link}\">Підтвердити електронну пошту</a></p><p>Посилання дійсне {IdentityApplicationConstants.VerificationTokenExpiryHours} год.</p>";

        return new TransactionalEmailMessage(payload.Email, subject, htmlBody, textBody);
    }

    public static TransactionalEmailMessage BuildPasswordResetEmail(
        PasswordResetEmailOutboxPayload payload,
        string publicBaseUrl)
    {
        var link = $"{publicBaseUrl.TrimEnd('/')}{ResetPath}?token={Uri.EscapeDataString(payload.RawToken)}";
        var isEnglish = string.Equals(payload.UiLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase);

        var subject = isEnglish
            ? "Reset your LangLab password"
            : "Відновлення пароля LangLab";

        var textBody = isEnglish
            ? $"Hello {payload.DisplayName},\n\nReset your password using this link:\n{link}\n\nThis link expires in {IdentityApplicationConstants.PasswordResetTokenExpiryHours} hours."
            : $"Вітаємо, {payload.DisplayName}!\n\nВстановіть новий пароль за посиланням:\n{link}\n\nПосилання дійсне {IdentityApplicationConstants.PasswordResetTokenExpiryHours} год.";

        var htmlBody = isEnglish
            ? $"<p>Hello {System.Net.WebUtility.HtmlEncode(payload.DisplayName)},</p><p><a href=\"{link}\">Reset password</a></p>"
            : $"<p>Вітаємо, {System.Net.WebUtility.HtmlEncode(payload.DisplayName)}!</p><p><a href=\"{link}\">Відновити пароль</a></p>";

        return new TransactionalEmailMessage(payload.Email, subject, htmlBody, textBody);
    }
}

public interface IIdentityOutboxProcessor
{
    Task<int> ProcessPendingBatchAsync(CancellationToken cancellationToken = default);
}

public sealed class IdentityOutboxProcessor(
    IdentityDbContext dbContext,
    IEmailSender emailSender,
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
                    ? IdentityEmailTemplates.BuildActivationEmail(activation, baseUrl)
                    : null,

            OutboxMessageTypes.PasswordResetEmail =>
                JsonSerializer.Deserialize<PasswordResetEmailOutboxPayload>(message.PayloadJson) is { } reset
                    ? IdentityEmailTemplates.BuildPasswordResetEmail(reset, baseUrl)
                    : null,

            _ => null
        };
    }
}

public sealed class IdentityOutboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<IdentityOutboxBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<IIdentityOutboxProcessor>();
                await processor.ProcessPendingBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogDebug("Identity outbox poll skipped: {ErrorType}", ex.GetType().Name);
            }
        }
    }
}
