using System.ClientModel.Primitives;
using System.Text.Json;
using LangLab.Ai.Infrastructure.Options;

namespace LangLab.Ai.Infrastructure.Providers;

internal static class AiProviderTransport
{
    internal const string AzureManagementScope = "https://management.azure.com/.default";
    internal const int DiscoveryProbeTimeoutSeconds = 3;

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
