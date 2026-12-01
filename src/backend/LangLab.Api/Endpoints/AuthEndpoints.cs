using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Application.Verification;

namespace LangLab.Api.Endpoints;

public static class AuthEndpoints
{
    public const string RegisterRoute = "/api/auth/register";
    public const string VerifyEmailRoute = "/api/auth/verify-email";
    public const string ResendVerificationRoute = "/api/auth/resend-verification";
    public const string LoginRoute = "/api/auth/login";
    public const string RefreshRoute = "/api/auth/refresh";
    public const string LogoutRoute = "/api/auth/logout";
    public const string ForgotPasswordRoute = "/api/auth/forgot-password";
    public const string ResetPasswordRoute = "/api/auth/reset-password";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(RegisterRoute, async (
            RegisterUserRequest request,
            RegisterUserHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
            var outcome = await handler.HandleAsync(request, clientIp, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .WithName("RegisterUser")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(VerifyEmailRoute, async (
            VerifyEmailRequest request,
            VerifyEmailHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithName("VerifyEmail")
        .WithTags(ApiTags.Auth)
        .Produces<VerifyEmailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(ResendVerificationRoute, async (
            ResendVerificationRequest request,
            ResendVerificationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .WithName("ResendVerification")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
