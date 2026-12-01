using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Content.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddContentModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddContentApplication();

        var connectionString = configuration.GetConnectionString(DatabaseConfiguration.DefaultConnectionName);

        services.AddDbContext<ContentDbContext>((sp, options) =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseSqlServer(connectionString, sql =>
                    sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name));
            }
            else
            {
                options.UseSqlServer(DatabaseConfiguration.DesignTimeConnectionString, sql =>
                    sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name));
            }

            options.AddInterceptors(
                sp.GetRequiredService<AuditingSaveChangesInterceptor>(),
                sp.GetRequiredService<SoftDeleteSaveChangesInterceptor>(),
                sp.GetRequiredService<DomainEventsAndOutboxInterceptor>(),
                sp.GetRequiredService<SlowQueryDbCommandInterceptor>());
        });

        return services;
    }
}
