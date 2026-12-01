using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.BuildingBlocks.Infrastructure.Localization;

public sealed partial class JsonResourceLocalizationService : ILocalizationService
{
    private const string ResourceMarker = ".Resources.i18n.";
    private const string JsonExtension = ".json";

    [GeneratedRegex(@"\{\{(\w+)\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();

    private readonly FrozenDictionary<string, FrozenDictionary<string, string>> _catalogs;

    [ActivatorUtilitiesConstructor]
    public JsonResourceLocalizationService()
        : this([typeof(JsonResourceLocalizationService).Assembly])
    {
    }

    public JsonResourceLocalizationService(IEnumerable<Assembly> assemblies)
    {
        var sourceAssemblies = assemblies.ToArray();
        if (sourceAssemblies.Length == 0)
        {
            sourceAssemblies = [typeof(JsonResourceLocalizationService).Assembly];
        }

        var loaded = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var assembly in sourceAssemblies)
        {
            foreach (var resourceName in assembly.GetManifestResourceNames())
            {
                var markerIndex = resourceName.IndexOf(ResourceMarker, StringComparison.OrdinalIgnoreCase);
                if (markerIndex < 0 || !resourceName.EndsWith(JsonExtension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var locale = resourceName[(markerIndex + ResourceMarker.Length)..^JsonExtension.Length];
                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream is null)
                {
                    continue;
                }

                using var doc = JsonDocument.Parse(stream);
                if (!loaded.TryGetValue(locale, out var map))
                {
                    map = new Dictionary<string, string>(StringComparer.Ordinal);
                    loaded[locale] = map;
                }

                FlattenObject(doc.RootElement, string.Empty, map);
            }
        }

        _catalogs = loaded.ToFrozenDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.ToFrozenDictionary(StringComparer.Ordinal),
            StringComparer.OrdinalIgnoreCase);
    }

    public string GetString(
        string key,
        string? locale = null,
        IReadOnlyDictionary<string, object?>? parameters = null)
    {
        var resolvedLocale = NormalizeLocale(locale);
        var template = TryLookup(resolvedLocale, key)
            ?? TryLookup(DefaultLocales.Ukrainian, key)
            ?? key;

        if (parameters is null || parameters.Count == 0)
        {
            return template;
        }

        return PlaceholderRegex().Replace(template, match =>
        {
            var token = match.Groups[1].Value;
            return parameters.TryGetValue(token, out var value)
                ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty
                : match.Value;
        });
    }

    private string? TryLookup(string locale, string key) =>
        _catalogs.TryGetValue(locale, out var map) && map.TryGetValue(key, out var value)
            ? value
            : null;

    private static string NormalizeLocale(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return DefaultLocales.Ukrainian;
        }

        var primary = locale.Trim().Split('-', '_')[0].ToLowerInvariant();
        return string.IsNullOrEmpty(primary) ? DefaultLocales.Ukrainian : primary;
    }

    private static void FlattenObject(JsonElement element, string prefix, Dictionary<string, string> target)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in element.EnumerateObject())
        {
            var fullKey = string.IsNullOrEmpty(prefix) ? property.Name : $"{prefix}.{property.Name}";
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                FlattenObject(property.Value, fullKey, target);
            }
            else if (property.Value.ValueKind == JsonValueKind.String)
            {
                target[fullKey] = property.Value.GetString() ?? string.Empty;
            }
        }
    }
}
