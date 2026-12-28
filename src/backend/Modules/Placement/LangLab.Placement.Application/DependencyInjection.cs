using LangLab.Placement.Application.Features.Placement;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Placement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPlacementApplication(this IServiceCollection services)
    {
        services.AddScoped<StartOrResumePlacementAttemptCommandHandler>();
        services.AddScoped<SubmitPlacementAnswerCommandHandler>();
        services.AddScoped<FinishPlacementAttemptCommandHandler>();
        services.AddScoped<GetLatestPlacementAttemptQueryHandler>();
        return services;
    }
}
