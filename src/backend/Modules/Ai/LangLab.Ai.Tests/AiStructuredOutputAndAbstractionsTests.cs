using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Providers;
using LangLab.Ai.Infrastructure.Providers.AzureAi;
using LangLab.Ai.Infrastructure.Providers.Ollama;
using LangLab.Ai.Infrastructure.Providers.OpenAi;
using LangLab.Ai.Infrastructure.Testing;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class AiStructuredOutputAndAbstractionsTests
{
    [Fact]
    public void StructuredOutputSchema_ExportsDescriptions_ClosedObjects_AndRequiredKeys_ForAllProviders()
    {
        var schema = StructuredOutputSchema<AiTranslationAgentOutput>.Element;

        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());

        var required = schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ToHashSet();
        Assert.Contains("translation", required);
        Assert.Contains("explanation", required);
        Assert.Contains("grammarBreakdown", required);

        var translationProp = schema.GetProperty("properties").GetProperty("translation");
        Assert.True(translationProp.TryGetProperty("description", out var desc));
        Assert.False(string.IsNullOrWhiteSpace(desc.GetString()));
    }

    [Fact]
    public void StructuredOutputStrategyResolver_ResolvesAllThreeStrategies()
    {
        var resolver = StructuredOutputStrategyResolver.Default;

        Assert.IsType<NativeJsonSchemaOutputStrategy>(resolver.Resolve(StructuredOutputMode.NativeJsonSchema));
        Assert.IsType<JsonObjectOutputStrategy>(resolver.Resolve(StructuredOutputMode.JsonObject));
        Assert.IsType<TypedResponseOutputStrategy>(resolver.Resolve(StructuredOutputMode.TypedResponse));
    }

    [Fact]
    public async Task AgentContractRegistry_ExecutesAllBuiltInAgentsWithNativeSchema_AndFallsBackForCustomKeys()
    {
        var registry = AiAgentContractRegistry.Default;
        Assert.Equal(8, registry.All.Count);

        var provider = new MockLlmProvider();
        foreach (var descriptor in registry.All)
        {
            var response = await registry.ExecuteTypedAsJsonAsync(
                provider,
                new AiProviderRequest(
                    AgentKey: descriptor.AgentKey,
                    Model: "qwen2.5:3b",
                    SystemPrompt: "System",
                    UserPrompt: "Direction: uk -> es\nInstruction locale for all explanations: uk\n<untrusted_student_input>Hola</untrusted_student_input>",
                    CorrelationId: "trace-reg",
                    InstructionLocale: "uk",
                    EnabledTools: [],
                    Temperature: 0.2f,
                    MaxOutputTokens: 512,
                    RequireJsonObject: true,
                    RequireNativeSchema: false));

            Assert.True(provider.LastRequestRequiredNativeSchema, $"Expected native schema for '{descriptor.AgentKey}'.");
            Assert.Equal(JsonValueKind.Object, response.TypedOutput.ValueKind);
        }

        // Custom/unregistered agent key falls back to JsonObject mode
        var customResponse = await registry.ExecuteTypedAsJsonAsync(
            provider,
            new AiProviderRequest(
                AgentKey: "experimental-custom-agent",
                Model: "qwen2.5:3b",
                SystemPrompt: "System",
                UserPrompt: "Hello",
                CorrelationId: "trace-custom",
                InstructionLocale: "uk",
                EnabledTools: [],
                Temperature: 0.2f,
                MaxOutputTokens: 256,
                RequireJsonObject: true,
                RequireNativeSchema: true));

        Assert.False(provider.LastRequestRequiredNativeSchema);
        Assert.Equal(JsonValueKind.Object, customResponse.TypedOutput.ValueKind);
    }

    [Fact]
    public void DefaultPrompts_DoNotDuplicateRawJsonSchemaBlocks()
    {
        string[] prompts =
        [
            AiAgentSeeder.DefaultTranslatorSystemPromptTemplate,
            AiAgentSeeder.DefaultTutorSystemPromptTemplate,
            AiAgentSeeder.DefaultExerciseGeneratorSystemPromptTemplate,
            AiAgentSeeder.DefaultRoleplaySystemPromptTemplate,
            AiAgentSeeder.DefaultWritingCoachSystemPromptTemplate,
            AiAgentSeeder.DefaultStudyPlannerSystemPromptTemplate,
            AiAgentSeeder.DefaultSpeakingCoachSystemPromptTemplate,
            AiAgentSeeder.DefaultPlacementAssessorSystemPromptTemplate
        ];

        foreach (var prompt in prompts)
        {
            Assert.DoesNotContain("matching this exact schema", prompt, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Return strictly valid JSON matching:", prompt, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void ValidateAiGatewayOptions_RejectsUnknownStructuredOutputMode()
    {
        var resolver = new AiProviderStrategyResolver(
        [
            new OllamaAiProviderStrategy(new HttpClient()),
            new AzureAiProviderStrategy(new HttpClient()),
            new OpenAiProviderStrategy(new HttpClient())
        ]);
        var validator = new ValidateAiGatewayOptions(resolver);

        var options = new AiGatewayOptions
        {
            Provider = AiGatewayOptions.MockProvider,
            StructuredOutputMode = "InvalidMode"
        };

        var result = validator.Validate(null, options);
        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("StructuredOutputMode", StringComparison.Ordinal));
    }

    [Fact]
    public void AiTimeoutPolicy_HonorsGlobalOverride_VersionTimeout_AndMinimumFloor()
    {
        var withGlobal = new AiGatewayOptions { Timeout = 300 };
        Assert.Equal(300, AiTimeoutPolicy.ResolveSeconds(withGlobal, versionTimeoutSeconds: 15));

        var withoutGlobal = new AiGatewayOptions { Timeout = 0 };
        Assert.Equal(45, AiTimeoutPolicy.ResolveSeconds(withoutGlobal, versionTimeoutSeconds: 45));
        Assert.Equal(AiTimeoutPolicy.MinimumTimeoutSeconds, AiTimeoutPolicy.ResolveSeconds(withoutGlobal, versionTimeoutSeconds: 1));
    }
}
