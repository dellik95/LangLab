using System.Text.Json;

namespace LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;

internal static class WebhookJson
{
    internal static JsonElement Child(this JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) ? value : default;

    internal static string? Text(this JsonElement obj, string key) =>
        obj.Child(key) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    internal static string? Reference(this JsonElement obj, string key) =>
        obj.Child(key) is { ValueKind: JsonValueKind.Object } expanded ? expanded.Text(WebhookFields.Id) : obj.Text(key);

    internal static int? Amount(this JsonElement obj, string key) =>
        obj.Child(key) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var cents) ? cents : null;

    internal static DateTimeOffset? Timestamp(this JsonElement obj, string key) =>
        obj.Child(key) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt64(out var seconds)
            && seconds > 0 && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
                ? DateTimeOffset.FromUnixTimeSeconds(seconds)
                : null;

    internal static JsonElement FirstItem(this JsonElement array) =>
        array.ValueKind == JsonValueKind.Array && array.GetArrayLength() > 0 ? array[0] : default;
}
