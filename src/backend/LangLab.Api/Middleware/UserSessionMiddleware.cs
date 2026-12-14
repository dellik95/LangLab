using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Contracts.Authorization;
using LangLab.Identity.Domain.Constants;

namespace LangLab.Api.Middleware;

/// <summary>
/// Hydrates <see cref="IUserSessionAccessor"/> once per API/Hub request after authentication &amp; authorization
/// with the caller's identity, resolved UI locale, active target language, timezone, plan, and feature entitlements.
/// </summary>
public sealed class UserSessionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        ICurrentUser currentUser,
        IUserSessionContextInitializer sessionInitializer,
        IUserSessionProfileReader profileReader,
        IEntitlementChecker entitlementChecker)
    {
        var path = context.Request.Path;
        var isApiOrHub = path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase);

        if (!isApiOrHub)
        {
            await next(context);
            return;
        }

        var requestLocale = ResolveLocaleFromRequest(context);

        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            sessionInitializer.Initialize(UserSessionContext.AnonymousDefault with
            {
                UiLocale = requestLocale ?? DefaultLocales.Ukrainian
            });

            await next(context);
            return;
        }

        var ct = context.RequestAborted;
        var profile = await profileReader.GetAsync(userId, ct);
        var entitlements = await entitlementChecker.GetUserEntitlementsAsync(userId, ct);

        var resolvedLocale = requestLocale
            ?? profile?.UiLocale
            ?? DefaultLocales.Ukrainian;

        var session = new UserSessionContext(
            UserId: userId,
            Email: currentUser.Email,
            IsAuthenticated: true,
            Roles: currentUser.Roles,
            UiLocale: resolvedLocale,
            ActiveTargetLanguage: profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish,
            Timezone: profile?.Timezone ?? OnboardingConstants.DefaultTimezone,
            PlanCode: entitlements.PlanCode,
            PlanName: entitlements.PlanName,
            Entitlements: entitlements.Entitlements);

        sessionInitializer.Initialize(session);
        await next(context);
    }

    internal static string? ResolveLocaleFromRequest(HttpContext context)
    {
        if (context.Request.Query.TryGetValue("locale", out var queryValues))
        {
            var fromQuery = ParseSupportedLocale(queryValues.ToString());
            if (fromQuery is not null)
            {
                return fromQuery;
            }
        }

        var acceptLanguage = context.Request.Headers.AcceptLanguage.ToString();
        if (!string.IsNullOrWhiteSpace(acceptLanguage))
        {
            foreach (var segment in acceptLanguage.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var tag = segment.Split(';', 2)[0].Trim();
                var parsed = ParseSupportedLocale(tag);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
        }

        return null;
    }

    private static string? ParseSupportedLocale(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var primary = raw.Trim().ToLowerInvariant().Split(['-', '_'], 2)[0];
        return primary switch
        {
            DefaultLocales.Ukrainian => DefaultLocales.Ukrainian,
            DefaultLocales.English => DefaultLocales.English,
            _ => null
        };
    }
}
