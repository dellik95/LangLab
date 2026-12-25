using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Translation.Infrastructure.Translation;

internal sealed class TranslationAuditWorker(IServiceScopeFactory scopes, ILogger<TranslationAuditWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RecoveryInterval = TimeSpan.FromMinutes(2);
    private DateTimeOffset lastRecoveryUtc = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
                if (now - lastRecoveryUtc >= RecoveryInterval)
                {
                    await scope.ServiceProvider.GetRequiredService<TranslationAttemptRecovery>().RunOnceAsync(ct);
                    lastRecoveryUtc = now;
                }

                var dispatcher = scope.ServiceProvider.GetRequiredService<TranslationAuditDispatcher>();
                var status = await dispatcher.GetStatusAsync(ct);
                if (status.Pending == 0) continue;
                logger.LogInformation("Translation audit queue has {Pending} pending, {Review} for review, oldest {AgeSeconds}s",
                    status.Pending, status.ForReview, status.OldestAge.TotalSeconds);
                var ids = await dispatcher.PendingAsync(ct);
                foreach (var id in ids)
                {
                    try
                    {
                        await using var delivery = scopes.CreateAsyncScope();
                        await delivery.ServiceProvider.GetRequiredService<TranslationAuditDispatcher>().DeliverAsync(id, ct);
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        logger.LogWarning("Translation audit delivery {EventId} failed with {Error}", id, ex.GetType().Name);
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError("Could not read translation audit outbox ({Error})", ex.GetType().Name);
            }
        }
    }
}
