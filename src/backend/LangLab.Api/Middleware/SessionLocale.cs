using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Api.Middleware;

// UI locale only. Course language always comes from the learning profile or the specific command.
internal static class SessionLocale
{
    internal static string? FromRequest(HttpContext context)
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
