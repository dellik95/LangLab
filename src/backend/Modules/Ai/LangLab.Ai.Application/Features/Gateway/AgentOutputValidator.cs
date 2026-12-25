using LangLab.Ai.Contracts;
using System.Diagnostics;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Logging;
using static LangLab.Ai.Application.Features.Gateway.ExecutionJournal;

namespace LangLab.Ai.Application.Features.Gateway;

internal sealed record Validated<T>(T Output, string Json);

internal sealed class AgentOutputValidator(IAiContentModerator moderator, IAiChatProvider provider, IClock clock,
    ExecutionJournal journal, ILogger logger)
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal async Task<Outcome<Validated<TOutput>>> ValidateOutputAsync<TOutput>(
        AiProviderResponse<TOutput> providerResponse, AgentRunRequest request, AgentVersion agent, RenderedPrompt renderedPrompt,
        Func<TOutput, bool> schemaValidator, string traceId, Stopwatch stopwatch, CancellationToken cancellationToken)
        where TOutput : notnull
    {
        // Reject leaked prompts before passing the response to the output moderator.
        var rawJson = AgentPrompt.StripCodeFences(providerResponse.RawContent);
        if (PromptInjectionGuard.ContainsSystemPromptLeak(rawJson))
        {
            await journal.LogExecutionAsync(
                request, agent, renderedPrompt.Parameters, providerResponse.InputTokens, providerResponse.OutputTokens,
                agent.CalculateCostUsd(providerResponse.InputTokens, providerResponse.OutputTokens),
                (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.Moderated,
                AiErrorCodes.PromptInjectionBlocked, traceId, clock.UtcNow, CancellationToken.None);
            RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "moderated_output", stopwatch.Elapsed.TotalMilliseconds, 0);
            return new DomainFailure(ValidationFailure.ForField(
                "text",
                renderedPrompt.Parameters.InstructionLocale == "uk"
                    ? "Відповідь заблоковано політикою безпеки AI."
                    : "Response was blocked by AI safety policy.",
                AiErrorCodes.PromptInjectionBlocked));
        }

        var outputModeration = await moderator.ModerateOutputAsync(rawJson, renderedPrompt.Parameters.InstructionLocale, cancellationToken);
        if (!outputModeration.IsAllowed)
        {
            await journal.LogExecutionAsync(
                request, agent, renderedPrompt.Parameters, providerResponse.InputTokens, providerResponse.OutputTokens,
                agent.CalculateCostUsd(providerResponse.InputTokens, providerResponse.OutputTokens),
                (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.Moderated,
                AiErrorCodes.ContentModerated, traceId, clock.UtcNow, CancellationToken.None);
            RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "moderated_output", stopwatch.Elapsed.TotalMilliseconds, 0);
            return new DomainFailure(ValidationFailure.ForField(
                "text",
                outputModeration.UserFriendlyMessage ?? "AI output blocked by safety moderation.",
                AiErrorCodes.ContentModerated));
        }

        // Prefer native typed output from the provider.
        TOutput? parsed = providerResponse.TypedOutput;
        if (parsed is null)
        {
            try
            {
                parsed = JsonSerializer.Deserialize<TOutput>(rawJson, JsonOptions);
            }
            catch (JsonException)
            {
                parsed = default;
            }
        }

        var actualTokens = providerResponse.InputTokens + providerResponse.OutputTokens;
        var actualCost = agent.CalculateCostUsd(providerResponse.InputTokens, providerResponse.OutputTokens);

        if (parsed is null || !schemaValidator(parsed))
        {
            await journal.LogExecutionAsync(
                request, agent, renderedPrompt.Parameters, providerResponse.InputTokens, providerResponse.OutputTokens,
                actualCost, (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.SchemaInvalid,
                AiErrorCodes.SchemaValidationFailed, traceId, clock.UtcNow, CancellationToken.None);
            RecordMetric(agent.AgentKey, providerResponse.ModelName, providerResponse.ProviderName, "schema_invalid", stopwatch.Elapsed.TotalMilliseconds, actualTokens);
            logger.LogWarning("AI gateway schema validation failed: agent={AgentKey} model={Model} durationMs={DurationMs} traceId={TraceId}",
                agent.AgentKey, providerResponse.ModelName, (int)stopwatch.ElapsedMilliseconds, traceId);

            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.SchemaValidationFailed,
                renderedPrompt.Parameters.InstructionLocale == "uk"
                    ? "AI повернув некоректний формат відповіді. Спробуйте ще раз."
                    : "AI returned an invalid structured response. Please try again."));
        }

        return new Validated<TOutput>(parsed, JsonSerializer.Serialize(parsed, JsonOptions));
    }
}
