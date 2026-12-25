
namespace LangLab.Community.Application.Features.Leaderboards;

internal static class LeaderboardsRules
{
    public static string ResolveLeague(int periodXp) => periodXp switch
    {
        >= 1500 => "Diamond",
        >= 800 => "Sapphire",
        >= 400 => "Gold",
        >= 150 => "Silver",
        _ => "Bronze"
    };

    public static (DateTimeOffset FromUtc, DateTimeOffset ToUtc) ComputePeriodWindow(string period, DateTimeOffset nowUtc)
    {
        if (period == "monthly")
        {
            var monthStart = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
            return (monthStart, monthStart.AddMonths(1));
        }

        var diff = ((int)nowUtc.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var weekStart = new DateTimeOffset(nowUtc.UtcDateTime.Date.AddDays(-diff), TimeSpan.Zero);
        return (weekStart, weekStart.AddDays(7));
    }

    internal static string NormalizeLanguage(string? targetLanguage) =>
        string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();

    internal static string SanitizeAlias(string? alias)
    {
        var trimmed = (alias ?? string.Empty).Trim();
        return trimmed.Length > 40 ? trimmed[..40] : trimmed;
    }
}
