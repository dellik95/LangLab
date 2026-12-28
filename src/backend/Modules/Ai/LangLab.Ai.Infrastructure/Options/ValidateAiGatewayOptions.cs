using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Providers;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

internal sealed class ValidateAiGatewayOptions(IAiProviderStrategyResolver strategyResolver)
    : IValidateOptions<AiGatewayOptions>
{
    private const int RetryLimit = 5;
    private const int MinimumMaxDelayMs = 100;
    private const double MaximumJitter = 0.5;

    public ValidateOptionsResult Validate(string? name, AiGatewayOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (options.Timeout < 0 || options.Timeout > TimeSpan.FromMilliseconds(uint.MaxValue - 1).TotalSeconds)
            errors.AddError("AI:Timeout must be zero or a positive number of seconds supported by CancellationTokenSource.");

        if (options.DefaultMonthlySpendCapUsd < 0)
            errors.AddError("AI:DefaultMonthlySpendCapUsd cannot be negative.");
        if (!AiStructuredOutputModes.All.Any(mode => string.Equals(mode, options.StructuredOutputMode?.Trim(), StringComparison.OrdinalIgnoreCase)))
            errors.AddError($"AI:StructuredOutputMode must be one of: {string.Join(", ", AiStructuredOutputModes.All)}.");
        ValidateRetry(options.Retry, errors);
        ValidateProviders(options, errors);
        return errors.Build();
    }

    private static void ValidateRetry(AiRetryOptions retry, ValidateOptionsResultBuilder errors)
    {
        if (retry.MaxRetries is < 0 or > RetryLimit)
            errors.AddError($"AI:Retry:MaxRetries must be between 0 and {RetryLimit}.");
        if (retry.BaseDelayMs < AiRetryOptions.MinimumDelayMs)
            errors.AddError($"AI:Retry:BaseDelayMs must be at least {AiRetryOptions.MinimumDelayMs}.");
        if (retry.MaxDelayMs < Math.Max(MinimumMaxDelayMs, retry.BaseDelayMs))
            errors.AddError($"AI:Retry:MaxDelayMs must be at least {MinimumMaxDelayMs} and no less than AI:Retry:BaseDelayMs.");
        if (retry.JitterFactor is not (>= 0 and <= MaximumJitter))
            errors.AddError($"AI:Retry:JitterFactor must be between 0 and {MaximumJitter}.");
    }

    private void ValidateProviders(AiGatewayOptions options, ValidateOptionsResultBuilder errors)
    {
        var chatStrategy = strategyResolver.TryResolve(options.Provider);
        var embeddingStrategy = strategyResolver.TryResolve(options.EmbeddingProvider);

        if (chatStrategy is null && !string.Equals(options.Provider, AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase))
            errors.AddError($"AI:Provider must select {string.Join(", ", strategyResolver.All.Select(s => s.ProviderName))} or {AiGatewayOptions.MockProvider}.");
        if (embeddingStrategy is null && !string.Equals(options.EmbeddingProvider, AiGatewayOptions.Disabled, StringComparison.OrdinalIgnoreCase))
            errors.AddError($"AI:EmbeddingProvider must select {string.Join(", ", strategyResolver.All.Select(s => s.ProviderName))} or {AiGatewayOptions.Disabled}.");

        if (chatStrategy is not null)
        {
            var chat = chatStrategy.GetOptions(options);
            chatStrategy.ValidateConnection(chat, errors);
            if (string.IsNullOrWhiteSpace(chat.Model))
                errors.AddError($"AI:{chatStrategy.ProviderName}:Model is required for chat.");
            else if (chat.Model.Trim().Length > AiLimits.ModelMaxLength)
                errors.AddError($"AI:{chatStrategy.ProviderName}:Model cannot exceed {AiLimits.ModelMaxLength} characters.");
        }

        if (embeddingStrategy is not null)
        {
            var embeddings = embeddingStrategy.GetOptions(options);
            if (!ReferenceEquals(embeddingStrategy, chatStrategy))
                embeddingStrategy.ValidateConnection(embeddings, errors);
            if (string.IsNullOrWhiteSpace(embeddings.EmbeddingModel))
                errors.AddError($"AI:{embeddingStrategy.ProviderName}:EmbeddingModel is required for embeddings.");
            if (embeddings.EmbeddingDimensions <= 0)
                errors.AddError($"AI:{embeddingStrategy.ProviderName}:EmbeddingDimensions must be positive.");
        }
    }
}
