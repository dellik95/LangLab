using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Http;

namespace LangLab.Identity.Application.Common;

internal static class AuthCookies
{
    private const string AuthCookiePath = "/api/auth";

    public static void AppendRefreshCookie(HttpContext httpContext, string rawToken, DateTimeOffset expiresAtUtc)
    {
        httpContext.Response.Cookies.Append(
            IdentitySessionProtocol.RefreshCookieName,
            rawToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = AuthCookiePath,
                Expires = expiresAtUtc
            });
    }

    public static void ClearRefreshCookie(HttpContext httpContext)
    {
        httpContext.Response.Cookies.Delete(
            IdentitySessionProtocol.RefreshCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = AuthCookiePath
            });
    }
}
