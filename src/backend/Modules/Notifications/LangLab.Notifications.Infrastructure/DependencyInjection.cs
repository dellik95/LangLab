using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Notifications.Application;
using LangLab.Notifications.Application.Features.Reminders;
using LangLab.Notifications.Domain.Constants;
using LangLab.Notifications.Infrastructure.BackgroundJobs;
using LangLab.Notifications.Infrastructure.Email;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Repositories;
using LangLab.Notifications.Infrastructure.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Notifications.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddNotificationsApplication();
        services.AddScoped<IRemindersRepository, RemindersRepository>();
        services.AddScoped<INotificationsOutboxProcessor, NotificationsOutboxProcessor>();
        services.AddScoped<IDataRetentionHandler, NotificationsDataRetentionHandler>();
        services.AddHostedService<ReminderDispatchHostedService>();
        services.AddHostedService<NotificationsOutboxBackgroundService>();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<NotificationsDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(NotificationsSchema.MigrationsHistoryTable, NotificationsSchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
