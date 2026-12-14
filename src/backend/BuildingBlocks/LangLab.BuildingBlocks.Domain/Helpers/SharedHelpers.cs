using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LangLab.BuildingBlocks.Domain.Helpers;

public static class LanguageNormalization
{
    public const string DefaultLanguage = "es";

    /// <summary>
    /// Normalizes a BCP-47 or ISO-639 language tag (e.g. "es-ES", " ES ") to a lowercase primary language code.
    /// </summary>
    public static string Normalize(string? languageCode, string fallback = DefaultLanguage)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return fallback;
        }

        var trimmed = languageCode.Trim().ToLowerInvariant();
        var dash = trimmed.IndexOf('-');
        if (dash > 0)
        {
            trimmed = trimmed[..dash];
        }

        return string.IsNullOrWhiteSpace(trimmed) ? fallback : trimmed;
    }
}

public static class HashingHelpers
{
    private const int GuidByteCount = 16;

    public static Guid StableId(string key) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, GuidByteCount));

    public static string Sha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

public static class LangLabJsonOptions
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static readonly JsonSerializerOptions WebWithStringEnums = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };
}
