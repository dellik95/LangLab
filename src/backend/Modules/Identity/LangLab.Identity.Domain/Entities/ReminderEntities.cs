using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class ReminderPreference : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public bool EmailEnabled { get; private set; }
    public bool PushEnabled { get; private set; }
    public string PreferredLocalTime { get; private set; } = "19:00";
    public string Timezone { get; private set; } = "Europe/Kyiv";
    public string DaysOfWeekCsv { get; private set; } = "Mon,Tue,Wed,Thu,Fri";
    public bool StreakRiskEnabled { get; private set; } = true;
    public bool SrsDueEnabled { get; private set; } = true;
    public string QuietHoursStart { get; private set; } = "22:00";
    public string QuietHoursEnd { get; private set; } = "08:00";
    public string UnsubscribeToken { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private ReminderPreference() { }

    public static ReminderPreference CreateDefault(Guid userId, string? timezone, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        EmailEnabled = false, // GDPR opt-in by default (#52)
        PushEnabled = false,
        PreferredLocalTime = "19:00",
        Timezone = string.IsNullOrWhiteSpace(timezone) ? "Europe/Kyiv" : timezone.Trim(),
        DaysOfWeekCsv = "Mon,Tue,Wed,Thu,Fri",
        StreakRiskEnabled = true,
        SrsDueEnabled = true,
        QuietHoursStart = "22:00",
        QuietHoursEnd = "08:00",
        UnsubscribeToken = $"{Guid.NewGuid():N}{Guid.NewGuid():N}",
        UpdatedAtUtc = nowUtc
    };

    public void Update(
        bool emailEnabled,
        bool pushEnabled,
        string preferredLocalTime,
        string timezone,
        string daysOfWeekCsv,
        bool streakRiskEnabled,
        bool srsDueEnabled,
        string quietHoursStart,
        string quietHoursEnd,
        DateTimeOffset nowUtc)
    {
        EmailEnabled = emailEnabled;
        PushEnabled = pushEnabled;
        if (!string.IsNullOrWhiteSpace(preferredLocalTime)) PreferredLocalTime = preferredLocalTime.Trim();
        if (!string.IsNullOrWhiteSpace(timezone)) Timezone = timezone.Trim();
        if (!string.IsNullOrWhiteSpace(daysOfWeekCsv)) DaysOfWeekCsv = daysOfWeekCsv.Trim();
        StreakRiskEnabled = streakRiskEnabled;
        SrsDueEnabled = srsDueEnabled;
        if (!string.IsNullOrWhiteSpace(quietHoursStart)) QuietHoursStart = quietHoursStart.Trim();
        if (!string.IsNullOrWhiteSpace(quietHoursEnd)) QuietHoursEnd = quietHoursEnd.Trim();
        UpdatedAtUtc = nowUtc;
    }

    public void UnsubscribeAllEmail(DateTimeOffset nowUtc)
    {
        EmailEnabled = false;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class PushSubscription : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public string? UserAgent { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private PushSubscription() { }

    public static PushSubscription Create(
        Guid userId,
        string endpoint,
        string p256dh,
        string auth,
        string? userAgent,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Endpoint = endpoint.Trim(),
        P256dh = p256dh.Trim(),
        Auth = auth.Trim(),
        UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim()[..Math.Min(256, userAgent.Trim().Length)],
        CreatedAtUtc = nowUtc
    };
}

public sealed class ReminderDelivery : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string ReminderType { get; private set; } = "DailyStudy";
    public string TargetLanguage { get; private set; } = "es";
    public string LocalDate { get; private set; } = string.Empty;
    public string Channel { get; private set; } = "Email";
    public DateTimeOffset SentAtUtc { get; private set; }

    private ReminderDelivery() { }

    public static ReminderDelivery Create(
        Guid userId,
        string reminderType,
        string targetLanguage,
        string localDate,
        string channel,
        DateTimeOffset sentAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        ReminderType = reminderType.Trim(),
        TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
        LocalDate = localDate.Trim(),
        Channel = channel.Trim(),
        SentAtUtc = sentAtUtc
    };
}
