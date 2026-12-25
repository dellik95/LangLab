using LangLab.Api.Analytics;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminAnalyticsEndpoints
{
    public const string AnalyticsOverviewRoute = "/api/admin/analytics/overview";

    public static IEndpointRouteBuilder MapAdminAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(AnalyticsOverviewRoute, async (
            string? period,
            string? targetLanguage,
            AdminAnalyticsService analyticsService,
            CancellationToken ct) =>
        {
            var dto = await analyticsService.GetOverviewAsync(period, targetLanguage, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminConsoleAccess)
        .WithName("GetAdminAnalyticsOverview")
        .WithTags(ApiTags.AdminAnalytics)
        .Produces<AdminAnalyticsOverviewDto>(StatusCodes.Status200OK);

        return app;
    }
}
