using System.Collections.Immutable;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public sealed class DomainEventsAndOutboxInterceptor : SaveChangesInterceptor
{
    // One scoped interceptor can participate in several module contexts.
    private sealed record PendingSave(IHasDomainEvents[] Sources, OutboxMessage[] Messages);
    private ImmutableDictionary<DbContext, PendingSave> pending = ImmutableDictionary<DbContext, PendingSave>.Empty;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (!result.HasResult && eventData.Context is { } db) Stage(db);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(SavingChanges(eventData, result));

    private void Stage(DbContext db)
    {
        // A later SavingChanges interceptor can throw before EF raises SaveChangesFailed.
        Discard(db);
        var sources = db.ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity)
            .Where(x => x.DomainEvents.Count != 0 || x.IntegrationEvents.Count != 0).ToArray();
        if (sources.Length == 0) return;

        var messages = sources.SelectMany(s => s.IntegrationEvents).Select(e => new OutboxMessage
        {
            Id = e.EventId,
            Type = e.GetType().AssemblyQualifiedName ?? e.GetType().FullName!,
            PayloadJson = JsonSerializer.Serialize(e, e.GetType()),
            OccurredAtUtc = e.OccurredAtUtc
        }).ToArray();
        if (messages.Length > 0 && db.Model.FindEntityType(typeof(OutboxMessage)) is null)
            throw new InvalidOperationException("Integration events require a mapped outbox.");

        ImmutableInterlocked.TryAdd(ref pending, db, new PendingSave(sources, messages));
        db.AddRange(messages);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is { } db && ImmutableInterlocked.TryRemove(ref pending, db, out var saved))
        {
            foreach (var source in saved.Sources)
            {
                source.ClearDomainEvents();
                source.ClearIntegrationEvents();
            }
        }
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default) => ValueTask.FromResult(SavedChanges(eventData, result));

    private void Discard(DbContext? db)
    {
        if (db is null || !ImmutableInterlocked.TryRemove(ref pending, db, out var staged)) return;
        foreach (var message in staged.Messages)
        {
            var entry = db.Entry(message);
            if (entry.State == EntityState.Added) entry.State = EntityState.Detached;
        }
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Discard(eventData.Context);
    public override void SaveChangesCanceled(DbContextEventData eventData) => Discard(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken ct = default)
    {
        Discard(eventData.Context);
        return Task.CompletedTask;
    }

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken ct = default)
    {
        Discard(eventData.Context);
        return Task.CompletedTask;
    }
}
