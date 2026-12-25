using LangLab.BuildingBlocks.Application.Configuration;
using System.Net;
using System.Net.Sockets;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Identity.Application.Features.SystemOps;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Localization;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class OutboxEmailDeliveryTests
{
    [Fact]
    public async Task ProcessPendingBatchAsync_SendsOnceIdempotentlyAndRetriesTransientFailure()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"outbox-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        var payload = JsonSerializer.Serialize(new ActivationEmailOutboxPayload(
            Guid.CreateVersion7(),
            "student@langlab.eu",
            "Student",
            DefaultLocales.Ukrainian,
            "raw-secret-token",
            now.AddHours(24)));

        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = OutboxMessageTypes.ActivationEmail,
            PayloadJson = payload,
            OccurredAtUtc = now,
            DedupeKey = "test-activation-1"
        });
        await db.SaveChangesAsync();

        var sender = new FlakyEmailSender(failFirstAttempt: true);
        var processor = new IdentityOutboxProcessor(
            db,
            sender,
            new JsonResourceLocalizationService(),
            Options.Create(new PublicAppOptions { BaseUrl = "http://localhost:4200" }),
            new FixedClock(now),
            NullLogger<IdentityOutboxProcessor>.Instance);

        var firstPass = await processor.ProcessPendingBatchAsync();
        Assert.Equal(0, firstPass);
        Assert.Equal(1, (await db.OutboxMessages.SingleAsync()).RetryCount);

        var secondPass = await processor.ProcessPendingBatchAsync();
        Assert.Equal(1, secondPass);
        Assert.Equal($"{(await db.OutboxMessages.SingleAsync()).Id:N}@mail.langlab", Assert.Single(sender.Sent).MessageId);
        Assert.Contains("raw-secret-token", sender.Sent[0].TextBody);

        // Re-running must not send a second email
        var thirdPass = await processor.ProcessPendingBatchAsync();
        Assert.Equal(0, thirdPass);
        Assert.Single(sender.Sent);
    }

    [Fact]
    public async Task Uncertain_delivery_requires_operator_retry()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new IdentityDbContext(options);
        var now = DateTimeOffset.UtcNow;
        var clock = new FixedClock(now);
        var user = Guid.NewGuid();
        var message = new OutboxMessage
        {
            Type = OutboxMessageTypes.ActivationEmail,
            PayloadJson = JsonSerializer.Serialize(new ActivationEmailOutboxPayload(
                user, "test@example.org", "Name", "uk", "token", now.AddHours(1))),
            OccurredAtUtc = now
        };
        db.OutboxMessages.Add(message);
        db.Entry(message).Property<bool?>("EmailDispatchStarted").CurrentValue = true;
        db.Entry(message).Property<DateTimeOffset?>("EmailLeaseUntilUtc").CurrentValue = now.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.Equal(1, await db.OutboxMessages.CountAsync());
        var sender = new FlakyEmailSender(false);
        var processor = new IdentityOutboxProcessor(db, sender, new JsonResourceLocalizationService(),
            Options.Create(new PublicAppOptions { BaseUrl = "http://localhost:4200" }), clock,
            NullLogger<IdentityOutboxProcessor>.Instance);

        await processor.ProcessPendingBatchAsync();
        await processor.ProcessPendingBatchAsync();
        Assert.Empty(sender.Sent);
        var job = await db.SystemJobRuns.SingleAsync();
        Assert.Equal("DeliveryUncertain", job.ErrorMessage);
        var retry = new RetryJobCommandHandler(new SystemOpsRepository(db), clock);
        var result = await retry.HandleAsync(job.Id, user, "trace");
        Assert.Equal("Queued", Assert.IsType<RetryJobResultDto>(result.Value).Status);
        await processor.ProcessPendingBatchAsync();
        Assert.Equal("Succeeded", job.Status);
        Assert.Single(sender.Sent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Smtp_disconnect_after_data_never_causes_an_automatic_resend(bool acknowledged)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var sender = new MailKitEmailSender(Options.Create(new SmtpOptions
        {
            Host = IPAddress.Loopback.ToString(), Port = ((IPEndPoint)server.LocalEndpoint).Port
        }));
        var now = DateTimeOffset.UtcNow;
        await using var db = new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var message = new OutboxMessage
        {
            Type = OutboxMessageTypes.ActivationEmail, OccurredAtUtc = now,
            PayloadJson = JsonSerializer.Serialize(new ActivationEmailOutboxPayload(
                Guid.NewGuid(), "test@example.com", "Test", "uk", "token", now.AddHours(1)))
        };
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
        var processor = new IdentityOutboxProcessor(db, sender, new JsonResourceLocalizationService(),
            Options.Create(new PublicAppOptions { BaseUrl = "http://localhost:4200" }), new FixedClock(now),
            NullLogger<IdentityOutboxProcessor>.Instance);

        var delivery = processor.ProcessPendingBatchAsync(timeout.Token);
        using (var socket = await server.AcceptTcpClientAsync(timeout.Token))
        {
            using var stream = socket.GetStream();
            using var input = new StreamReader(stream);
            using var output = new StreamWriter(stream) { NewLine = "\r\n", AutoFlush = true };
            await output.WriteLineAsync("220 localhost");
            foreach (var command in new[] { "EHLO", "MAIL FROM", "RCPT TO", "DATA" })
            {
                Assert.StartsWith(command, await input.ReadLineAsync(timeout.Token));
                await output.WriteLineAsync(command == "DATA" ? "354 Send data" : "250 OK");
            }
            string? line;
            do
            {
                line = await input.ReadLineAsync(timeout.Token);
                Assert.NotNull(line);
            } while (line != ".");
            if (acknowledged) await output.WriteLineAsync("250 Accepted");
            // Disconnect either before the DATA acknowledgement or before the reply to QUIT.
        }
        await delivery;
        server.Stop();
        Assert.Equal(0, await processor.ProcessPendingBatchAsync(timeout.Token));
        Assert.Equal(acknowledged, message.ProcessedAtUtc.HasValue);
        if (acknowledged)
            Assert.Empty(await db.SystemJobRuns.ToListAsync());
        else
            Assert.Equal("DeliveryUncertain", (await db.SystemJobRuns.SingleAsync()).ErrorMessage);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class FlakyEmailSender(bool failFirstAttempt) : IEmailSender
    {
        private bool _shouldFail = failFirstAttempt;
        public List<TransactionalEmailMessage> Sent { get; } = [];

        public Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default)
        {
            if (_shouldFail)
            {
                _shouldFail = false;
                throw new InvalidOperationException("Simulated SMTP outage");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
