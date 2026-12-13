using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class RefreshSession : AuditableEntity<Guid>
{
    private RefreshSession() { }

    public Guid UserId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public Guid? ReplacedBySessionId { get; private set; }
    public string DeviceInfo { get; private set; } = string.Empty;
    public DateTimeOffset LastActiveAtUtc { get; private set; }
    public string? MaskedIp { get; private set; }
    public string DeviceSummary { get; private set; } = "Unknown device";

    public bool IsRevoked => RevokedAtUtc.HasValue;
    public bool IsExpired(DateTimeOffset nowUtc) => ExpiresAtUtc <= nowUtc;

    public static RefreshSession Create(
        Guid userId,
        Guid familyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        string deviceInfo,
        DateTimeOffset? nowUtc = null,
        string? rawIp = null) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        FamilyId = familyId,
        TokenHash = tokenHash,
        ExpiresAtUtc = expiresAtUtc,
        DeviceInfo = deviceInfo.Length > IdentityLimits.DeviceInfoMaxLength
            ? deviceInfo[..IdentityLimits.DeviceInfoMaxLength]
            : deviceInfo,
        LastActiveAtUtc = nowUtc ?? DateTimeOffset.UtcNow,
        MaskedIp = MaskIpAddress(rawIp),
        DeviceSummary = SummarizeDevice(deviceInfo)
    };

    public static string SummarizeDevice(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent) || userAgent.Equals("unknown", StringComparison.OrdinalIgnoreCase))
        {
            return "Web browser";
        }

        var ua = userAgent;
        var browser = ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ? "Edge"
            : ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) ? "Chrome"
            : ua.Contains("Firefox/", StringComparison.OrdinalIgnoreCase) ? "Firefox"
            : ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase) ? "Safari"
            : "Browser";

        var os = ua.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows"
            : ua.Contains("Mac OS X", StringComparison.OrdinalIgnoreCase) ? "macOS"
            : ua.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android"
            : ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || ua.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iOS"
            : ua.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux"
            : "Desktop";

        return $"{browser} on {os}";
    }

    public static string? MaskIpAddress(string? rawIp)
    {
        if (string.IsNullOrWhiteSpace(rawIp)) return null;
        var trimmed = rawIp.Trim();
        if (trimmed is "::1" or "127.0.0.1") return "127.0.0.x";
        var parts = trimmed.Split('.');
        if (parts.Length == 4)
        {
            return $"{parts[0]}.{parts[1]}.{parts[2]}.x";
        }

        var colonParts = trimmed.Split(':');
        if (colonParts.Length >= 3)
        {
            return $"{colonParts[0]}:{colonParts[1]}:{colonParts[2]}::xxxx";
        }

        return null;
    }

    public void Revoke(DateTimeOffset revokedAtUtc, Guid? replacedBySessionId = null)
    {
        RevokedAtUtc ??= revokedAtUtc;
        ReplacedBySessionId ??= replacedBySessionId;
    }
}
