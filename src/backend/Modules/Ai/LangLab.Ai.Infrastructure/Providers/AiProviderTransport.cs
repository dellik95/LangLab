using System.ClientModel.Primitives;
using System.Text.Json;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;

namespace LangLab.Ai.Infrastructure.Providers;

internal static class AiProviderTransport
{
    internal const string AzureManagementScope = "https://management.azure.com/.default";
    internal const string AzureCognitiveServicesScope = "https://cognitiveservices.azure.com/.default";
    internal const int DiscoveryProbeTimeoutSeconds = 3;

    private static readonly string[] EmbeddingNameTokens =
        ["embed", "bge-", "e5-", "minilm", "gte-", "text-similarity", "text-search"];

    private static readonly string[] EmbeddingFamilyTokens =
        ["bert", "embed"];

    internal static void ConfigureClientPipeline(
        ClientPipelineOptions client,
        AiGatewayOptions options,
        bool chat)
    {
        if (options.Timeout > 0)
        {
            client.NetworkTimeout = TimeSpan.FromSeconds(options.Timeout);
        }

        // The chat policy checks tool side effects before retrying. Do not retry below that guard.
        client.RetryPolicy = new ClientRetryPolicy(chat ? 0 : options.Retry.MaxRetries);
    }

    internal static string ClassifyModelKind(string modelName, IEnumerable<string>? families = null)
    {
        if (!string.IsNullOrWhiteSpace(modelName))
        {
            foreach (var token in EmbeddingNameTokens)
            {
                if (modelName.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    return AiModelKinds.Embedding;
                }
            }
        }

        if (families is not null)
        {
            foreach (var family in families)
            {
                if (string.IsNullOrWhiteSpace(family)) continue;
                foreach (var token in EmbeddingFamilyTokens)
                {
                    if (family.Contains(token, StringComparison.OrdinalIgnoreCase))
                    {
                        return AiModelKinds.Embedding;
                    }
                }
            }
        }

        return AiModelKinds.Chat;
    }

    internal static bool IsModelTagMatch(string? configuredModel, string? discoveredModel)
    {
        if (string.IsNullOrWhiteSpace(configuredModel) || string.IsNullOrWhiteSpace(discoveredModel))
        {
            return false;
        }

        var a = configuredModel.Trim();
        var b = discoveredModel.Trim();
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals($"{a}:latest", b, StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, $"{b}:latest", StringComparison.OrdinalIgnoreCase);
    }

    internal static string? TryExtractErrorMessage(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(payload);
            if (!doc.RootElement.TryGetProperty("error", out var errorProp))
            {
                return null;
            }

            if (errorProp.ValueKind == JsonValueKind.String)
            {
                return errorProp.GetString()?.Trim();
            }

            if (errorProp.ValueKind == JsonValueKind.Object
                && errorProp.TryGetProperty("message", out var msgProp)
                && msgProp.ValueKind == JsonValueKind.String)
            {
                return msgProp.GetString()?.Trim();
            }
        }
        catch (JsonException)
        {
            // Ignore non-JSON error payloads
        }

        return null;
    }
}
