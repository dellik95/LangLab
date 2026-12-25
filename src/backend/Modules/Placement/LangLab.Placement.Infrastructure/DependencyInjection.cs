using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Placement.Application;
using LangLab.Placement.Application.Features.Placement;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Placement.Infrastructure.Repositories;
using LangLab.Placement.Infrastructure.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Placement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPlacementModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddPlacementApplication();
        services.AddScoped<IPlacementRepository, PlacementRepository>();
        services.AddScoped<IDataRetentionHandler, PlacementDataRetentionHandler>();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<PlacementDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(PlacementSchema.MigrationsHistoryTable, PlacementSchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
