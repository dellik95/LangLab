using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.Identity.Contracts;
using LangLab.Notifications.Application.Features.Reminders;
using LangLab.Notifications.Domain.Entities;
using LangLab.Notifications.Infrastructure.Email;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Notifications.Tests;

public sealed class ReminderDeliveryTests
{
    [Theory]
    [InlineData("2026-12-14T23:55:00Z", "UTC", "23:55", "Mon", "2026-12-14")]
    [InlineData("2026-12-15T00:05:00Z", "UTC", "23:55", "Mon,Tue", "2026-12-14")]
    [InlineData("2026-12-15T00:15:00Z", "UTC", "23:55", "Mon", null)]
    [InlineData("2026-12-15T00:05:00Z", "UTC", "23:55", "Tue", null)]
    [InlineData("2026-03-29T01:00:00Z", "Europe/Paris", "02:30", "Sun", "2026-03-29")]
    [InlineData("2026-10-25T00:30:00Z", "Europe/Paris", "02:30", "Sun", "2026-10-25")]
    [InlineData("2026-10-25T01:30:00Z", "Europe/Paris", "02:30", "Sun", null)]
    public void Delivery_date_follows_scheduled_time(string timestamp, string zone, string time, string days, string? expected)
    {
        var due = ReminderSchedule.DueDate(DateTimeOffset.Parse(timestamp), zone, time, days);
        Assert.Equal(expected, due?.ToString("yyyy-MM-dd"));
    }

    [Theory]
    [InlineData(21, 59, false)]
    [InlineData(22, 0, true)]
    [InlineData(0, 0, true)]
    [InlineData(7, 59, true)]
    [InlineData(8, 0, false)]
    public void Quiet_hours_span_midnight_and_end_at_the_configured_minute(int hour, int minute, bool quiet)
    {
        var now = new DateTimeOffset(2026, 12, 14, hour, minute, 0, TimeSpan.Zero);
        var preference = ReminderPreference.CreateDefault(Guid.NewGuid(), "UTC", now);
        Assert.Equal(quiet, ReminderSchedule.IsQuiet(now, preference));
    }

    [Fact]
    public async Task Enqueue_is_idempotent_and_unsubscribed_reminders_are_skipped()
    {
        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new NotificationsDbContext(options);
        var now = new DateTimeOffset(2026, 12, 14, 19, 0, 0, TimeSpan.Zero);
        var clock = new FixedClock(now);
        var user = Guid.NewGuid();
        var repo = new RemindersRepository(db);
        await repo.EnqueueStudyReminderAsync(user, DateOnly.FromDateTime(now.UtcDateTime), now, default);
        await repo.EnqueueStudyReminderAsync(user, DateOnly.FromDateTime(now.UtcDateTime), now, default);
        Assert.Equal(1, await db.OutboxMessages.CountAsync());

        var sender = new RecordingEmailSender();
        var recipients = new FakeRecipientReader(new NotificationRecipient(user, "test@example.com", "Test", "uk", "UTC"));
        var processor = new NotificationsOutboxProcessor(
            db,
            sender,
            recipients,
            Options.Create(new PublicAppOptions { BaseUrl = "http://localhost:4200" }),
            clock,
            NullLogger<NotificationsOutboxProcessor>.Instance);

        await processor.ProcessPendingBatchAsync();
        Assert.Empty(sender.Sent);
        Assert.Empty(await db.ReminderDeliveries.ToListAsync());
    }

    [Fact]
    public async Task Enabled_study_reminder_sends_once_and_records_delivery()
    {
        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new NotificationsDbContext(options);
        var now = new DateTimeOffset(2026, 12, 14, 19, 0, 0, TimeSpan.Zero);
        var clock = new FixedClock(now);
        var user = Guid.NewGuid();
        var pref = ReminderPreference.CreateDefault(user, "UTC", now);
        pref.Update(true, false, "19:00", "UTC", "Mon", true, true, "22:00", "08:00", now);
        db.ReminderPreferences.Add(pref);
        await db.SaveChangesAsync();

        var repo = new RemindersRepository(db);
        var recipients = new FakeRecipientReader(new NotificationRecipient(user, "test@example.com", "Test", "uk", "UTC"));
        await new DispatchDueReminders(repo, recipients, clock).HandleAsync(default);
        Assert.Equal(1, await db.OutboxMessages.CountAsync());

        var sender = new RecordingEmailSender();
        var processor = new NotificationsOutboxProcessor(
            db,
            sender,
            recipients,
            Options.Create(new PublicAppOptions { BaseUrl = "http://localhost:4200" }),
            clock,
            NullLogger<NotificationsOutboxProcessor>.Instance);

        Assert.Equal(1, await processor.ProcessPendingBatchAsync());
        Assert.Single(sender.Sent);
        Assert.Single(await db.ReminderDeliveries.ToListAsync());
        Assert.Equal(0, await processor.ProcessPendingBatchAsync());
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<TransactionalEmailMessage> Sent { get; } = [];

        public Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRecipientReader(params NotificationRecipient[] items) : INotificationRecipientReader
    {
        private readonly Dictionary<Guid, NotificationRecipient> _byId = items.ToDictionary(x => x.UserId);

        public Task<NotificationRecipient?> FindActiveRecipientAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byId.GetValueOrDefault(userId));

        public Task<IReadOnlyDictionary<Guid, NotificationRecipient>> GetActiveRecipientsAsync(
            IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, NotificationRecipient>>(
                userIds.Where(_byId.ContainsKey).Distinct().ToDictionary(id => id, id => _byId[id]));
    }
}
