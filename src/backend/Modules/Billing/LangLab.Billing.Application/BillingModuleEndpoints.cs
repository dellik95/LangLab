using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application;

public static class BillingModuleEndpoints
{
    public static IEndpointRouteBuilder MapBillingModule(this IEndpointRouteBuilder app) =>
        app.MapModuleEndpoints(typeof(BillingModuleEndpoints).Assembly);
}
