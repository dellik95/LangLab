using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Reminders;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Api.Notifications;

public sealed class ReminderDispatchHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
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
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        var nowUtc = clock.UtcNow;
        var baseUrl = configuration["PublicApp:BaseUrl"] ?? "http://localhost:4200";
        var candidates = await repo.GetEmailEnabledPreferencesAsync(ct);

        foreach (var (pref, email, displayName, uiLocale) in candidates)
        {
            var tz = ResolveTimeZone(pref.Timezone);
            var localNow = TimeZoneInfo.ConvertTime(nowUtc, tz);
            var dayCode = localNow.DayOfWeek.ToString()[..3];
            if (!pref.DaysOfWeekCsv.Contains(dayCode, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!TimeSpan.TryParse(pref.PreferredLocalTime, out var preferredTime))
            {
                preferredTime = new TimeSpan(19, 0, 0);
            }

            var diffMinutes = Math.Abs((localNow.TimeOfDay - preferredTime).TotalMinutes);
            if (diffMinutes > 15)
            {
                continue;
            }

            var localDate = localNow.ToString("yyyy-MM-dd");
            if (await repo.HasDeliveryAsync(pref.UserId, "DailyStudy", "es", localDate, ct))
            {
                continue;
            }

            var unsubscribeUrl = RemindersHandler.BuildUnsubscribeUrl(baseUrl, pref.UnsubscribeToken);
            var msg = RemindersHandler.BuildStudyReminderEmail(email, displayName, uiLocale, baseUrl, unsubscribeUrl);
            await emailSender.SendAsync(msg, ct);
            await repo.AddDeliveryAsync(
                ReminderDelivery.Create(pref.UserId, "DailyStudy", "es", localDate, "Email", nowUtc),
                ct);
            await repo.SaveChangesAsync(ct);
        }
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch
        {
            return TimeZoneInfo.Utc;
        }
    }
}
