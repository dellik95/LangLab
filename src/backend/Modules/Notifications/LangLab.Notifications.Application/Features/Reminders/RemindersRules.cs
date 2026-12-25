using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Notifications.Domain.Entities;

namespace LangLab.Notifications.Application.Features.Reminders;

public static class RemindersRules
{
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
                 <p>Ваша щоденна ціль за балами чекає на вас. Виконайте кілька вправ, збережіть навчальну серію та повторіть слова в SRS.</p>
                 <p><a href="{appUrl}" style="display:inline-block;padding:12px 20px;background:#4F46E5;color:#fff;text-decoration:none;border-radius:10px;font-weight:bold;">Продовжити навчання</a></p>
                 <hr style="margin:24px 0;border:none;border-top:1px solid #e5e7eb;" />
                 <p style="font-size:12px;color:#6b7280;">Не хочете отримувати нагадування? <a href="{unsubscribeUrl}">Відписатися в один клік</a>.</p>
               </div>
               """
            : $"""
               <div style="font-family:sans-serif;max-width:560px;margin:0 auto;padding:24px;">
                 <h2>Hi {safeName}!</h2>
                 <p>Your daily points goal is waiting for you. Complete a few exercises to keep your streak alive and review due SRS flashcards.</p>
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

    internal static ReminderPreferenceDto Map(ReminderPreference p, int pushCount) => new(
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
