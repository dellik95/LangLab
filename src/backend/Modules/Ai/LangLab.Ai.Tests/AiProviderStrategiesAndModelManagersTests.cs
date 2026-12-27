using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Providers;
using LangLab.Ai.Infrastructure.Providers.AzureAi;
using LangLab.Ai.Infrastructure.Providers.Ollama;
using LangLab.Ai.Infrastructure.Providers.OpenAi;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class AiProviderStrategiesAndModelManagersTests
{
    [Fact]
    public async Task OllamaModelManager_PullsModel_AndActivatesWhenRequested()
    {
        var options = new AiGatewayOptions
        {
            Provider = AiProviderNames.Ollama,
            Ollama = new AiProviderOptions
            {
                Endpoint = "http://localhost:11434/v1",
                Model = "qwen2.5:3b"
            }
        };

        var recorder = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"status":"success"}""", Encoding.UTF8, "application/json")
        });
        var availability = new SpyAvailabilityChecker();
        using var http = new HttpClient(recorder);
        var manager = new OllamaModelManager(
            Microsoft.Extensions.Options.Options.Create(options),
            availability,
            http);

        var outcome = await manager.PullModelAsync(new PullOllamaModelRequest("llama3.2:3b", SetAsDefault: true));

        var result = Assert.IsType<AdminAiModelActionResultDto>(outcome.Value);
        Assert.Equal(AiProviderNames.Ollama, result.Provider);
        Assert.Equal("llama3.2:3b", result.Model);
        Assert.True(result.Activated);
        Assert.Equal("llama3.2:3b", options.DefaultModel);
        Assert.Equal(1, availability.Invalidations);
        Assert.Single(recorder.Requests);
        Assert.Equal(HttpMethod.Post, recorder.Requests[0].Method);
        Assert.Equal("http://localhost:11434/api/pull", recorder.Requests[0].Uri.ToString());
        Assert.Contains("\"name\":\"llama3.2:3b\"", recorder.Requests[0].Body);
        Assert.Contains("\"stream\":false", recorder.Requests[0].Body);
    }

    [Fact]
    public async Task OllamaModelManager_BlocksDeletingActiveDefault_AndDeletesNonActive()
    {
        var options = new AiGatewayOptions
        {
            Provider = AiProviderNames.Ollama,
            Ollama = new AiProviderOptions
            {
                Endpoint = "http://localhost:11434/v1",
                Model = "qwen2.5:3b"
            }
        };

        var recorder = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var availability = new SpyAvailabilityChecker();
        using var http = new HttpClient(recorder);
        var manager = new OllamaModelManager(
            Microsoft.Extensions.Options.Options.Create(options),
            availability,
            http);

        var conflictOutcome = await manager.DeleteModelAsync("qwen2.5:3b");
        var failure = Assert.IsType<DomainFailure>(conflictOutcome.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(AiErrorCodes.ModelInUse, conflict.Code);
        Assert.Empty(recorder.Requests);

        var deleteOutcome = await manager.DeleteModelAsync("gemma2:2b");
        var deleted = Assert.IsType<AdminAiModelActionResultDto>(deleteOutcome.Value);
        Assert.Equal("deleted", deleted.Status);
        Assert.Equal(1, availability.Invalidations);
        Assert.Single(recorder.Requests);
        Assert.Equal(HttpMethod.Delete, recorder.Requests[0].Method);
        Assert.Equal("http://localhost:11434/api/delete", recorder.Requests[0].Uri.ToString());
        Assert.Contains("\"name\":\"gemma2:2b\"", recorder.Requests[0].Body);
    }

    [Fact]
    public async Task AzureAiModelManager_RequiresManagementConfig_AndCreatesArmDeployment()
    {
        var unconfiguredOptions = new AiGatewayOptions
        {
            Provider = AiProviderNames.AzureAI,
            AzureAI = new AiProviderOptions
            {
                Endpoint = "https://langlab.openai.azure.com/",
                Model = "gpt-4o-mini"
            }
        };

        using var unusedHttp = new HttpClient(new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        var unconfiguredManager = new AzureAiModelManager(
            Microsoft.Extensions.Options.Options.Create(unconfiguredOptions),
            new SpyAvailabilityChecker(),
            unusedHttp,
            new StubTokenCredential("fake-arm-token"));

        var missingConfigOutcome = await unconfiguredManager.CreateDeploymentAsync(
            new CreateAzureDeploymentRequest("gpt-41-prod", "gpt-4.1-mini"));
        var missingFailure = Assert.IsType<DomainFailure>(missingConfigOutcome.Value);
        var validation = Assert.IsType<ValidationFailure>(missingFailure.Value);
        Assert.Equal(AiErrorCodes.ProviderNotConfigured, validation.Code);

        var configuredOptions = new AiGatewayOptions
        {
            Provider = AiProviderNames.AzureAI,
            AzureAI = new AiProviderOptions
            {
                Endpoint = "https://langlab.openai.azure.com/",
                Model = "gpt-4o-mini",
                SubscriptionId = "sub-123",
                ResourceGroup = "rg-langlab",
                AccountName = "langlab-ai"
            }
        };
        var recorder = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent("""{"name":"gpt-41-prod"}""", Encoding.UTF8, "application/json")
        });
        var availability = new SpyAvailabilityChecker();
        using var armHttp = new HttpClient(recorder);
        var manager = new AzureAiModelManager(
            Microsoft.Extensions.Options.Options.Create(configuredOptions),
            availability,
            armHttp,
            new StubTokenCredential("fake-arm-token"));

        var createdOutcome = await manager.CreateDeploymentAsync(
            new CreateAzureDeploymentRequest(
                DeploymentName: "gpt-41-prod",
                ModelName: "gpt-4.1-mini",
                ModelVersion: "2025-04-14",
                SkuName: "GlobalStandard",
                SkuCapacity: 25,
                SetAsDefault: true));

        var created = Assert.IsType<AdminAiModelActionResultDto>(createdOutcome.Value);
        Assert.Equal(AiProviderNames.AzureAI, created.Provider);
        Assert.Equal("gpt-41-prod", created.Model);
        Assert.True(created.Activated);
        Assert.Equal("gpt-41-prod", configuredOptions.DefaultModel);
        Assert.Equal(1, availability.Invalidations);
        Assert.Single(recorder.Requests);
        Assert.Equal(HttpMethod.Put, recorder.Requests[0].Method);
        Assert.Equal(
            "https://management.azure.com/subscriptions/sub-123/resourceGroups/rg-langlab/providers/Microsoft.CognitiveServices/accounts/langlab-ai/deployments/gpt-41-prod?api-version=2024-10-01",
            recorder.Requests[0].Uri.ToString());
        Assert.Equal("Bearer fake-arm-token", recorder.Requests[0].Authorization);

        using var bodyDoc = JsonDocument.Parse(recorder.Requests[0].Body);
        Assert.Equal("GlobalStandard", bodyDoc.RootElement.GetProperty("sku").GetProperty("name").GetString());
        Assert.Equal(25, bodyDoc.RootElement.GetProperty("sku").GetProperty("capacity").GetInt32());
        var modelObj = bodyDoc.RootElement.GetProperty("properties").GetProperty("model");
        Assert.Equal("OpenAI", modelObj.GetProperty("format").GetString());
        Assert.Equal("gpt-4.1-mini", modelObj.GetProperty("name").GetString());
        Assert.Equal("2025-04-14", modelObj.GetProperty("version").GetString());
    }

    [Fact]
    public async Task AzureAiProviderStrategy_DiscoversArmDeployments_AndCoordinatorActivatesLiveModel()
    {
        var options = new AiGatewayOptions
        {
            Provider = AiProviderNames.AzureAI,
            AzureAI = new AiProviderOptions
            {
                Endpoint = "https://langlab.openai.azure.com/",
                Model = "gpt-4o-mini",
                SubscriptionId = "sub-123",
                ResourceGroup = "rg-langlab",
                AccountName = "langlab-ai"
            }
        };

        var azureHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {
                  "value": [
                    {
                      "name": "gpt-4o-mini",
                      "sku": { "name": "GlobalStandard", "capacity": 10 },
                      "properties": { "provisioningState": "Succeeded", "model": { "name": "gpt-4o-mini", "version": "2024-07-18" } }
                    },
                    {
                      "name": "gpt-41-prod",
                      "sku": { "name": "GlobalStandard", "capacity": 30 },
                      "properties": { "provisioningState": "Succeeded", "model": { "name": "gpt-4.1-mini", "version": "2025-04-14" } }
                    }
                  ]
                }
                """, Encoding.UTF8, "application/json")
        });

        using var ollamaHttp = new HttpClient(new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var azureHttp = new HttpClient(azureHandler);
        using var openAiHttp = new HttpClient(new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        var resolver = new AiProviderStrategyResolver([
            new OllamaAiProviderStrategy(ollamaHttp),
            new AzureAiProviderStrategy(azureHttp, new StubTokenCredential("arm-read-token")),
            new OpenAiProviderStrategy(openAiHttp)
        ]);
        var optsAccessor = Microsoft.Extensions.Options.Options.Create(options);
        var catalog = new AiRuntimeCatalog(optsAccessor, resolver);
        var availability = new SpyAvailabilityChecker();
        var coordinator = new AiModelManager(
            optsAccessor,
            resolver,
            new OllamaModelManager(optsAccessor, availability, ollamaHttp),
            new AzureAiModelManager(optsAccessor, availability, azureHttp, new StubTokenCredential("arm-write-token")),
            catalog,
            availability);

        var notFoundOutcome = await coordinator.SetDefaultModelAsync(
            new SetDefaultAiModelRequest(AiProviderNames.AzureAI, "nonexistent-dep"));
        Assert.IsType<NotFoundFailure>(Assert.IsType<DomainFailure>(notFoundOutcome.Value).Value);

        var unconfiguredProviderOutcome = await coordinator.SetDefaultModelAsync(
            new SetDefaultAiModelRequest(AiProviderNames.Ollama, "qwen2.5:3b"));
        Assert.Equal(
            AiErrorCodes.ProviderNotConfigured,
            Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(unconfiguredProviderOutcome.Value).Value).Code);

        var activateOutcome = await coordinator.SetDefaultModelAsync(
            new SetDefaultAiModelRequest(AiProviderNames.AzureAI, "gpt-41-prod"));
        var updatedRuntime = Assert.IsType<AdminAiRuntimeDto>(activateOutcome.Value);
        Assert.Equal("gpt-41-prod", updatedRuntime.DefaultModel);
        Assert.Contains(updatedRuntime.Models, m =>
            m.Provider == AiProviderNames.AzureAI
            && m.Model == "gpt-41-prod"
            && m.IsConfiguredDefault
            && m.ModelKind == AiModelKinds.Chat
            && m.SizeLabel == "30K TPM"
            && m.Details == "v2025-04-14 · GlobalStandard · Succeeded");
        Assert.Equal(1, availability.Invalidations);
    }

    [Fact]
    public async Task AzureDataPlaneDiscovery_AndCrossProviderActivation_WorkWithoutArmConfig()
    {
        var options = new AiGatewayOptions
        {
            Provider = AiProviderNames.Ollama,
            EmbeddingProvider = AiProviderNames.Ollama,
            Ollama = new AiProviderOptions
            {
                Endpoint = "http://localhost:11434/v1",
                Model = "qwen2.5:3b",
                EmbeddingModel = "nomic-embed-text"
            },
            AzureAI = new AiProviderOptions
            {
                Endpoint = "https://langlab.openai.azure.com",
                ApiKey = "azure-data-plane-key",
                Model = "gpt-4o-mini"
            }
        };

        var ollamaHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {
                  "models": [
                    { "name": "qwen2.5:3b", "size": 1900000000, "details": { "family": "qwen2", "parameter_size": "3.1B" } },
                    { "name": "nomic-embed-text:latest", "size": 274000000, "details": { "family": "nomic-bert" } }
                  ]
                }
                """, Encoding.UTF8, "application/json")
        });
        var azureHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {
                  "data": [
                    { "id": "gpt-41-eu", "model": "gpt-4.1-mini", "status": "succeeded" },
                    { "id": "embed-3-small", "model": "text-embedding-3-small", "status": "succeeded" }
                  ]
                }
                """, Encoding.UTF8, "application/json")
        });

        using var ollamaHttp = new HttpClient(ollamaHandler);
        using var azureHttp = new HttpClient(azureHandler);
        using var openAiHttp = new HttpClient(new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        var resolver = new AiProviderStrategyResolver([
            new OllamaAiProviderStrategy(ollamaHttp),
            new AzureAiProviderStrategy(azureHttp),
            new OpenAiProviderStrategy(openAiHttp)
        ]);
        var optsAccessor = Microsoft.Extensions.Options.Options.Create(options);
        var catalog = new AiRuntimeCatalog(optsAccessor, resolver);
        var availability = new SpyAvailabilityChecker();
        var ollamaManager = new OllamaModelManager(optsAccessor, availability, ollamaHttp);
        var coordinator = new AiModelManager(
            optsAccessor,
            resolver,
            ollamaManager,
            new AzureAiModelManager(optsAccessor, availability, azureHttp),
            catalog,
            availability);

        var runtime = await catalog.GetRuntimeAsync();
        Assert.Contains(runtime.Models, m =>
            m.Provider == AiProviderNames.Ollama
            && m.Model == "nomic-embed-text:latest"
            && m.ModelKind == AiModelKinds.Embedding
            && m.IsConfiguredEmbedding
            && !m.CanActivate
            && !m.CanDelete);
        Assert.Contains(runtime.Models, m =>
            m.Provider == AiProviderNames.AzureAI
            && m.Model == "gpt-41-eu"
            && m.ModelKind == AiModelKinds.Chat
            && m.CanActivate);

        // Cannot delete active embedding model
        var deleteEmbed = await ollamaManager.DeleteModelAsync("nomic-embed-text:latest");
        Assert.Equal(
            AiErrorCodes.ModelInUse,
            Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(deleteEmbed.Value).Value).Code);

        // Cannot activate embedding model as chat
        var activateEmbed = await coordinator.SetDefaultModelAsync(
            new SetDefaultAiModelRequest(AiProviderNames.AzureAI, "embed-3-small"));
        Assert.Equal(
            AiErrorCodes.ModelValidationFailed,
            Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(activateEmbed.Value).Value).Code);

        // Live cross-provider switch from Ollama -> AzureAI deployment
        var switchedOutcome = await coordinator.SetDefaultModelAsync(
            new SetDefaultAiModelRequest(AiProviderNames.AzureAI, "gpt-41-eu"));
        var switched = Assert.IsType<AdminAiRuntimeDto>(switchedOutcome.Value);
        Assert.Equal(AiProviderNames.AzureAI, switched.ActiveProvider);
        Assert.Equal("gpt-41-eu", switched.DefaultModel);
    }

    private sealed class SpyAvailabilityChecker : IAiAvailabilityChecker
    {
        public int Invalidations { get; private set; }
        public Task<bool> IsProviderAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public void InvalidateCache() => Invalidations++;
    }

    private sealed class StubTokenCredential(string token) : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new(token, DateTimeOffset.UtcNow.AddHours(1));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new AccessToken(token, DateTimeOffset.UtcNow.AddHours(1)));
    }

    private sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string Body);

    private sealed class RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri!,
                request.Headers.Authorization?.ToString(),
                body));
            return responder(request);
        }
    }
}
