using System.Security.Cryptography;
using System.Text;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Admin;

internal static class AdminAiAnalyticsRules
{
    internal const decimal UsdToEurRate = 0.92m;

    internal static AdminAiSafetyReportDto MapSafetyReport(AiSafetyReport r) => new(
        r.Id,
        AnonymizeUserId(r.UserId),
        r.AgentKey,
        r.TraceId,
        r.Reason,
        r.Snippet,
        r.Status.ToString(),
        r.ResolutionNote,
        r.ReviewedBy,
        r.ReviewedAtUtc,
        r.CreatedAtUtc);

    internal static (string Period, int Days) ParsePeriod(string? period) =>
        period?.Trim().ToLowerInvariant() switch
        {
            "7d" => ("7d", 7),
            "90d" => ("90d", 90),
            _ => ("30d", 30)
        };

    internal static string? NormalizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        return value.Trim().ToLowerInvariant();
    }

    internal static decimal ToEur(decimal usd) => Math.Round(usd * UsdToEurRate, 6, MidpointRounding.AwayFromZero);

    internal static string AnonymizeUserId(Guid userId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(userId.ToString("N")));
        return $"usr_{Convert.ToHexString(hash)[..8].ToLowerInvariant()}";
    }
}
