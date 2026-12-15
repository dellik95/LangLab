using System.Text.Json;

namespace LangLab.Content.Application;

internal static class StoredList
{
    internal static IReadOnlyList<T> Read<T>(string json, JsonSerializerOptions options)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
