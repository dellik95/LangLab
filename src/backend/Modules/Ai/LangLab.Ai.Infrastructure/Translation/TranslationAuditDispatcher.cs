using System.Text.Json;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Infrastructure.Translation;

public sealed class TranslationAuditDispatcher(AiDbContext db, IIdentityOperations identity)
{
    public Task<List<Guid>> PendingAsync(CancellationToken ct) => db.OutboxMessages.AsNoTracking()
        .Where(x => x.Type == nameof(TranslationChangeAudit) && x.ProcessedAtUtc == null)
        .OrderBy(x => x.RetryCount).ThenBy(x => x.Id).Select(x => x.Id).Take(100).ToListAsync(ct);

    public async Task DeliverAsync(Guid id, CancellationToken ct)
    {
        var message = await db.OutboxMessages.SingleAsync(x => x.Id == id, ct);
        if (message.ProcessedAtUtc.HasValue) return;
        try
        {
            var change = JsonSerializer.Deserialize<TranslationChangeAudit>(message.PayloadJson)
                ?? throw new InvalidDataException("Missing translation change.");
            await identity.RecordTranslationChangeAsync(id, change, message.OccurredAtUtc, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            message.RetryCount++;
            message.Error = ex.GetType().Name;
            await db.SaveChangesAsync(ct);
            throw;
        }

        message.ProcessedAtUtc = DateTimeOffset.UtcNow;
        message.Error = null;
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class TranslationAuditWorker(IServiceScopeFactory scopes, ILogger<TranslationAuditWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var ids = await scope.ServiceProvider.GetRequiredService<TranslationAuditDispatcher>().PendingAsync(ct);
                foreach (var id in ids)
                {
                    try
                    {
                        await using var delivery = scopes.CreateAsyncScope();
                        await delivery.ServiceProvider.GetRequiredService<TranslationAuditDispatcher>().DeliverAsync(id, ct);
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Translation audit delivery {EventId} failed", id);
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not read the translation audit outbox");
            }
        }
    }
}
