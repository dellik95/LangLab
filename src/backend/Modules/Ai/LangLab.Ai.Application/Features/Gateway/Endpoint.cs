using LangLab.Ai.Application.Common;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application.Features.Gateway;

public sealed class QuotaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.QuotaRoute, async (
            string? agentKey,
            GetAiQuotaQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var quota = await handler.HandleAsync(
                httpContext.GetRequiredUserId(),
                string.IsNullOrWhiteSpace(agentKey) ? AiAgentKeys.Translator : agentKey,
                ct);
            return Results.Ok(quota);
        })
        .WithName("GetAiQuota")
        .Produces<AiQuotaSummaryDto>(StatusCodes.Status200OK);
    }
}
