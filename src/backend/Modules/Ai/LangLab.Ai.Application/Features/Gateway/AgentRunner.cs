using LangLab.Billing.Contracts;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Compliance;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using Microsoft.Extensions.Logging;
using static LangLab.Ai.Application.Features.Gateway.ExecutionJournal;

namespace LangLab.Ai.Application.Features.Gateway;

public sealed class AgentRunner(
    PlanTokenLimits limits,
    IAiRepository repository,
    IAiChatProvider provider,
    IAiContentModerator moderator,
    PromptTemplateRenderer promptRenderer,
    IAiGatewayOptions options,
    IClock clock,
    ILogger<AgentRunner> logger,
    IEntitlementChecker entitlements,
    IUserLearningContextReader? learningContextReader = null) : IAgentRunner
{

    public async Task<Outcome<AgentRunResult<TOutput>>> RunStructuredAsync<TOutput>(
        AgentRunRequest request,
        Func<TOutput, bool> schemaValidator,
        CancellationToken cancellationToken = default)
        where TOutput : notnull
    {
        var stopwatch = Stopwatch.StartNew();
        var journal = new ExecutionJournal(repository, provider, logger);
        var lifecycle = new ReservationLifecycle(repository, clock, logger, provider, journal);
        var validator = new AgentOutputValidator(moderator, provider, clock, journal, logger);
        var nowUtc = clock.UtcNow;
        var periodKey = nowUtc.UtcDateTime.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(request.RequestId) || request.RequestId.Length > AiLimits.RequestIdMaxLength)
            return (DomainFailure)ValidationFailure.ForField("requestId", "Invalid request id.");
        var traceId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? Guid.NewGuid().ToString("N")
            : request.CorrelationId.Trim();

        // 1. Enforce EU data residency policy (#115)
        if (options.EnforceEuResidency && !EuDataResidencyValidator.IsApprovedEuRegion(options.Region))
        {
            RecordMetric(request.AgentKey, options.DefaultModel, provider.ProviderName, "non_eu_rejected", stopwatch.Elapsed.TotalMilliseconds, 0);
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.NonEuRegionRejected,
                $"Configured AI region '{options.Region}' is not an approved EU data-residency region."));
        }

        // 2. Load active AgentVersion (#38) and apply optional runtime config overrides (instructions, tools, model, temperature)
        var agent = await repository.GetActiveAgentVersionAsync(request.AgentKey, cancellationToken);
        if (agent is null)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.AgentNotConfigured,
                $"AI agent '{request.AgentKey}' is not configured."));
        }

        if (!agent.IsEnabled)
        {
            return new DomainFailure(new ConflictFailure(
                AiErrorCodes.AgentDisabled,
                request.PromptParameters.InstructionLocale == "uk"
                    ? $"AI-агент '{agent.AgentKey}' тимчасово вимкнений адміністратором."
                    : $"AI agent '{agent.AgentKey}' is currently disabled by an administrator."));
        }

        var runtimeOverride = options.GetAgentOverride(agent.AgentKey);
        var effectiveTemplate = !string.IsNullOrWhiteSpace(runtimeOverride?.SystemPromptTemplate)
            ? runtimeOverride.SystemPromptTemplate
            : agent.SystemPromptTemplate;
        agent = options.Resolve(agent);
        var effectiveModel = agent.Model;
        var effectiveTools = runtimeOverride?.EnabledTools ?? AgentPrompt.ParseEnabledTools(agent.EnabledToolsJson);
        var effectiveTemperature = runtimeOverride?.Temperature ?? agent.Temperature;
        var effectiveMaxOutputTokens = runtimeOverride?.MaxOutputTokens ?? Math.Min(request.MaxOutputTokens, agent.MaxOutputTokens);

        // 3. Render parameterized prompt (#114) BEFORE any provider call
        var promptOutcome = promptRenderer.Render(effectiveTemplate, request.PromptParameters, agent.LanguageOverridesJson);
        if (promptOutcome.Value is DomainFailure promptFailure)
        {
            return promptFailure;
        }

        var renderedPrompt = (RenderedPrompt)promptOutcome.Value;

        // 4. Input content safety moderation (#115) BEFORE provider call
        var inputModeration = await moderator.ModerateInputAsync(
            request.UntrustedUserText,
            renderedPrompt.Parameters.InstructionLocale,
            cancellationToken);
        if (!inputModeration.IsAllowed)
        {
            await journal.LogExecutionAsync(
                request, agent, renderedPrompt.Parameters, 0, 0, 0m,
                (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.Moderated,
                AiErrorCodes.ContentModerated, traceId, nowUtc, cancellationToken);
            RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "moderated_input", stopwatch.Elapsed.TotalMilliseconds, 0);

            return new DomainFailure(ValidationFailure.ForField(
                "text",
                inputModeration.UserFriendlyMessage ?? "Request blocked by AI safety moderation.",
                AiErrorCodes.ContentModerated));
        }

        // 5. Enrich with learner goals/interests & isolate prompt injection attempts (#115)
        var (isolatedSystemPrompt, wrappedUserPrompt) =
            await AgentPrompt.PrepareAsync(request, renderedPrompt, learningContextReader, cancellationToken);

        // 6. Atomic budget reservation & idempotency check (#38)
        const int tokenEstimateParts = 2;
        var estimatedInputTokens = request.EstimatedTokens / tokenEstimateParts;
        var estimatedCost = agent.CalculateCostUsd(estimatedInputTokens, request.EstimatedTokens - estimatedInputTokens);
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            agent.AgentKey, agent.Version, agent.PromptVersion, effectiveModel, effectiveTools, effectiveTemperature,
            provider.ProviderName, schema = typeof(TOutput).FullName, isolatedSystemPrompt, wrappedUserPrompt,
            renderedPrompt.Parameters
        })));
        var reservationResult = await repository.TryReserveBudgetAsync(
            request.UserId,
            request.RequestId,
            hash,
            agent.AgentKey,
            periodKey,
            request.EstimatedTokens,
            estimatedCost,
            await AgentTokenLimit.ResolveAsync(limits, entitlements, request.UserId, agent.AgentKey, cancellationToken),
            options.DefaultMonthlySpendCapUsd,
            traceId,
            nowUtc,
            cancellationToken);

        var early = await lifecycle.ResolveReservationAsync(reservationResult, agent, request, renderedPrompt, schemaValidator,
            effectiveModel, traceId, nowUtc, stopwatch, cancellationToken);
        if (early is { } result) return result;

        var reservation = reservationResult.Reservation!;

        // 7. Execute provider with explicit timeout & configured structured output strategy
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var effectiveTimeoutSeconds = AiTimeoutPolicy.ResolveSeconds(options, agent.TimeoutSeconds);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(effectiveTimeoutSeconds));

        var configuredMode = options.StructuredOutputMode?.Trim();
        var useTypedResponse = string.Equals(configuredMode, AiStructuredOutputModes.TypedResponse, StringComparison.OrdinalIgnoreCase);
        var useJsonObjectOnly = string.Equals(configuredMode, AiStructuredOutputModes.JsonObject, StringComparison.OrdinalIgnoreCase);
        var requireNativeSchema = !useTypedResponse && !useJsonObjectOnly && request.RequireNativeSchema;
        var requireJsonObject = !useTypedResponse;

        AiProviderResponse<TOutput> providerResponse;
        Outcome<Validated<TOutput>> validation;
        try
        {
            providerResponse = await provider.CompleteStructuredAsync<TOutput>(
                new AiProviderRequest(
                    agent.AgentKey,
                    effectiveModel,
                    isolatedSystemPrompt,
                    wrappedUserPrompt,
                    traceId,
                    renderedPrompt.Parameters.InstructionLocale,
                    effectiveTools,
                    effectiveTemperature,
                    effectiveMaxOutputTokens,
                    RequireJsonObject: requireJsonObject,
                    RequireNativeSchema: requireNativeSchema),
                timeoutCts.Token);
            validation = await validator.ValidateOutputAsync(providerResponse, request, agent, renderedPrompt, schemaValidator,
                traceId, stopwatch, cancellationToken);
        }
        catch (Exception ex)
        {
            var failure = AgentFailure.Map(ex, renderedPrompt.Parameters.InstructionLocale,
                cancellationToken.IsCancellationRequested, timeoutCts.IsCancellationRequested);
            await lifecycle.ReleaseAsync(reservation.Id, failure.State);
            await journal.LogExecutionAsync(request, agent, renderedPrompt.Parameters, 0, 0, 0m,
                (int)stopwatch.ElapsedMilliseconds, failure.Status, failure.Code, traceId, clock.UtcNow, CancellationToken.None);
            RecordMetric(agent.AgentKey, effectiveModel, provider.ProviderName, failure.Metric, stopwatch.Elapsed.TotalMilliseconds, 0);
            if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested) throw;
            return failure.Error;
        }
        if (validation.Value is DomainFailure invalid)
        {
            await lifecycle.ReleaseAsync(reservation.Id, ReservationState.Failed);
            return invalid;
        }
        var (parsed, canonicalJson) = (Validated<TOutput>)validation.Value;
        var actualTokens = providerResponse.InputTokens + providerResponse.OutputTokens;
        var actualCost = agent.CalculateCostUsd(providerResponse.InputTokens, providerResponse.OutputTokens);
        if (!await lifecycle.CommitAsync(reservation.Id, actualTokens, actualCost, canonicalJson))
        {
            RecordMetric(agent.AgentKey, effectiveModel, provider.ProviderName, "commit_unconfirmed", stopwatch.Elapsed.TotalMilliseconds, actualTokens);
            return (DomainFailure)new ConflictFailure(AiErrorCodes.ReservationExpired, "Reservation is no longer active.");
        }
        await journal.LogExecutionAsync(
            request, agent, renderedPrompt.Parameters, providerResponse.InputTokens, providerResponse.OutputTokens,
            actualCost, (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.Succeeded,
            null, traceId, clock.UtcNow, cancellationToken);

        RecordMetric(agent.AgentKey, providerResponse.ModelName, providerResponse.ProviderName, "succeeded", stopwatch.Elapsed.TotalMilliseconds, actualTokens);
        logger.LogInformation(
            "AI gateway succeeded: agent={AgentKey} model={Model} provider={Provider} promptVersion={PromptVersion} durationMs={DurationMs} inputTokens={InputTokens} outputTokens={OutputTokens} traceId={TraceId}",
            agent.AgentKey, providerResponse.ModelName, providerResponse.ProviderName, agent.PromptVersion,
            (int)stopwatch.ElapsedMilliseconds, providerResponse.InputTokens, providerResponse.OutputTokens, traceId);

        return new AgentRunResult<TOutput>(
            parsed,
            providerResponse.ModelName,
            providerResponse.ProviderName,
            agent.PromptVersion,
            renderedPrompt.LanguageOverrideKey,
            providerResponse.InputTokens,
            providerResponse.OutputTokens,
            actualCost,
            traceId,
            FromIdempotentCache: false);
    }
}
