using System.Diagnostics;
using System.Text.Json;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Persistence.Configurations;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LangLab.Translation.Infrastructure.Translation;

public sealed class TranslationAuditDispatcher(TranslationDbContext db, IIdentityOperations identity, IClock clock,
    ILogger<TranslationAuditDispatcher> logger)
{
    private const int BatchSize = 100;
    private const string InvalidPayload = "InvalidTranslationAuditPayload";
    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10),
        TimeSpan.FromMinutes(30), TimeSpan.FromHours(1)
    ];

    private IQueryable<OutboxMessage> Pending => db.OutboxMessages
        .Where(m => m.Type == nameof(TranslationChangeAudit) && m.ProcessedAtUtc == null);

    private IQueryable<OutboxMessage> Due(DateTimeOffset now) => Pending
        .Where(m => m.Error != InvalidPayload &&
            (EF.Property<DateTimeOffset?>(m, TranslationAuditSchedule.NextAttempt) == null ||
             EF.Property<DateTimeOffset?>(m, TranslationAuditSchedule.NextAttempt) <= now));

    public Task<List<Guid>> PendingAsync(CancellationToken ct) => Due(clock.UtcNow)
        .OrderBy(m => m.RetryCount).ThenBy(m => m.OccurredAtUtc).ThenBy(m => m.Id)
        .Select(m => m.Id).Take(BatchSize).ToListAsync(ct);

    public async Task<(int Pending, int ForReview, TimeSpan OldestAge)> GetStatusAsync(CancellationToken ct)
    {
        var summary = await Pending.GroupBy(m => m.Type).Select(g => new
        {
            Total = g.Count(), Review = g.Count(m => m.Error == InvalidPayload), Oldest = g.Min(m => m.OccurredAtUtc)
        }).SingleOrDefaultAsync(ct);
        return summary == null ? default : (summary.Total, summary.Review, clock.UtcNow - summary.Oldest);
    }

    public async Task DeliverAsync(Guid id, CancellationToken ct)
    {
        var message = await Due(clock.UtcNow).SingleOrDefaultAsync(m => m.Id == id, ct);
        if (message == null) return;

        var retry = db.Entry(message).Property<DateTimeOffset?>(TranslationAuditSchedule.NextAttempt);
        var started = Stopwatch.GetTimestamp();
        TranslationChangeAudit change;
        try
        {
            change = JsonSerializer.Deserialize<TranslationChangeAudit>(message.PayloadJson)
                ?? throw new JsonException();
            if (change.ActorId == Guid.Empty || string.IsNullOrWhiteSpace(change.Operation)
                || string.IsNullOrWhiteSpace(change.Resource) || string.IsNullOrWhiteSpace(change.TraceId))
                throw new JsonException();
        }
        catch (JsonException)
        {
            message.Error = InvalidPayload;
            retry.CurrentValue = null;
            await db.SaveChangesAsync(ct);
            logger.LogError("Translation audit event {EventId} needs payload review", id);
            return;
        }

        try
        {
            // Identity deduplicates this ID, including a retry after the acknowledgement was lost.
            await identity.RecordTranslationChangeAsync(id, change, message.OccurredAtUtc, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            retry.CurrentValue = clock.UtcNow + Backoff[Math.Clamp(message.RetryCount, 0, Backoff.Length - 1)];
            message.RetryCount++;
            message.Error = ex.GetType().Name;
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Translation audit {EventId} attempt {Attempt} took {ElapsedMs}ms, next attempt {RetryAt}",
                id, message.RetryCount, Stopwatch.GetElapsedTime(started).TotalMilliseconds, retry.CurrentValue);
            throw;
        }

        message.ProcessedAtUtc = clock.UtcNow;
        message.Error = null;
        retry.CurrentValue = null;
        await db.SaveChangesAsync(ct);
    }
}
