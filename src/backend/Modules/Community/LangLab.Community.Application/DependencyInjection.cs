using LangLab.Community.Application.Features.Leaderboards;
using LangLab.Community.Application.Features.Teams;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Community.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCommunityApplication(this IServiceCollection services)
    {
        services.AddScoped<ListMyTeamsQueryHandler>();
        services.AddScoped<TeamWriteAccess>();
        services.AddScoped<CreateTeamCommandHandler>();
        services.AddScoped<CreateInviteCommandHandler>();
        services.AddScoped<AcceptInviteCommandHandler>();
        services.AddScoped<RemoveMemberCommandHandler>();
        services.AddScoped<AssignCourseCommandHandler>();
        services.AddScoped<GetTeamProgressQueryHandler>();
        services.AddScoped<GetLeaderboardPreferenceQueryHandler>();
        services.AddScoped<UpdatePreferenceCommandHandler>();
        services.AddScoped<GetLeaderboardQueryHandler>();
        services.AddScoped<ListTeamChallengesQueryHandler>();
        services.AddScoped<CreateTeamChallengeCommandHandler>();
        return services;
    }
}
