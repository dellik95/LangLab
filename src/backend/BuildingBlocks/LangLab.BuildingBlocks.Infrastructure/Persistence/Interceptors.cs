using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Infrastructure.Constants;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public sealed class AuditingSaveChangesInterceptor(IClock clock, ICurrentUser currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyAudit(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAudit(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAudit(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = clock.UtcNow;
        var actor = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.SetCreatedAudit(now, actor);
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.SetUpdatedAudit(now, actor);
            }
        }
    }
}

public sealed class SoftDeleteSaveChangesInterceptor(IClock clock, ICurrentUser currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplySoftDelete(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplySoftDelete(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplySoftDelete(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = clock.UtcNow;
        var actor = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.MarkDeleted(now, actor);
            }
        }
    }
}

public sealed class DomainEventsAndOutboxInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        CollectOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        CollectOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void CollectOutboxMessages(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var entities = context.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0 || e.IntegrationEvents.Count > 0)
            .ToArray();

        if (entities.Length == 0)
        {
            return;
        }

        var hasOutboxSet = context.Model.FindEntityType(typeof(OutboxMessage)) is not null;

        foreach (var entity in entities)
        {
            if (hasOutboxSet)
            {
                foreach (var integrationEvent in entity.IntegrationEvents)
                {
                    context.Set<OutboxMessage>().Add(new OutboxMessage
                    {
                        Id = integrationEvent.EventId,
                        Type = integrationEvent.GetType().AssemblyQualifiedName ?? integrationEvent.GetType().FullName!,
                        PayloadJson = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
                        OccurredAtUtc = integrationEvent.OccurredAtUtc
                    });
                }
            }

            entity.ClearDomainEvents();
            entity.ClearIntegrationEvents();
        }
    }
}

public sealed class SlowQueryDbCommandInterceptor(ILogger<SlowQueryDbCommandInterceptor> logger) : DbCommandInterceptor
{
    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
    {
        if (eventData.Duration.TotalMilliseconds <= InfrastructureDefaults.SlowQueryThresholdMs)
        {
            return;
        }

        logger.LogWarning(
            "Slow SQL query detected ({DurationMs:F1} ms) traceId={TraceId} context={ContextName} commandType={CommandType}",
            eventData.Duration.TotalMilliseconds,
            Activity.Current?.TraceId.ToString() ?? InfrastructureDefaults.UnknownTraceId,
            eventData.Context?.GetType().Name ?? InfrastructureDefaults.UnknownContextName,
            command.CommandType);
    }
}
