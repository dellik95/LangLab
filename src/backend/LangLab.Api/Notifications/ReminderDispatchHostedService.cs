using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Reminders;

namespace LangLab.Api.Notifications;

public sealed class ReminderDispatchHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<ReminderDispatchHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchDueRemindersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Reminder dispatch cycle failed; will retry on next tick.");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken))
            {
                break;
            }
        }
    }

    private async Task DispatchDueRemindersAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRemindersRepository>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        var nowUtc = clock.UtcNow;
        foreach (var (pref, _, _, _) in await repo.GetEmailEnabledPreferencesAsync(ct))
        {
            var date = ReminderSchedule.DueDate(nowUtc, pref.Timezone, pref.PreferredLocalTime, pref.DaysOfWeekCsv);
            if (date.HasValue)
                await repo.EnqueueStudyReminderAsync(pref.UserId, date.Value, nowUtc, ct);
        }
    }
}
