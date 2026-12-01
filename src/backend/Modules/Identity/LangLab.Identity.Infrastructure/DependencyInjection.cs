using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Application;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityApplication();

        var connectionString = configuration.GetConnectionString(DatabaseConfiguration.DefaultConnectionName);

        services.AddDbContext<IdentityDbContext>((sp, options) =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseSqlServer(connectionString, sql =>
                    sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name));
            }
            else
            {
                options.UseSqlServer(DatabaseConfiguration.DesignTimeConnectionString, sql =>
                    sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name));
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
