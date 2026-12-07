using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class LangLabDbContextExtensions
{
    public static string ResolveConnectionString(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString(DatabaseConfiguration.DefaultConnectionName);
        return !string.IsNullOrWhiteSpace(configured)
            ? configured
            : DatabaseConfiguration.DesignTimeConnectionString;
    }

    /// <summary>
    /// Attaches the standard LangLab EF Core interceptors (auditing, soft-delete, outbox, and slow-query telemetry).
    /// </summary>
    public static DbContextOptionsBuilder AddLangLabInterceptors(
        this DbContextOptionsBuilder options,
        IServiceProvider serviceProvider) =>
        options.AddInterceptors(
            serviceProvider.GetRequiredService<AuditingSaveChangesInterceptor>(),
            serviceProvider.GetRequiredService<SoftDeleteSaveChangesInterceptor>(),
            serviceProvider.GetRequiredService<DomainEventsAndOutboxInterceptor>(),
            serviceProvider.GetRequiredService<SlowQueryDbCommandInterceptor>());
}
