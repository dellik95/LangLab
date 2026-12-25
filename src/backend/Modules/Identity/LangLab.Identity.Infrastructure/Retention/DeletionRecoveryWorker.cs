using LangLab.Identity.Application.Features.Privacy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Identity.Infrastructure.Retention;

internal sealed class DeletionRecoveryWorker(IServiceScopeFactory scopes, ILogger<DeletionRecoveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var owners = await scope.ServiceProvider.GetRequiredService<IPrivacyRequestRepository>().PendingDeletionOwnersAsync(ct);
                foreach (var owner in owners)
                {
                    try
                    {
                        await using var retry = scopes.CreateAsyncScope();
                        await retry.ServiceProvider.GetRequiredService<PrivacyDataRequestService>().ResumeDeletionAsync(owner, ct);
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Pending deletion could not be completed");
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not read pending deletions");
            }
        }
    }
}
