using System.Diagnostics;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AdminAiPlaygroundRules;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class RunPlaygroundCommandHandler(
    IAdminAiRepository repository,
    IAiChatProvider provider,
    IAiContentModerator moderator,
    PromptTemplateRenderer promptRenderer,
    IAiGatewayOptions options)
{
    private const decimal UsdToEurRate = 0.92m;

    public async Task<Outcome<PlaygroundRunResultDto>> HandleAsync(
        PlaygroundRunRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var agentKey = request.AgentKey?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(agentKey))
        {
            return new DomainFailure(ValidationFailure.ForField("agentKey", "Agent key is required."));
        }

        if (string.IsNullOrWhiteSpace(request.SampleInput))
        {
            return new DomainFailure(ValidationFailure.ForField("sampleInput", "Sample input is required."));
        }

        AgentVersion? version = null;
        if (request.VersionId.HasValue)
        {
            version = await repository.FindAgentVersionByIdAsync(request.VersionId.Value, cancellationToken);
        }
        else
        {
            var versions = await repository.GetAgentVersionsByKeyAsync(agentKey, track: false, cancellationToken);
            version = versions.FirstOrDefault(v => v.IsActive) ?? versions.FirstOrDefault();
        }

        var template = !string.IsNullOrWhiteSpace(request.SystemPromptTemplate)
            ? request.SystemPromptTemplate
            : version?.SystemPromptTemplate ?? string.Empty;
        var overridesJson = request.LanguageOverridesJson ?? version?.LanguageOverridesJson ?? "{}";
        var runtime = version is null ? null : options.Resolve(version);
        var model = options.ResolveEffectiveModel(string.IsNullOrWhiteSpace(request.Model) ? runtime?.Model : request.Model);
        var temperature = request.Temperature ?? version?.Temperature ?? AgentGenerationLimits.DefaultTemperature;
        var maxOutputTokens = request.MaxOutputTokens ?? version?.MaxOutputTokens ?? AgentGenerationLimits.DefaultOutputTokens;

        var targetLanguage = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
        var targetVariant = string.IsNullOrWhiteSpace(request.TargetVariant)
            ? DefaultVariant(targetLanguage)
            : request.TargetVariant.Trim();
        var instructionLocale = string.IsNullOrWhiteSpace(request.InstructionLocale) ? "uk" : request.InstructionLocale.Trim().ToLowerInvariant();
        var levelCode = string.IsNullOrWhiteSpace(request.LevelCode) ? "A1" : request.LevelCode.Trim().ToUpperInvariant();

        var renderOutcome = promptRenderer.Render(
            template,
            new PromptRenderParameters(targetLanguage, targetVariant, instructionLocale, "CEFR", levelCode),
            overridesJson);
        if (renderOutcome.Value is DomainFailure renderFailure)
        {
            return renderFailure;
        }

        var rendered = (RenderedPrompt)renderOutcome.Value;
        var traceId = $"pg-{Guid.NewGuid():N}"[..20];
        var sw = Stopwatch.StartNew();

        var inputModeration = await moderator.ModerateInputAsync(request.SampleInput, instructionLocale, cancellationToken);
        var injectionDetected = PromptInjectionGuard.ContainsPromptInjectionAttempt(request.SampleInput);

        if (!inputModeration.IsAllowed)
        {
            return new PlaygroundRunResultDto(
                AgentKey: agentKey,
                Model: model,
                Provider: provider.ProviderName,
                LanguageOverrideKey: rendered.LanguageOverrideKey,
                RenderedSystemPrompt: rendered.SystemPrompt,
                RawOutput: "{}",
                InputTokens: 0,
                OutputTokens: 0,
                CostUsd: 0m,
                CostEur: 0m,
                DurationMs: (int)sw.ElapsedMilliseconds,
                InputModerationAllowed: false,
                OutputModerationAllowed: false,
                PromptInjectionDetected: injectionDetected,
                ModerationMessage: inputModeration.UserFriendlyMessage,
                TraceId: traceId);
        }

        var isolatedSystem = PromptInjectionGuard.BuildIsolatedSystemPrompt(rendered.SystemPrompt);
        var userPrompt = BuildPlaygroundUserPrompt(agentKey, request.SampleInput, targetLanguage, instructionLocale, levelCode, injectionDetected);

        var configuredTimeout = options.Timeout > 0
            ? options.Timeout
            : version?.TimeoutSeconds ?? AiLimits.DefaultTimeoutSeconds;
        var timeoutSeconds = Math.Max(5, configuredTimeout);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        AiProviderResponse<JsonElement> response;
        try
        {
            response = await provider.CompleteStructuredAsync<JsonElement>(
                new AiProviderRequest(
                    AgentKey: agentKey,
                    Model: model,
                    SystemPrompt: isolatedSystem,
                    UserPrompt: userPrompt,
                    CorrelationId: traceId,
                    InstructionLocale: instructionLocale,
                    EnabledTools: [],
                    Temperature: Math.Clamp(temperature, AgentGenerationLimits.MinTemperature, AgentGenerationLimits.MaxTemperature),
                    MaxOutputTokens: Math.Clamp(maxOutputTokens, AgentGenerationLimits.MinOutputTokens, AgentGenerationLimits.MaxOutputTokens),
                    RequireJsonObject: true),
                timeoutCts.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return MapPlaygroundFailure(ex, provider.ProviderName, instructionLocale, timeoutCts.IsCancellationRequested);
        }

        var outputModeration = await moderator.ModerateOutputAsync(response.RawContent, instructionLocale, cancellationToken);
        var leakDetected = PromptInjectionGuard.ContainsSystemPromptLeak(response.RawContent);

        var costUsd = runtime?.CalculateCostUsd(response.InputTokens, response.OutputTokens) ?? 0m;
        var costEur = Math.Round(costUsd * UsdToEurRate, 6, MidpointRounding.AwayFromZero);

        return new PlaygroundRunResultDto(
            AgentKey: agentKey,
            Model: response.ModelName,
            Provider: response.ProviderName,
            LanguageOverrideKey: rendered.LanguageOverrideKey,
            RenderedSystemPrompt: rendered.SystemPrompt,
            RawOutput: response.RawContent,
            InputTokens: response.InputTokens,
            OutputTokens: response.OutputTokens,
            CostUsd: costUsd,
            CostEur: costEur,
            DurationMs: (int)sw.ElapsedMilliseconds,
            InputModerationAllowed: true,
            OutputModerationAllowed: outputModeration.IsAllowed && !leakDetected,
            PromptInjectionDetected: injectionDetected,
            ModerationMessage: leakDetected
                ? "System prompt boundary leak detected in output."
                : outputModeration.UserFriendlyMessage,
            TraceId: traceId);
    }

    private static DomainFailure MapPlaygroundFailure(
        Exception ex,
        string providerName,
        string locale,
        bool deadlineReached)
    {
        if (ex is AiProviderException { Kind: AiProviderErrorKind.TimedOut } || deadlineReached || ex is OperationCanceledException)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                locale == "uk"
                    ? $"Провайдер '{providerName}' не відповів вчасно. Перевірте доступність сервісу та повторіть спробу."
                    : $"AI provider '{providerName}' timed out. Check provider availability and try again.",
                UpstreamErrorKind.GatewayTimeout));
        }

        if (ex is AiProviderException { Kind: AiProviderErrorKind.RateLimited } rateLimit)
        {
            return new DomainFailure(new TooManyRequestsFailure(
                AiErrorCodes.ProviderRateLimited,
                locale == "uk"
                    ? $"Провайдер '{providerName}' тимчасово обмежив кількість запитів. Повторіть спробу пізніше."
                    : $"AI provider '{providerName}' is rate-limited. Please retry shortly.",
                rateLimit.RetryAfterSeconds ?? AiLimits.ProviderRetrySeconds));
        }

        if (ex is AiProviderException { Kind: AiProviderErrorKind.Refused })
        {
            return new DomainFailure(ValidationFailure.ForField(
                "sampleInput",
                locale == "uk"
                    ? "Модель відхилила тестовий запит через політику безпеки."
                    : "The AI model refused this test prompt due to safety policies.",
                AiErrorCodes.ContentModerated));
        }

        return new DomainFailure(new UnexpectedFailure(
            AiErrorCodes.ProviderUnavailable,
            locale == "uk"
                ? $"AI-провайдер '{providerName}' недоступний. Перевірте налаштування та запустіть сервіс."
                : $"AI provider '{providerName}' is unavailable. Check configuration and ensure the service is running.",
            UpstreamErrorKind.ServiceUnavailable));
    }
}
