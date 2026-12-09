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
    public const string AdminUserRevokeSessionsRoute = "/api/admin/users/{id:guid}/revoke-sessions";
    public const string AdminUserRolesRoute = "/api/admin/users/{id:guid}/roles";
    public const string AdminUserRoleAssignmentRoute = "/api/admin/users/{id:guid}/roles/{assignmentId:guid}";
    public const string AdminRolesRoute = "/api/admin/roles";
    public const string AdminAuditLogsRoute = "/api/admin/audit-logs";
    public const string QueryHttpMethod = "QUERY";

    public static IEndpointRouteBuilder MapAdminUserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(AdminUsersRoute, async (
            string? q,
            UserStatus? status,
            int? page,
            int? pageSize,
            SearchAdminUsersQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new AdminUsersQuery(
                    q,
                    status,
                    page ?? IdentityApplicationConstants.MinPageNumber,
                    pageSize ?? IdentityApplicationConstants.DefaultPageSize),
                ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithName("GetAdminUsers")
        .WithTags(ApiTags.AdminUsers)
        .Produces<PagedUsersResponse>(StatusCodes.Status200OK);

        app.MapMethods(AdminUsersRoute, [QueryHttpMethod], async (
            AdminUsersQuery query,
            SearchAdminUsersQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(query, ct);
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
            UpdateAdminUserCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(id, request, actorId, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminUser")
        .WithTags(ApiTags.AdminUsers)
        .Produces<AdminUserSummaryDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet(AdminUserByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ViewAndAuditAdminUserCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(id, actorId, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithName("GetAdminUserDetail")
        .WithTags(ApiTags.AdminUsers)
        .Produces<AdminUserDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(AdminUserRevokeSessionsRoute, async (
            Guid id,
            ICurrentUser currentUser,
            RevokeUserSessionsCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(id, actorId, traceId, ct);
            return outcome.ToHttpResult(httpContext, count => Results.Ok(new { revokedCount = count }));
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithName("RevokeAdminUserSessions")
        .WithTags(ApiTags.AdminUsers)
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(AdminAuditLogsRoute, async (
            string? action,
            Guid? targetUserId,
            int? page,
            int? pageSize,
            SearchAuditLogsQueryHandler handler,
            CancellationToken ct) =>
        {
            var logs = await handler.HandleAsync(
                action,
                targetUserId,
                page ?? 1,
                pageSize ?? 25,
                ct);
            return Results.Ok(logs);
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithName("GetAdminAuditLogs")
        .WithTags(ApiTags.AdminUsers)
        .Produces<PagedAuditLogsResponse>(StatusCodes.Status200OK);

        app.MapGet(AdminRolesRoute, async (
            string? roleCode,
            GetRolesOverviewQueryHandler handler,
            CancellationToken ct) =>
        {
            var overview = await handler.HandleAsync(roleCode, ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminConsoleAccess)
        .WithName("GetAdminRolesOverview")
        .WithTags(ApiTags.AdminUsers)
        .Produces<AdminRolesOverviewDto>(StatusCodes.Status200OK);

        app.MapPost(AdminUserRolesRoute, async (
            Guid id,
            GrantScopedRoleRequest request,
            ICurrentUser currentUser,
            GrantScopedRoleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(id, request, actorId, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AdminUserRolesRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GrantScopedRole")
        .WithTags(ApiTags.AdminUsers)
        .Produces<ScopedRoleAssignmentDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapDelete(AdminUserRoleAssignmentRoute, async (
            Guid id,
            Guid assignmentId,
            ICurrentUser currentUser,
            RevokeScopedRoleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(id, assignmentId, actorId, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("RevokeScopedRole")
        .WithTags(ApiTags.AdminUsers)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
