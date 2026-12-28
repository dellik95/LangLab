using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Builds a provider-agnostic strict JSON Schema from any C# output DTO (preserving <see cref="System.ComponentModel.DescriptionAttribute"/>
/// metadata) compatible with Azure OpenAI Strict Mode, OpenAI Structured Outputs, and Ollama GBNF <c>json_schema</c>.
/// </summary>
internal static class StructuredOutputSchema<T>
{
    private static readonly string RawJson = Build();

    public static readonly BinaryData Json = BinaryData.FromString(RawJson);
    public static readonly JsonElement Element = ParseElement(RawJson);
    public static readonly IReadOnlyDictionary<string, HashSet<JsonValueKind>> ExpectedPropertyKinds = ExtractPropertyKinds(Element);

    private static JsonElement ParseElement(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static string Build()
    {
        // Strict structured outputs (Azure OpenAI / OpenAI / Ollama) require closed objects and explicit required keys.
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(JsonSerializerOptions.Web, typeof(T),
            new JsonSchemaExporterOptions
            {
                TreatNullObliviousAsNonNullable = true,
                TransformSchemaNode = (context, node) =>
                {
                    if (node is JsonObject obj)
                    {
                        var attributeProvider = context.PropertyInfo?.AttributeProvider
                            ?? (System.Reflection.ICustomAttributeProvider)context.TypeInfo.Type;
                        var description = attributeProvider
                            .GetCustomAttributes(typeof(DescriptionAttribute), inherit: true)
                            .OfType<DescriptionAttribute>()
                            .FirstOrDefault()?.Description;
                        if (!string.IsNullOrWhiteSpace(description) && !obj.ContainsKey("description"))
                        {
                            obj["description"] = description;
                        }

                        if (obj["properties"] is JsonObject properties)
                        {
                            obj["additionalProperties"] = false;
                            obj["required"] = JsonSerializer.SerializeToNode(properties.Select(p => p.Key));
                        }
                    }
                    return node;
                }
            });

        // Dynamic JSON types (e.g. JsonElement, JsonNode, object) export as a boolean schema (`true`)
        // rather than a JsonObject; normalize them to a generic object schema so dynamic calls succeed.
        if (schema is not JsonObject schemaObj)
        {
            return """{"type":"object"}""";
        }

        // The .NET exporter can reference an earlier property path; normalize those into standard named $defs.
        schemaObj["type"] = "object";
        var definitions = new JsonObject();
        var refs = FindReferences(schemaObj).ToList();
        foreach (var reference in refs)
        {
            var path = reference["$ref"]!.GetValue<string>();
            JsonNode? target = schemaObj;
            foreach (var segment in path[2..].Split('/'))
                target = target![segment]!;
            var name = $"type{definitions.Count}";
            definitions[name] = target!.DeepClone();
            reference["$ref"] = $"#/$defs/{name}";
        }
        if (definitions.Count > 0) schemaObj["$defs"] = definitions;
        return schemaObj.ToJsonString();
    }

    private static IReadOnlyDictionary<string, HashSet<JsonValueKind>> ExtractPropertyKinds(JsonElement root)
    {
        var map = new Dictionary<string, HashSet<JsonValueKind>>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("properties", out var props) || props.ValueKind != JsonValueKind.Object)
        {
            return map;
        }

        foreach (var prop in props.EnumerateObject())
        {
            var kinds = new HashSet<JsonValueKind>();
            if (prop.Value.TryGetProperty("type", out var typeProp))
            {
                AddJsonTypes(typeProp, kinds);
            }

            if (kinds.Count > 0)
            {
                map[prop.Name] = kinds;
            }
        }

        return map;
    }

    private static void AddJsonTypes(JsonElement typeProp, HashSet<JsonValueKind> kinds)
    {
        if (typeProp.ValueKind == JsonValueKind.String)
        {
            AddSingleType(typeProp.GetString(), kinds);
        }
        else if (typeProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in typeProp.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    AddSingleType(item.GetString(), kinds);
                }
            }
        }
    }

    private static void AddSingleType(string? jsonType, HashSet<JsonValueKind> kinds)
    {
        switch (jsonType)
        {
            case "string":
                kinds.Add(JsonValueKind.String);
                break;
            case "integer":
            case "number":
                kinds.Add(JsonValueKind.Number);
                break;
            case "boolean":
                kinds.Add(JsonValueKind.True);
                kinds.Add(JsonValueKind.False);
                break;
            case "array":
                kinds.Add(JsonValueKind.Array);
                break;
            case "object":
                kinds.Add(JsonValueKind.Object);
                break;
            case "null":
                kinds.Add(JsonValueKind.Null);
                break;
        }
    }

    private static IEnumerable<JsonObject> FindReferences(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("$ref")) yield return obj;
            foreach (var child in obj.Select(p => p.Value).OfType<JsonNode>())
                foreach (var reference in FindReferences(child)) yield return reference;
        }
        else if (node is JsonArray arr)
        {
            foreach (var child in arr.OfType<JsonNode>())
                foreach (var reference in FindReferences(child)) yield return reference;
        }
    }
}
