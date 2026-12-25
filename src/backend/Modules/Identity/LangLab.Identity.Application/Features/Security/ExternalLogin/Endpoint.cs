using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Application.Common;
using LangLab.Identity.Application.Features.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class ExternalLoginEndpoint : IEndpoint
{
    private const string ReturnUrlCookieName = "langlab_oidc_return";

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(IdentityRoutes.ExternalLoginsRoute, async (
            ICurrentUser currentUser,
            ListExternalLoginsQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            return Results.Ok(await handler.HandleAsync(userId, ct));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapGet(IdentityRoutes.OidcProvidersRoute, async (
            IGoogleOidcClient googleClient,
            GetProvidersStatusQueryHandler handler,
            CancellationToken ct) =>
        {
            var status = await handler.HandleAsync(googleClient.IsConfigured, ct);
            return Results.Ok(status);
        })
        .AllowAnonymous()
        .WithTags(ApiTags.Auth);

        app.MapGet(IdentityRoutes.GoogleAuthorizeRoute, async (
            string? flow,
            string? returnUrl,
            ICurrentUser currentUser,
            IGoogleOidcClient googleClient,
            StartExternalOidcCommandHandler handler,
            IOptions<PublicAppOptions> publicApp,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var baseUrl = publicApp.Value.BaseUrl.TrimEnd('/');
            var isLink = string.Equals(flow, "link", StringComparison.OrdinalIgnoreCase);

            if (!googleClient.IsConfigured)
            {
                var fallback = isLink
                    ? $"{baseUrl}/app/profile?tab=security&oidc_error=google_not_configured"
                    : $"{baseUrl}/auth/login?oidc_error=google_not_configured";
                return Results.Redirect(fallback);
            }

            Guid? initiatingUserId = isLink ? currentUser.UserId : null;
            if (isLink && !initiatingUserId.HasValue)
            {
                return Results.Redirect($"{baseUrl}/auth/login?returnUrl=%2Fapp%2Fprofile");
            }

            var startOutcome = await handler.HandleAsync("google", initiatingUserId, ct);
            if (startOutcome.Value is not OidcStartResponse started)
            {
                return Results.Redirect($"{baseUrl}/auth/login?oidc_error=provider_disabled");
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//"))
            {
                httpContext.Response.Cookies.Append(ReturnUrlCookieName, returnUrl, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = httpContext.Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Path = "/api/auth/oidc",
                    Expires = DateTimeOffset.UtcNow.AddMinutes(10)
                });
            }

            var callbackUrl = $"{baseUrl}{IdentityRoutes.GoogleCallbackRoute}";
            var authUrl = googleClient.BuildAuthorizationUrl(started.State, started.Nonce, callbackUrl);
            return Results.Redirect(authUrl);
        })
        .AllowAnonymous()
        .WithTags(ApiTags.Auth);

        app.MapGet(IdentityRoutes.GoogleCallbackRoute, async (
            string? code,
            string? state,
            string? error,
            IGoogleOidcClient googleClient,
            FindOidcStateQueryHandler findOidcStateQuery,
            CompleteExternalLinkCallbackCommandHandler completeExternalLinkCallbackCommand,
            CompleteExternalLoginCommandHandler completeExternalLoginCommand,
            IOptions<PublicAppOptions> publicApp,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var baseUrl = publicApp.Value.BaseUrl.TrimEnd('/');
            var returnUrl = httpContext.Request.Cookies[ReturnUrlCookieName];
            httpContext.Response.Cookies.Delete(ReturnUrlCookieName, new CookieOptions { Path = "/api/auth/oidc" });

            if (!string.IsNullOrWhiteSpace(error) || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            {
                return Results.Redirect($"{baseUrl}/auth/login?oidc_error=cancelled");
            }

            var storedState = await findOidcStateQuery.HandleAsync(state.Trim(), ct);
            if (storedState is null || !string.Equals(storedState.Provider, "google", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Redirect($"{baseUrl}/auth/login?oidc_error=state_invalid");
            }

            var callbackUrl = $"{baseUrl}{IdentityRoutes.GoogleCallbackRoute}";
            var verified = await googleClient.ExchangeCodeAndValidateAsync(code.Trim(), storedState.Nonce, callbackUrl, ct);
            if (verified is null)
            {
                return Results.Redirect($"{baseUrl}/auth/login?oidc_error=token_invalid");
            }

            if (storedState.FlowKind == "link" && storedState.InitiatingUserId.HasValue)
            {
                var linkOutcome = await completeExternalLinkCallbackCommand.HandleAsync(
                    "google",
                    storedState.InitiatingUserId.Value,
                    new OidcCallbackRequest(state, storedState.Nonce, verified.Subject, verified.Email),
                    httpContext.TraceIdentifier,
                    ct);
                return linkOutcome.Value is ExternalLoginDto
                    ? Results.Redirect($"{baseUrl}/app/profile?tab=security&oidc_linked=google")
                    : Results.Redirect($"{baseUrl}/app/profile?tab=security&oidc_error=already_linked");
            }

            var deviceInfo = httpContext.Request.Headers.UserAgent.ToString();
            var rawIp = httpContext.Connection.RemoteIpAddress?.ToString();
            var loginOutcome = await completeExternalLoginCommand.HandleAsync(
                "google",
                state,
                verified,
                deviceInfo,
                rawIp,
                httpContext.TraceIdentifier,
                ct);

            if (loginOutcome.Value is not AuthTokenPair pair)
            {
                return Results.Redirect($"{baseUrl}/auth/login?oidc_error=login_failed");
            }

            if (pair.MfaRequired && !string.IsNullOrWhiteSpace(pair.MfaChallengeToken))
            {
                return Results.Redirect($"{baseUrl}/auth/login?mfa_token={Uri.EscapeDataString(pair.MfaChallengeToken)}");
            }

            AuthCookies.AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
            var qs = string.IsNullOrWhiteSpace(returnUrl) ? string.Empty : $"?returnUrl={Uri.EscapeDataString(returnUrl)}";
            return Results.Redirect($"{baseUrl}/auth/oidc-callback{qs}");
        })
        .AllowAnonymous()
        .WithTags(ApiTags.Auth);

        app.MapPost(IdentityRoutes.OidcStartRoute, async (
            string provider,
            ICurrentUser currentUser,
            StartExternalOidcCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(provider, currentUser.UserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithTags(ApiTags.Auth);

        app.MapPost(IdentityRoutes.OidcCallbackRoute, async (
            string provider,
            OidcCallbackRequest request,
            ICurrentUser currentUser,
            CompleteExternalLinkCallbackCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(provider, userId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{IdentityRoutes.ExternalLoginsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapDelete(IdentityRoutes.ExternalLoginByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            UnlinkExternalLoginCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, id, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);
    }
}
