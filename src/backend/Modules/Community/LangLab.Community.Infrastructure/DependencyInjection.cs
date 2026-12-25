using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Community.Application;
using LangLab.Community.Application.Features.Leaderboards;
using LangLab.Community.Application.Features.Teams;
using LangLab.Community.Domain.Constants;
using LangLab.Community.Infrastructure.Leaderboards;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Community.Infrastructure.Retention;
using LangLab.Community.Infrastructure.Teams;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Community.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCommunityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddCommunityApplication();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<ILeaderboardRepository, LeaderboardRepository>();
        services.AddScoped<IDataRetentionHandler, CommunityDataRetentionHandler>();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<CommunityDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(CommunitySchema.MigrationsHistoryTable, CommunitySchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
