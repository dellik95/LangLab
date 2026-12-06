using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Reminders;

public sealed record ReminderPreferenceDto(
    bool EmailEnabled,
    bool PushEnabled,
    string PreferredLocalTime,
    string Timezone,
    IReadOnlyList<string> DaysOfWeek,
    bool StreakRiskEnabled,
    bool SrsDueEnabled,
    string QuietHoursStart,
    string QuietHoursEnd,
    int ActivePushSubscriptions,
    DateTimeOffset UpdatedAtUtc);

public sealed record UpdateReminderPreferenceRequest(
    bool EmailEnabled,
    bool PushEnabled,
    string PreferredLocalTime,
    string Timezone,
    IReadOnlyList<string> DaysOfWeek,
    bool StreakRiskEnabled,
    bool SrsDueEnabled,
    string QuietHoursStart,
    string QuietHoursEnd);

public sealed record RegisterPushSubscriptionRequest(
    string Endpoint,
    string P256dh,
    string Auth);

public sealed record UnsubscribeResultDto(bool Unsubscribed, string Message);

public sealed record TestReminderResultDto(bool Sent, string RecipientEmail, string UnsubscribeUrl);

public interface IRemindersRepository
{
    Task<ReminderPreference?> FindPreferenceByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ReminderPreference?> FindPreferenceByUnsubscribeTokenAsync(string token, CancellationToken cancellationToken = default);
    Task AddPreferenceAsync(ReminderPreference preference, CancellationToken cancellationToken = default);
    Task<int> CountPushSubscriptionsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PushSubscription?> FindPushSubscriptionByEndpointAsync(Guid userId, string endpoint, CancellationToken cancellationToken = default);
    Task AddPushSubscriptionAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
    Task RemovePushSubscriptionAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
    Task<(string Email, string DisplayName, string UiLocale, string Timezone)?> FindUserRecipientAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(ReminderPreference Pref, string Email, string DisplayName, string UiLocale)>> GetEmailEnabledPreferencesAsync(CancellationToken cancellationToken = default);
    Task<bool> HasDeliveryAsync(Guid userId, string reminderType, string targetLanguage, string localDate, CancellationToken cancellationToken = default);
    Task AddDeliveryAsync(ReminderDelivery delivery, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class RemindersHandler(
    IRemindersRepository repository,
    IEmailSender emailSender,
    IClock clock)
{
    public async Task<ReminderPreferenceDto> GetOrCreatePreferenceAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            var user = await repository.FindUserRecipientAsync(userId, cancellationToken);
            pref = ReminderPreference.CreateDefault(userId, user?.Timezone, clock.UtcNow);
            await repository.AddPreferenceAsync(pref, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        var pushCount = await repository.CountPushSubscriptionsAsync(userId, cancellationToken);
        return Map(pref, pushCount);
    }

    public async Task<ReminderPreferenceDto> UpdatePreferenceAsync(
        Guid userId,
        UpdateReminderPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            pref = ReminderPreference.CreateDefault(userId, request.Timezone, clock.UtcNow);
            await repository.AddPreferenceAsync(pref, cancellationToken);
        }

        var daysCsv = request.DaysOfWeek is { Count: > 0 }
            ? string.Join(",", request.DaysOfWeek.Select(d => d.Trim()).Where(d => d.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            : "Mon,Tue,Wed,Thu,Fri";

        pref.Update(
            request.EmailEnabled,
            request.PushEnabled,
            request.PreferredLocalTime,
            request.Timezone,
            daysCsv,
            request.StreakRiskEnabled,
            request.SrsDueEnabled,
            request.QuietHoursStart,
            request.QuietHoursEnd,
            clock.UtcNow);

        await repository.SaveChangesAsync(cancellationToken);
        var pushCount = await repository.CountPushSubscriptionsAsync(userId, cancellationToken);
        return Map(pref, pushCount);
    }

    public async Task<CommandOutcome> RegisterPushSubscriptionAsync(
        Guid userId,
        RegisterPushSubscriptionRequest request,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Endpoint) || string.IsNullOrWhiteSpace(request.P256dh) || string.IsNullOrWhiteSpace(request.Auth))
        {
            return (DomainFailure)ValidationFailure.ForField("endpoint", "Push subscription endpoint, p256dh, and auth keys are required.");
        }

        var existing = await repository.FindPushSubscriptionByEndpointAsync(userId, request.Endpoint.Trim(), cancellationToken);
        if (existing is null)
        {
            var created = PushSubscription.Create(userId, request.Endpoint, request.P256dh, request.Auth, userAgent, clock.UtcNow);
            await repository.AddPushSubscriptionAsync(created, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        return Success.Value;
    }

    public async Task<CommandOutcome> DeletePushSubscriptionAsync(
        Guid userId,
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.FindPushSubscriptionByEndpointAsync(userId, endpoint.Trim(), cancellationToken);
        if (existing is not null)
        {
            await repository.RemovePushSubscriptionAsync(existing, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        return Success.Value;
    }

    public async Task<Outcome<TestReminderResultDto>> SendTestReminderAsync(
        Guid userId,
        string publicBaseUrl,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserRecipientAsync(userId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure("identity.user_not_found", "User not found.");
        }

        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            pref = ReminderPreference.CreateDefault(userId, user.Value.Timezone, clock.UtcNow);
            await repository.AddPreferenceAsync(pref, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        var unsubscribeUrl = BuildUnsubscribeUrl(publicBaseUrl, pref.UnsubscribeToken);
        var message = BuildStudyReminderEmail(
            user.Value.Email,
            user.Value.DisplayName,
            user.Value.UiLocale,
            publicBaseUrl,
            unsubscribeUrl);

        await emailSender.SendAsync(message, cancellationToken);
        return new TestReminderResultDto(true, user.Value.Email, unsubscribeUrl);
    }

    public async Task<Outcome<UnsubscribeResultDto>> UnsubscribeByTokenAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return (DomainFailure)ValidationFailure.ForField("token", "Unsubscribe token is required.");
        }

        var pref = await repository.FindPreferenceByUnsubscribeTokenAsync(token.Trim(), cancellationToken);
        if (pref is null)
        {
            return (DomainFailure)new NotFoundFailure("notifications.invalid_token", "Invalid or expired unsubscribe link.");
        }

        pref.UnsubscribeAllEmail(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return new UnsubscribeResultDto(true, "You have been unsubscribed from LangLab study reminder emails.");
    }

    public static string BuildUnsubscribeUrl(string publicBaseUrl, string token) =>
        $"{publicBaseUrl.TrimEnd('/')}/unsubscribe?token={Uri.EscapeDataString(token)}";

    public static TransactionalEmailMessage BuildStudyReminderEmail(
        string toEmail,
        string displayName,
        string uiLocale,
        string publicBaseUrl,
        string unsubscribeUrl)
    {
        var isUk = string.Equals(uiLocale, "uk", StringComparison.OrdinalIgnoreCase);
        var appUrl = $"{publicBaseUrl.TrimEnd('/')}/app";
        var apiOneClickUrl = $"{publicBaseUrl.TrimEnd('/')}/api/notifications/unsubscribe?token={Uri.EscapeDataString(unsubscribeUrl.Split("token=").LastOrDefault() ?? string.Empty)}";

        var subject = isUk
            ? "LangLab: час для щоденної практики мови!"
            : "LangLab: time for your daily language practice!";

        var safeName = System.Net.WebUtility.HtmlEncode(displayName);
        var html = isUk
            ? $"""
               <div style="font-family:sans-serif;max-width:560px;margin:0 auto;padding:24px;">
                 <h2>Привіт, {safeName}!</h2>
                 <p>Ваша щоденна 10-хвилинна сесія чекає на вас. Збережіть свою навчальну серію та повторіть слова в SRS.</p>
                 <p><a href="{appUrl}" style="display:inline-block;padding:12px 20px;background:#4F46E5;color:#fff;text-decoration:none;border-radius:10px;font-weight:bold;">Продовжити навчання</a></p>
                 <hr style="margin:24px 0;border:none;border-top:1px solid #e5e7eb;" />
                 <p style="font-size:12px;color:#6b7280;">Не хочете отримувати нагадування? <a href="{unsubscribeUrl}">Відписатися в один клік</a>.</p>
               </div>
               """
            : $"""
               <div style="font-family:sans-serif;max-width:560px;margin:0 auto;padding:24px;">
                 <h2>Hi {safeName}!</h2>
                 <p>Your daily 10-minute language session is ready. Keep your streak alive and review due SRS flashcards.</p>
                 <p><a href="{appUrl}" style="display:inline-block;padding:12px 20px;background:#4F46E5;color:#fff;text-decoration:none;border-radius:10px;font-weight:bold;">Continue learning</a></p>
                 <hr style="margin:24px 0;border:none;border-top:1px solid #e5e7eb;" />
                 <p style="font-size:12px;color:#6b7280;">Prefer not to receive reminders? <a href="{unsubscribeUrl}">One-click unsubscribe</a>.</p>
               </div>
               """;

        var text = isUk
            ? $"Привіт, {displayName}! Час для щоденної практики у LangLab: {appUrl}\nВідписатися: {unsubscribeUrl}"
            : $"Hi {displayName}! Time for your daily practice in LangLab: {appUrl}\nUnsubscribe: {unsubscribeUrl}";

        // RFC 8058 One-Click Unsubscribe headers (#52 [X03])
        var headers = new Dictionary<string, string>
        {
            ["List-Unsubscribe"] = $"<{apiOneClickUrl}>, <{unsubscribeUrl}>",
            ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click"
        };

        return new TransactionalEmailMessage(toEmail, subject, html, text, headers);
    }

    private static ReminderPreferenceDto Map(ReminderPreference p, int pushCount) => new(
        p.EmailEnabled,
        p.PushEnabled,
        p.PreferredLocalTime,
        p.Timezone,
        p.DaysOfWeekCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        p.StreakRiskEnabled,
        p.SrsDueEnabled,
        p.QuietHoursStart,
        p.QuietHoursEnd,
        pushCount,
        p.UpdatedAtUtc);
}
