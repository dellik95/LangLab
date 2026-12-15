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

        var requestLocale = SessionLocale.FromRequest(context);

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
}
