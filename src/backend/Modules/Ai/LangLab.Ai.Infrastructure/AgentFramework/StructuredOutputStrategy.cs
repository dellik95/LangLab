using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

public sealed record StructuredOutputExecutionResult<TOutput>(
    TOutput Parsed,
    string RawContent,
    UsageDetails? Usage)
    where TOutput : notnull;

public interface IStructuredOutputStrategy
{
    StructuredOutputMode Mode { get; }

    ChatResponseFormat? BuildResponseFormat<TOutput>() where TOutput : notnull;

    Task<StructuredOutputExecutionResult<TOutput>> ExecuteAsync<TOutput>(
        AIAgent agent,
        string userPrompt,
        ChatClientAgentRunOptions runOptions,
        Action<ChatFinishReason?> ensureFinishReasonValid,
        CancellationToken cancellationToken)
        where TOutput : notnull;
}

public interface IStructuredOutputStrategyResolver
{
    IStructuredOutputStrategy Resolve(StructuredOutputMode mode);
}

public sealed class StructuredOutputStrategyResolver(IEnumerable<IStructuredOutputStrategy> strategies)
    : IStructuredOutputStrategyResolver
{
    private readonly Dictionary<StructuredOutputMode, IStructuredOutputStrategy> _byMode =
        strategies.ToDictionary(s => s.Mode);

    public static StructuredOutputStrategyResolver Default { get; } = new(
    [
        new NativeJsonSchemaOutputStrategy(),
        new JsonObjectOutputStrategy(),
        new TypedResponseOutputStrategy()
    ]);

    public IStructuredOutputStrategy Resolve(StructuredOutputMode mode) =>
        _byMode.TryGetValue(mode, out var strategy)
            ? strategy
            : throw new InvalidOperationException($"No structured output strategy registered for mode '{mode}'.");
}

/// <summary>
/// Enforces a strict, provider-agnostic JSON Schema (Azure OpenAI, OpenAI, Ollama GBNF) generated from the C# DTO,
/// including <see cref="System.ComponentModel.DescriptionAttribute"/> field guidance — removing any need to duplicate
/// JSON schemas in system prompts.
/// </summary>
public sealed class NativeJsonSchemaOutputStrategy : IStructuredOutputStrategy
{
    public StructuredOutputMode Mode => StructuredOutputMode.NativeJsonSchema;

    public ChatResponseFormat? BuildResponseFormat<TOutput>() where TOutput : notnull =>
        ChatResponseFormat.ForJsonSchema(
            StructuredOutputSchema<TOutput>.Element,
            schemaName: typeof(TOutput).Name);

    public async Task<StructuredOutputExecutionResult<TOutput>> ExecuteAsync<TOutput>(
        AIAgent agent,
        string userPrompt,
        ChatClientAgentRunOptions runOptions,
        Action<ChatFinishReason?> ensureFinishReasonValid,
        CancellationToken cancellationToken)
        where TOutput : notnull
    {
        var response = await agent.RunAsync(userPrompt, options: runOptions, cancellationToken: cancellationToken);
        ensureFinishReasonValid(response.FinishReason);

        var (parsed, cleanedJson) = StructuredOutputParser.ParseAndValidate<TOutput>(
            response.Text,
            validateStrictSchema: true);

        return new StructuredOutputExecutionResult<TOutput>(parsed, cleanedJson, response.Usage);
    }
}

/// <summary>
/// Requests generic JSON object output (<c>response_format: { type: "json_object" }</c>) for dynamic or legacy payloads.
/// </summary>
public sealed class JsonObjectOutputStrategy : IStructuredOutputStrategy
{
    public StructuredOutputMode Mode => StructuredOutputMode.JsonObject;

    public ChatResponseFormat? BuildResponseFormat<TOutput>() where TOutput : notnull =>
        ChatResponseFormat.Json;

    public async Task<StructuredOutputExecutionResult<TOutput>> ExecuteAsync<TOutput>(
        AIAgent agent,
        string userPrompt,
        ChatClientAgentRunOptions runOptions,
        Action<ChatFinishReason?> ensureFinishReasonValid,
        CancellationToken cancellationToken)
        where TOutput : notnull
    {
        var response = await agent.RunAsync(userPrompt, options: runOptions, cancellationToken: cancellationToken);
        ensureFinishReasonValid(response.FinishReason);

        var (parsed, cleanedJson) = StructuredOutputParser.ParseAndValidate<TOutput>(
            response.Text,
            validateStrictSchema: false);

        return new StructuredOutputExecutionResult<TOutput>(parsed, cleanedJson, response.Usage);
    }
}

/// <summary>
/// Uses Microsoft Agent Framework's native typed execution (<c>agent.RunAsync&lt;TOutput&gt;</c>)
/// with source-generated JSON serialization context and structural validation.
/// </summary>
public sealed class TypedResponseOutputStrategy : IStructuredOutputStrategy
{
    public StructuredOutputMode Mode => StructuredOutputMode.TypedResponse;

    public ChatResponseFormat? BuildResponseFormat<TOutput>() where TOutput : notnull => null;

    public async Task<StructuredOutputExecutionResult<TOutput>> ExecuteAsync<TOutput>(
        AIAgent agent,
        string userPrompt,
        ChatClientAgentRunOptions runOptions,
        Action<ChatFinishReason?> ensureFinishReasonValid,
        CancellationToken cancellationToken)
        where TOutput : notnull
    {
        var typedResponse = await agent.RunAsync<TOutput>(
            message: userPrompt,
            options: runOptions,
            serializerOptions: AiStructuredOutputJsonContext.CombinedOptions,
            cancellationToken: cancellationToken);

        ensureFinishReasonValid(typedResponse.FinishReason);
        StructuredOutputParser.ValidateTypedResult(typedResponse.Result, typedResponse.Text);

        var resultObj = typedResponse.Result!;
        var rawText = !string.IsNullOrWhiteSpace(typedResponse.Text)
            ? typedResponse.Text
            : JsonSerializer.Serialize(resultObj, AiStructuredOutputJsonContext.CombinedOptions);

        return new StructuredOutputExecutionResult<TOutput>(resultObj, rawText, typedResponse.Usage);
    }
}
