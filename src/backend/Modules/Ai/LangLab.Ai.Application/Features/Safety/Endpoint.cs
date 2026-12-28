using LangLab.Ai.Application.Common;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application.Features.Safety;

public sealed class SafetyReportEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapPost(AiRoutes.ReportsRoute, async (
            SubmitAiReportRequest request,
            AiSafetyReportHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AiRoutes.ReportsRoute}/{dto.Id}", dto));
        })
        .WithName("SubmitAiSafetyReport")
        .Produces<AiReportDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
