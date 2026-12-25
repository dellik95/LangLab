using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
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

public sealed class MailKitEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default)
    {
        var cfg = options.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(cfg.FromName, cfg.FromEmail));
        mime.To.Add(MailboxAddress.Parse(message.ToEmail));
        mime.Subject = message.Subject;
        if (message.MessageId is not null) mime.MessageId = message.MessageId;

        if (message.CustomHeaders is not null)
        {
            foreach (var (key, value) in message.CustomHeaders)
            {
                mime.Headers.Add(key, value);
            }
        }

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
        // SendAsync already received the server acknowledgement. A failed QUIT cannot undo it.
        try
        {
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or SmtpProtocolException
            or SmtpCommandException or System.Net.Sockets.SocketException)
        {
            // Disposing the client closes the transport.
        }
    }
}
