using System.Reflection;
using Microsoft.AspNetCore.Routing;

namespace LangLab.BuildingBlocks.Presentation.Endpoints;

public static class EndpointExtensions
{
    /// <summary>
    /// Discovers and maps all concrete <see cref="IEndpoint"/> implementations in the specified module assembly.
    /// </summary>
    public static IEndpointRouteBuilder MapModuleEndpoints(this IEndpointRouteBuilder app, Assembly assembly)
    {
        var endpoints = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsInterface: false }
                        && typeof(IEndpoint).IsAssignableFrom(t))
            .Select(t => Activator.CreateInstance(t) as IEndpoint)
            .Where(e => e is not null)
            .Cast<IEndpoint>()
            .OrderBy(e => e.Order)
            .ThenBy(e => e.GetType().Name.StartsWith("Admin", StringComparison.Ordinal) ? 1 : 0)
            .ThenBy(e => e.GetType().FullName, StringComparer.Ordinal);

        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(app);
        }

        return app;
    }
}
