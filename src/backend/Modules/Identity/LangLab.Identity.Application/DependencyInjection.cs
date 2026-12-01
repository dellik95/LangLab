using FluentValidation;
using LangLab.Identity.Application.Register;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<RegisterUserHandler>();
        return services;
    }
}
