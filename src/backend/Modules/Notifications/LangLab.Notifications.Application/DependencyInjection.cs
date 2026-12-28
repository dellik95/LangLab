using LangLab.Notifications.Application.Features.Reminders;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Notifications.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsApplication(this IServiceCollection services)
    {
        services.AddScoped<GetOrCreatePreferenceCommandHandler>();
        services.AddScoped<UpdatePreferenceCommandHandler>();
        services.AddScoped<RegisterPushSubscriptionCommandHandler>();
        services.AddScoped<DeletePushSubscriptionCommandHandler>();
        services.AddScoped<DispatchDueReminders>();
        services.AddScoped<SendTestReminderCommandHandler>();
        services.AddScoped<UnsubscribeByTokenCommandHandler>();
        return services;
    }
}
