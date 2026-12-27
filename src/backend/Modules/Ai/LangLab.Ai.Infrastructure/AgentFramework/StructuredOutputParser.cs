using System.Text.Json;
using System.Text.Json.Nodes;
using LangLab.Ai.Application.Common.Abstractions;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Parses and validates structured JSON outputs without unsafe auto-repair.
/// Explicitly separates empty output, JSON syntax/deserialization errors, and JSON Schema structural mismatches.
/// </summary>
public static class StructuredOutputParser
{
    public static (TOutput Parsed, string CleanedJson) ParseAndValidate<TOutput>(
        string? rawText,
        bool validateStrictSchema)
        where TOutput : notnull
    {
        var cleaned = StripCodeFences(rawText);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                "AI provider returned empty output.",
                detailCategory: "empty_response");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(cleaned);
        }
        catch (JsonException ex)
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                "AI provider returned malformed JSON that failed deserialization.",
                innerException: ex,
                detailCategory: "json_deserialization_failed");
        }

        using (doc)
        {
            ValidateAgainstSchema<TOutput>(doc.RootElement, validateStrictSchema);
        }

        TOutput? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<TOutput>(cleaned, AiStructuredOutputJsonContext.CombinedOptions);
        }
        catch (JsonException ex)
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                $"AI provider JSON could not be deserialized into '{typeof(TOutput).Name}'.",
                innerException: ex,
                detailCategory: "json_deserialization_failed");
        }

        if (parsed is null)
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                $"AI provider returned null when deserializing '{typeof(TOutput).Name}'.",
                detailCategory: "empty_response");
        }

        return (parsed, cleaned);
    }

    public static void ValidateTypedResult<TOutput>(TOutput? result, string? rawText)
        where TOutput : notnull
    {
        if (result is null)
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                $"AI provider returned empty or null typed output for '{typeof(TOutput).Name}'.",
                detailCategory: "empty_response");
        }

        if (!string.IsNullOrWhiteSpace(rawText))
        {
            var cleaned = StripCodeFences(rawText);
            if (!string.IsNullOrWhiteSpace(cleaned) && cleaned[0] == '{')
            {
                try
                {
                    using var doc = JsonDocument.Parse(cleaned);
                    ValidateAgainstSchema<TOutput>(doc.RootElement, validateStrictSchema: false);
                }
                catch (JsonException)
                {
                    // Typed response was already deserialized by the framework; do not fail if rawText contains extra prose.
                }
            }
        }
    }

    private static void ValidateAgainstSchema<TOutput>(JsonElement root, bool validateStrictSchema)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                $"Expected JSON object root for '{typeof(TOutput).Name}', but received '{root.ValueKind}'.",
                detailCategory: "schema_mismatch");
        }

        if (typeof(TOutput) == typeof(JsonElement) ||
            typeof(TOutput) == typeof(JsonNode) ||
            typeof(TOutput) == typeof(JsonObject))
        {
            return;
        }

        var expectedKinds = AzureStructuredOutputSchema<TOutput>.ExpectedPropertyKinds;
        if (expectedKinds.Count == 0)
        {
            return;
        }

        var matchedKnownProperty = false;
        foreach (var prop in root.EnumerateObject())
        {
            if (expectedKinds.TryGetValue(prop.Name, out var allowedKinds))
            {
                matchedKnownProperty = true;
                if (prop.Value.ValueKind != JsonValueKind.Null && !allowedKinds.Contains(prop.Value.ValueKind))
                {
                    throw new AiProviderException(
                        AiProviderErrorKind.InvalidOutput,
                        $"Property '{prop.Name}' on '{typeof(TOutput).Name}' has unexpected JSON type '{prop.Value.ValueKind}'.",
                        detailCategory: "schema_mismatch");
                }
            }
            else if (validateStrictSchema)
            {
                throw new AiProviderException(
                    AiProviderErrorKind.InvalidOutput,
                    $"Unexpected additional property '{prop.Name}' in strict schema output for '{typeof(TOutput).Name}'.",
                    detailCategory: "schema_mismatch");
            }
        }

        if (!matchedKnownProperty)
        {
            throw new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                $"JSON object did not match any declared properties of '{typeof(TOutput).Name}'.",
                detailCategory: "schema_mismatch");
        }

        if (validateStrictSchema)
        {
            foreach (var (propName, allowedKinds) in expectedKinds)
            {
                var isNullable = allowedKinds.Contains(JsonValueKind.Null);
                if (!isNullable && !HasPropertyCaseInsensitive(root, propName))
                {
                    throw new AiProviderException(
                        AiProviderErrorKind.InvalidOutput,
                        $"Required property '{propName}' is missing in strict schema output for '{typeof(TOutput).Name}'.",
                        detailCategory: "schema_mismatch");
                }
            }
        }
    }

    private static bool HasPropertyCaseInsensitive(JsonElement obj, string name)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Removes outer Markdown code fences (e.g. ```json, ```JSON, ```jsonc, ``` with \n or \r\n)
    /// without altering valid JSON payloads or embedded backticks inside JSON strings.
    /// </summary>
    public static string StripCodeFences(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var trimmed = text.Trim();

        // Fast path: already starts with JSON object/array — never touch embedded backticks!
        if (trimmed[0] is '{' or '[')
        {
            return trimmed;
        }

        // Only strip outer markdown code fence when text starts with ``` (opening fence line)
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var lineEnd = trimmed.IndexOf('\n');
        if (lineEnd < 0)
        {
            // Single-line malformed fence like "```json" or "```{}```"
            var rest = trimmed[3..].Trim();
            if (rest.EndsWith("```", StringComparison.Ordinal))
            {
                rest = rest[..^3].Trim();
            }

            // Strip optional language tag if followed by whitespace (e.g., "```json {\"a\":1}```")
            var firstSpace = rest.IndexOfAny([' ', '\t']);
            if (firstSpace > 0 && IsValidFenceLanguageTag(rest[..firstSpace]))
            {
                rest = rest[(firstSpace + 1)..].Trim();
            }

            return rest;
        }

        var openingLine = trimmed[3..lineEnd].Trim('\r', ' ', '\t');
        if (openingLine.Length > 0 && !IsValidFenceLanguageTag(openingLine))
        {
            // Not a standard fence header (e.g. inline content on first line after ```)
            var inner = trimmed[3..].Trim();
            return StripTrailingFenceLine(inner);
        }

        var body = trimmed[(lineEnd + 1)..];
        return StripTrailingFenceLine(body).Trim();
    }

    private static bool IsValidFenceLanguageTag(string tag)
    {
        foreach (var ch in tag)
        {
            if (!char.IsLetterOrDigit(ch) && ch is not '-' and not '_' and not '+')
            {
                return false;
            }
        }

        return true;
    }

    private static string StripTrailingFenceLine(string content)
    {
        var trimmedEnd = content.TrimEnd();
        if (!trimmedEnd.EndsWith("```", StringComparison.Ordinal))
        {
            return trimmedEnd;
        }

        // Only strip closing ``` if it sits on its own line (or at the very start of the string)
        var fenceIndex = trimmedEnd.Length - 3;
        if (fenceIndex == 0)
        {
            return string.Empty;
        }

        var lineStart = trimmedEnd.LastIndexOf('\n', fenceIndex - 1);
        var prefixOnLine = lineStart >= 0
            ? trimmedEnd[(lineStart + 1)..fenceIndex]
            : trimmedEnd[..fenceIndex];

        if (string.IsNullOrWhiteSpace(prefixOnLine))
        {
            return trimmedEnd[..fenceIndex].TrimEnd('\r', '\n', ' ', '\t');
        }

        // Closing ``` appeared inline at end of JSON line (e.g. `{"a":1}```) — strip only if not inside string
        return trimmedEnd[..fenceIndex].TrimEnd();
    }
}
