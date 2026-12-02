using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.AdminUsers;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Api.Endpoints;

public static class AdminUserEndpoints
{
    public const string AdminUsersRoute = "/api/admin/users";
    public const string AdminUserByIdRoute = "/api/admin/users/{id:guid}";
    public const string QueryHttpMethod = "QUERY";

    public static IEndpointRouteBuilder MapAdminUserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(AdminUsersRoute, async (
            string? q,
            UserStatus? status,
            int? page,
            int? pageSize,
            AdminUsersHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.SearchAsync(
                new AdminUsersQuery(
                    q,
                    status,
                    page ?? IdentityApplicationConstants.MinPageNumber,
                    pageSize ?? IdentityApplicationConstants.DefaultPageSize),
                ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminUsers")
        .WithTags(ApiTags.AdminUsers)
        .Produces<PagedUsersResponse>(StatusCodes.Status200OK);

        app.MapMethods(AdminUsersRoute, [QueryHttpMethod], async (
            AdminUsersQuery query,
            AdminUsersHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.SearchAsync(query, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("QueryAdminUsers")
        .WithTags(ApiTags.AdminUsers)
        .Produces<PagedUsersResponse>(StatusCodes.Status200OK);

        app.MapPatch(AdminUserByIdRoute, async (
            Guid id,
            UpdateAdminUserRequest request,
            ICurrentUser currentUser,
            AdminUsersHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.UpdateAsync(id, request, actorId, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminUser")
        .WithTags(ApiTags.AdminUsers)
        .Produces<AdminUserSummaryDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
