using System.Text.Json;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Translation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Translation.Tests;

public sealed class TranslationDeliveryTests
{
    [Theory]
    [InlineData("Azure", "https://api-eur.cognitive.microsofttranslator.com")]
    [InlineData("Google", "https://translate-eu.googleapis.com")]
    public void Administration_and_transport_use_the_same_origin(string name, string expected)
    {
        var policy = new TranslationEndpoints();
        Assert.True(policy.IsAllowed(name, ""));
        Assert.True(policy.IsAllowed(name, expected));
        Assert.False(policy.IsAllowed(name, expected, "global"));
        Assert.False(policy.IsAllowed(name, expected, "eastus"));
        Assert.True(policy.IsAllowed(name, expected, name == "Google" ? "europe-west1" : "westeurope"));
        Assert.Equal(expected, TranslationEndpoints.Resolve(name, ""));
        Assert.Equal(expected, TranslationEndpoints.Resolve(name, expected));
        foreach (var other in new[] { expected + ".invalid", expected + "/path", "https://other.invalid" })
        {
            Assert.False(policy.IsAllowed(name, other));
            Assert.Throws<InvalidOperationException>(() => TranslationEndpoints.Resolve(name, other));
        }
    }

    [Fact]
    public async Task Backoff_survives_restart_and_a_bad_payload_does_not_block_delivery()
    {
        var options = new DbContextOptionsBuilder<TranslationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var clock = new TestClock();
        var identity = new IdentityProbe();
        TranslationAuditDispatcher Dispatcher(TranslationDbContext db) =>
            new(db, identity, clock, NullLogger<TranslationAuditDispatcher>.Instance);
        OutboxMessage Event(string json) => new()
        {
            Type = nameof(TranslationChangeAudit), PayloadJson = json, OccurredAtUtc = clock.UtcNow
        };
        var good = Event(JsonSerializer.Serialize(new TranslationChangeAudit(Guid.NewGuid(), "edit", "entry", "trace")));
        var malformed = Event("{");
        await using (var db = new TranslationDbContext(options))
        {
            db.AddRange(good, malformed);
            await db.SaveChangesAsync();
            var dispatcher = Dispatcher(db);
            await dispatcher.DeliverAsync(malformed.Id, default);
            await Assert.ThrowsAsync<IOException>(() => dispatcher.DeliverAsync(good.Id, default));
        }

        await using var restarted = new TranslationDbContext(options);
        var retry = Dispatcher(restarted);
        Assert.Empty(await retry.PendingAsync(default));
        await retry.DeliverAsync(good.Id, default);
        Assert.Single(identity.Events);
        clock.UtcNow = clock.UtcNow.AddSeconds(30);
        Assert.Equal(good.Id, Assert.Single(await retry.PendingAsync(default)));
        await retry.DeliverAsync(good.Id, default);
        await retry.DeliverAsync(good.Id, default);
        Assert.Equal([good.Id, good.Id], identity.Events);
        var status = await retry.GetStatusAsync(default);
        Assert.Equal(1, status.Pending);
        Assert.Equal(1, status.ForReview);
        Assert.Empty(await retry.PendingAsync(default));
        var stored = await restarted.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == good.Id);
        Assert.Equal(clock.UtcNow, stored.ProcessedAtUtc);
        Assert.Null(stored.Error);
    }

    private sealed class TestClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);
    }

    private sealed class IdentityProbe : IIdentityOperations
    {
        public List<Guid> Events { get; } = [];
        public Task RecordTranslationChangeAsync(Guid eventId, TranslationChangeAudit change, DateTimeOffset occurredAt, CancellationToken ct)
        {
            Events.Add(eventId);
            return Events.Count == 1 ? Task.FromException(new IOException("Lost acknowledgement")) : Task.CompletedTask;
        }

        public Task<bool> CanConnectAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<(int Users, int AuditEntries)> GetCountsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<SystemAuditEntryDto>> SearchAuditAsync(string? traceId, string? action, int? limit, CancellationToken ct)
            => throw new NotSupportedException();
        public Task AuditTranslationAsync(Guid actor, string method, string? path, string traceId, CancellationToken ct)
            => throw new NotSupportedException();
    }
}
