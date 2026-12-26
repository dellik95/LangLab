using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiRuntimeCatalog(
    IOptions<AiGatewayOptions> optionsAccessor,
    HttpClient httpClient) : IAiRuntimeCatalog
{
    private static readonly IReadOnlyList<AdminAiModelOptionDto> CuratedModels =
    [
        new("AzureAI", "gpt-4.1-mini", "GPT-4.1 mini (Azure AI)", 0.00040m, 0.00160m, false, false, true),
        new("AzureAI", "gpt-4.1-nano", "GPT-4.1 nano (Azure AI)", 0.00010m, 0.00040m, false, false, true),
        new("AzureAI", "gpt-4.1", "GPT-4.1 (Azure AI)", 0.00200m, 0.00800m, false, false, false),
        new("AzureAI", "gpt-4o-mini", "GPT-4o mini (Azure AI)", 0.00015m, 0.00060m, false, false, false),
        new("AzureAI", "gpt-4o", "GPT-4o (Azure AI)", 0.00250m, 0.01000m, false, false, false),
        new("AzureAI", "o4-mini", "o4-mini Reasoning (Azure AI)", 0.00110m, 0.00440m, false, false, false),

        new("OpenAI", "gpt-4.1-mini", "GPT-4.1 mini (OpenAI)", 0.00040m, 0.00160m, false, false, true),
        new("OpenAI", "gpt-4.1-nano", "GPT-4.1 nano (OpenAI)", 0.00010m, 0.00040m, false, false, true),
        new("OpenAI", "gpt-4.1", "GPT-4.1 (OpenAI)", 0.00200m, 0.00800m, false, false, false),
        new("OpenAI", "gpt-4o-mini", "GPT-4o mini (OpenAI)", 0.00015m, 0.00060m, false, false, false),
        new("OpenAI", "gpt-4o", "GPT-4o (OpenAI)", 0.00250m, 0.01000m, false, false, false),
        new("OpenAI", "o4-mini", "o4-mini Reasoning (OpenAI)", 0.00110m, 0.00440m, false, false, false),

        new("Ollama", "langlab-chat", "LangLab Chat (Local Ollama)", 0m, 0m, false, false, true),
        new("Ollama", "qwen2.5:7b-instruct", "Qwen 2.5 7B Instruct (Ollama)", 0m, 0m, false, false, true),
        new("Ollama", "llama3.2:3b", "Llama 3.2 3B (Ollama)", 0m, 0m, false, false, false),
        new("Ollama", "gemma3:4b", "Gemma 3 4B (Ollama)", 0m, 0m, false, false, false),
        new("Ollama", "mistral:7b", "Mistral 7B (Ollama)", 0m, 0m, false, false, false),

        new("Mock", "Mock", "Deterministic Mock LLM (Offline)", 0m, 0m, true, false, true),
    ];

    public async Task<AdminAiRuntimeDto> GetRuntimeAsync(CancellationToken cancellationToken = default)
    {
        var options = optionsAccessor.Value;
        var activeProvider = string.IsNullOrWhiteSpace(options.Provider)
            ? AiGatewayOptions.MockProvider
            : options.Provider.Trim();
        var embeddingProvider = string.IsNullOrWhiteSpace(options.EmbeddingProvider)
            ? AiGatewayOptions.Disabled
            : options.EmbeddingProvider.Trim();

        var ollamaActive = string.Equals(activeProvider, nameof(options.Ollama), StringComparison.OrdinalIgnoreCase)
            || string.Equals(embeddingProvider, nameof(options.Ollama), StringComparison.OrdinalIgnoreCase);

        bool? ollamaReachable = null;
        IReadOnlyList<string> discoveredOllamaModels = [];
        if (ollamaActive && TryBuildOllamaTagsUri(options.Ollama.Endpoint, out var tagsUri))
        {
            (ollamaReachable, discoveredOllamaModels) = await ProbeOllamaAsync(tagsUri, cancellationToken);
        }

        var providers = new List<AdminAiProviderStatusDto>
        {
            new(
                Name: nameof(options.Ollama),
                IsActive: string.Equals(activeProvider, nameof(options.Ollama), StringComparison.OrdinalIgnoreCase),
                IsConfigured: !string.IsNullOrWhiteSpace(options.Ollama.Endpoint) && !string.IsNullOrWhiteSpace(options.Ollama.Model),
                IsLocal: true,
                DefaultModel: options.Ollama.Model.Trim(),
                Region: options.Ollama.Region ?? "local",
                EndpointConfigured: !string.IsNullOrWhiteSpace(options.Ollama.Endpoint),
                Reachable: ollamaReachable),
            new(
                Name: nameof(options.AzureAI),
                IsActive: string.Equals(activeProvider, nameof(options.AzureAI), StringComparison.OrdinalIgnoreCase),
                IsConfigured: !string.IsNullOrWhiteSpace(options.AzureAI.Endpoint) && !string.IsNullOrWhiteSpace(options.AzureAI.Model),
                IsLocal: false,
                DefaultModel: options.AzureAI.Model.Trim(),
                Region: string.IsNullOrWhiteSpace(options.AzureAI.Region) ? options.Region : options.AzureAI.Region,
                EndpointConfigured: !string.IsNullOrWhiteSpace(options.AzureAI.Endpoint),
                Reachable: null),
            new(
                Name: nameof(options.OpenAI),
                IsActive: string.Equals(activeProvider, nameof(options.OpenAI), StringComparison.OrdinalIgnoreCase),
                IsConfigured: !string.IsNullOrWhiteSpace(options.OpenAI.Endpoint)
                    && !string.IsNullOrWhiteSpace(options.OpenAI.ApiKey)
                    && !string.IsNullOrWhiteSpace(options.OpenAI.Model),
                IsLocal: false,
                DefaultModel: options.OpenAI.Model.Trim(),
                Region: options.OpenAI.Region,
                EndpointConfigured: !string.IsNullOrWhiteSpace(options.OpenAI.Endpoint),
                Reachable: null),
            new(
                Name: AiGatewayOptions.MockProvider,
                IsActive: string.Equals(activeProvider, AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase),
                IsConfigured: true,
                IsLocal: true,
                DefaultModel: AiGatewayOptions.MockProvider,
                Region: "local",
                EndpointConfigured: true,
                Reachable: true)
        };

        var models = new Dictionary<string, AdminAiModelOptionDto>(StringComparer.OrdinalIgnoreCase);
        static string Key(string provider, string model) => $"{provider.Trim()}::{model.Trim()}";

        foreach (var curated in CuratedModels)
        {
            models[Key(curated.Provider, curated.Model)] = curated;
        }

        foreach (var localName in discoveredOllamaModels)
        {
            var key = Key(nameof(options.Ollama), localName);
            if (models.TryGetValue(key, out var existing))
            {
                models[key] = existing with { IsInstalledLocally = true };
            }
            else
            {
                models[key] = new AdminAiModelOptionDto(
                    Provider: nameof(options.Ollama),
                    Model: localName,
                    Label: $"{localName} (Installed Ollama)",
                    InputPricePer1kTokensUsd: 0m,
                    OutputPricePer1kTokensUsd: 0m,
                    IsInstalledLocally: true,
                    IsConfiguredDefault: false,
                    IsRecommended: false);
            }
        }

        MarkConfiguredDefault(models, nameof(options.Ollama), options.Ollama.Model, isLocal: true);
        MarkConfiguredDefault(models, nameof(options.AzureAI), options.AzureAI.Model, isLocal: false);
        MarkConfiguredDefault(models, nameof(options.OpenAI), options.OpenAI.Model, isLocal: false);
        if (string.Equals(activeProvider, AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase))
        {
            MarkConfiguredDefault(models, AiGatewayOptions.MockProvider, AiGatewayOptions.MockProvider, isLocal: true);
        }

        var gateway = (IAiGatewayOptions)options;
        var embeddingModel = options.Embeddings?.EmbeddingModel?.Trim() ?? string.Empty;

        return new AdminAiRuntimeDto(
            ActiveProvider: activeProvider,
            DefaultModel: options.DefaultModel,
            Region: gateway.Region,
            EnforceEuResidency: options.EnforceEuResidency,
            AllowRequestModelOverride: options.AllowRequestModelOverride,
            IsLocalInference: options.IsLocalInference,
            TimeoutSeconds: options.Timeout,
            DefaultMonthlySpendCapUsd: options.DefaultMonthlySpendCapUsd,
            EmbeddingProvider: embeddingProvider,
            EmbeddingModel: embeddingModel,
            Providers: providers,
            Models: models.Values.ToArray());
    }

    private static void MarkConfiguredDefault(
        Dictionary<string, AdminAiModelOptionDto> models,
        string provider,
        string? configuredModel,
        bool isLocal)
    {
        if (string.IsNullOrWhiteSpace(configuredModel))
        {
            return;
        }

        var model = configuredModel.Trim();
        var key = $"{provider}::{model}";
        if (models.TryGetValue(key, out var existing))
        {
            models[key] = existing with { IsConfiguredDefault = true };
        }
        else
        {
            models[key] = new AdminAiModelOptionDto(
                Provider: provider,
                Model: model,
                Label: $"{model} ({provider})",
                InputPricePer1kTokensUsd: isLocal ? 0m : 0.00040m,
                OutputPricePer1kTokensUsd: isLocal ? 0m : 0.00160m,
                IsInstalledLocally: isLocal,
                IsConfiguredDefault: true,
                IsRecommended: true);
        }
    }

    internal static bool TryBuildOllamaTagsUri(string? endpoint, out Uri tagsUri)
    {
        tagsUri = default!;
        if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var baseUri))
        {
            return false;
        }

        if (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var builder = new UriBuilder(baseUri);
        var path = builder.Path.TrimEnd('/');
        if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^3];
        }

        builder.Path = $"{path}/api/tags";
        builder.Query = string.Empty;
        tagsUri = builder.Uri;
        return true;
    }

    private async Task<(bool Reachable, IReadOnlyList<string> Models)> ProbeOllamaAsync(
        Uri tagsUri,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(2));

            using var response = await httpClient.GetAsync(tagsUri, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (false, []);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);
            if (!doc.RootElement.TryGetProperty("models", out var modelsProp) || modelsProp.ValueKind != JsonValueKind.Array)
            {
                return (true, []);
            }

            var names = new List<string>();
            foreach (var item in modelsProp.EnumerateArray())
            {
                if (item.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
                {
                    var name = nameProp.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        names.Add(name);
                    }
                }
            }

            return (true, names);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, []);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return (false, []);
        }
    }
}
