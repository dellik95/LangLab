using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace LangLab.Ai.Infrastructure.AgentFramework;

internal static class AzureStructuredOutputSchema<T>
{
    public static readonly BinaryData Json = BinaryData.FromString(Build());

    private static string Build()
    {
        // Azure structured outputs require all properties to be required and objects to be closed.
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(JsonSerializerOptions.Web, typeof(T),
            new JsonSchemaExporterOptions
            {
                TreatNullObliviousAsNonNullable = true,
                TransformSchemaNode = (_, node) =>
                {
                    if (node is JsonObject obj && obj["properties"] is JsonObject properties)
                    {
                        obj["additionalProperties"] = false;
                        obj["required"] = JsonSerializer.SerializeToNode(properties.Select(p => p.Key));
                    }
                    return node;
                }
            });
        // The .NET exporter can reference an earlier property. Azure accepts references to named definitions.
        schema["type"] = "object";
        var definitions = new JsonObject();
        var refs = FindReferences(schema).ToList();
        foreach (var reference in refs)
        {
            var path = reference["$ref"]!.GetValue<string>();
            var target = schema;
            foreach (var segment in path[2..].Split('/'))
                target = target![segment]!;
            var name = $"type{definitions.Count}";
            definitions[name] = target!.DeepClone();
            reference["$ref"] = $"#/$defs/{name}";
        }
        if (definitions.Count > 0) schema["$defs"] = definitions;
        return schema.ToJsonString();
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
