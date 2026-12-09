using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Localization;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Register;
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
        Assert.Single(sender.Sent);
        Assert.Contains("raw-secret-token", sender.Sent[0].TextBody);

        // Re-running must not send a second email
        var thirdPass = await processor.ProcessPendingBatchAsync();
        Assert.Equal(0, thirdPass);
        Assert.Single(sender.Sent);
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
