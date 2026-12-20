using System.ClientModel;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using CommunityToolkit.VectorData.AzureCosmosDB;
using CommunityToolkit.VectorData.InMemory;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.VectorData;
using OpenAI;

namespace LangLab.Ai.Infrastructure.Retrieval;

/// <summary>
/// Registers the embedding provider (<see cref="IEmbeddingGenerator{TInput, TEmbedding}"/>) and the
/// <see cref="VectorStore"/> storage backend independently, injecting the configured embedding
/// generator into the VectorStore options (Cosmos DB for production storage, InMemoryVectorStore for local/dev).
/// </summary>
internal static class KnowledgeVectorStoreRegistration
{
    private const string DefaultLocalApiKey = "ollama";

    internal static void AddKnowledgeVectorStore(this IServiceCollection services, IConfiguration configuration)
    {
        var aiOptions = new AiGatewayOptions();
        configuration.GetSection(AiGatewayOptions.SectionName).Bind(aiOptions);

        var storeOptions = new KnowledgeVectorStoreOptions();
        configuration.GetSection(KnowledgeVectorStoreOptions.SectionName).Bind(storeOptions);

        if (storeOptions.SyncInterval <= TimeSpan.Zero)
            throw new InvalidOperationException("Knowledge:SyncInterval must be positive.");

        var embeddingOptions = ResolveEffectiveEmbeddingOptions(aiOptions, storeOptions);

        services.AddSingleton(storeOptions);
        services.AddSingleton(embeddingOptions);

        var embeddingGeneratorRegistered = TryRegisterEmbeddingGenerator(services, embeddingOptions);
        if (!embeddingGeneratorRegistered)
        {
            return;
        }

        var storeProvider = ResolveVectorStoreProvider(storeOptions);
        if (string.Equals(storeProvider, "None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (string.Equals(storeProvider, "CosmosNoSql", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(storeOptions.CosmosEndpoint))
            {
                throw new InvalidOperationException("Knowledge:CosmosEndpoint is required when Knowledge:Provider is CosmosNoSql.");
            }

            services.AddSingleton(_ => new CosmosClient(
                storeOptions.CosmosEndpoint,
                new DefaultAzureCredential(),
                new CosmosClientOptions
                {
                    UseSystemTextJsonSerializerWithOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
                }));

            // Cosmos DB is strictly the data storage connector; pass the already-configured IEmbeddingGenerator.
            services.AddSingleton<VectorStore>(sp =>
            {
                var database = sp.GetRequiredService<CosmosClient>().GetDatabase(storeOptions.DatabaseName);
                var generator = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
                return new CosmosVectorStore(database, new CosmosVectorStoreOptions
                {
                    EmbeddingGenerator = generator
                });
            });
        }
        else
        {
            // SQL acknowledgements outlive every instance of the ephemeral store.
            storeOptions.RepairIndexDrift = true;
            // Local / dev VectorStore backed by official Microsoft.Extensions.VectorData InMemoryVectorStore.
            services.AddSingleton<VectorStore>(sp =>
            {
                var generator = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
                return new InMemoryVectorStore(new InMemoryVectorStoreOptions
                {
                    EmbeddingGenerator = generator
                });
            });
        }

        services.AddSingleton<IKnowledgeVectorIndex, VectorStoreKnowledgeIndex>();
    }

    private static EmbeddingOptions ResolveEffectiveEmbeddingOptions(
        AiGatewayOptions aiOptions,
        KnowledgeVectorStoreOptions storeOptions)
    {
        var configured = aiOptions.Embeddings;
        var provider = string.IsNullOrWhiteSpace(configured.Provider) ? "Auto" : configured.Provider.Trim();

        if (string.Equals(provider, "None", StringComparison.OrdinalIgnoreCase))
        {
            return new EmbeddingOptions { Provider = "None" };
        }

        // Auto-resolve embedding provider from explicit Ai:Embeddings or fallback to active AzureOpenAI / OpenAiCompatible config
        if (string.Equals(provider, "Auto", StringComparison.OrdinalIgnoreCase))
        {
            var hasAzureEmbedding = !string.IsNullOrWhiteSpace(configured.Endpoint ?? aiOptions.AzureOpenAi.Endpoint)
                && !string.IsNullOrWhiteSpace(configured.Model ?? storeOptions.EmbeddingDeployment);
            var hasLocalEmbedding = !string.IsNullOrWhiteSpace(configured.Endpoint ?? aiOptions.OpenAiCompatible.Endpoint)
                && !string.IsNullOrWhiteSpace(configured.Model ?? storeOptions.EmbeddingModel ?? aiOptions.OpenAiCompatible.EmbeddingModel);

            if (string.Equals(aiOptions.Provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase) && hasLocalEmbedding)
            {
                provider = "OpenAiCompatible";
            }
            else if (hasAzureEmbedding)
            {
                provider = "AzureOpenAI";
            }
            else if (hasLocalEmbedding)
            {
                provider = "OpenAiCompatible";
            }
            else
            {
                provider = "None";
            }
        }

        if (string.Equals(provider, "AzureOpenAI", StringComparison.OrdinalIgnoreCase))
        {
            var model = configured.Model ?? storeOptions.EmbeddingDeployment;
            var dimensions = storeOptions.EmbeddingDimensions ?? (configured.Dimensions > 0 ? configured.Dimensions : 1536);
            return new EmbeddingOptions
            {
                Provider = "AzureOpenAI",
                Endpoint = !string.IsNullOrWhiteSpace(configured.Endpoint) ? configured.Endpoint : aiOptions.AzureOpenAi.Endpoint,
                Model = model,
                ApiKey = !string.IsNullOrWhiteSpace(configured.ApiKey) ? configured.ApiKey : aiOptions.AzureOpenAi.ApiKey,
                Dimensions = dimensions
            };
        }

        if (string.Equals(provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase))
        {
            var model = configured.Model ?? storeOptions.EmbeddingModel ?? aiOptions.OpenAiCompatible.EmbeddingModel;
            var inferredDims = InferDefaultDimensions(model, configured.Dimensions);
            return new EmbeddingOptions
            {
                Provider = "OpenAiCompatible",
                Endpoint = !string.IsNullOrWhiteSpace(configured.Endpoint) ? configured.Endpoint : aiOptions.OpenAiCompatible.Endpoint,
                Model = model,
                ApiKey = !string.IsNullOrWhiteSpace(configured.ApiKey) ? configured.ApiKey : aiOptions.OpenAiCompatible.ApiKey,
                Dimensions = storeOptions.EmbeddingDimensions ?? inferredDims
            };
        }

        return new EmbeddingOptions { Provider = "None" };
    }

    private static bool TryRegisterEmbeddingGenerator(IServiceCollection services, EmbeddingOptions options)
    {
        if (string.Equals(options.Provider, "AzureOpenAI", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(options.Endpoint)
            && !string.IsNullOrWhiteSpace(options.Model))
        {
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ =>
            {
                var uri = new Uri(options.Endpoint);
                var azureClient = !string.IsNullOrWhiteSpace(options.ApiKey)
                    ? new AzureOpenAIClient(uri, new ApiKeyCredential(options.ApiKey))
                    : new AzureOpenAIClient(uri, new DefaultAzureCredential());
                return azureClient.GetEmbeddingClient(options.Model).AsIEmbeddingGenerator();
            });
            return true;
        }

        if (string.Equals(options.Provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(options.Endpoint)
            && !string.IsNullOrWhiteSpace(options.Model))
        {
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ =>
            {
                var apiKey = string.IsNullOrWhiteSpace(options.ApiKey) ? DefaultLocalApiKey : options.ApiKey;
                var openAiClient = new OpenAIClient(
                    new ApiKeyCredential(apiKey),
                    new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint) });
                return openAiClient.GetEmbeddingClient(options.Model).AsIEmbeddingGenerator();
            });
            return true;
        }

        return false;
    }

    private static string ResolveVectorStoreProvider(KnowledgeVectorStoreOptions storeOptions)
    {
        var provider = string.IsNullOrWhiteSpace(storeOptions.Provider) ? "Auto" : storeOptions.Provider.Trim();
        if (!string.Equals(provider, "Auto", StringComparison.OrdinalIgnoreCase))
        {
            return provider;
        }

        return !string.IsNullOrWhiteSpace(storeOptions.CosmosEndpoint) ? "CosmosNoSql" : "InMemory";
    }

    private static int InferDefaultDimensions(string? model, int configuredDimensions)
    {
        if (configuredDimensions > 0 && configuredDimensions != 1536)
        {
            return configuredDimensions;
        }

        if (!string.IsNullOrWhiteSpace(model) &&
            (model.Contains("nomic-embed", StringComparison.OrdinalIgnoreCase) ||
             model.Contains("bge-base", StringComparison.OrdinalIgnoreCase)))
        {
            return 768;
        }

        if (!string.IsNullOrWhiteSpace(model) &&
            model.Contains("all-minilm", StringComparison.OrdinalIgnoreCase))
        {
            return 384;
        }

        return configuredDimensions > 0 ? configuredDimensions : 1536;
    }
}
