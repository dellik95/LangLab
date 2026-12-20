using LangLab.Ai.Domain.Constants;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

internal sealed class ValidateAiGatewayOptions : IValidateOptions<AiGatewayOptions>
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
        if (options.DefaultMonthlyTokenLimit <= 0)
            errors.AddError("AI:DefaultMonthlyTokenLimit must be positive.");
        if (options.UltraMonthlyTokenLimit <= options.DefaultMonthlyTokenLimit)
            errors.AddError("AI:UltraMonthlyTokenLimit must exceed AI:DefaultMonthlyTokenLimit.");
        if (options.TeamMonthlyTokenLimit <= options.UltraMonthlyTokenLimit)
            errors.AddError("AI:TeamMonthlyTokenLimit must exceed AI:UltraMonthlyTokenLimit.");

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

    private static void ValidateProviders(AiGatewayOptions options, ValidateOptionsResultBuilder errors)
    {
        var chat = options.Chat;
        var embeddings = options.Embeddings;
        if (chat is null && !string.Equals(options.Provider, AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase))
            errors.AddError("AI:Provider must select Ollama, AzureAI, OpenAI or Mock.");
        if (embeddings is null && !string.Equals(options.EmbeddingProvider, AiGatewayOptions.Disabled, StringComparison.OrdinalIgnoreCase))
            errors.AddError("AI:EmbeddingProvider must select Ollama, AzureAI, OpenAI or None.");

        if (chat is not null)
        {
            ValidateConnection(options, options.Provider, chat, errors);
            if (string.IsNullOrWhiteSpace(chat.Model))
                errors.AddError($"AI:{options.Provider}:Model is required for chat.");
            else if (chat.Model.Trim().Length > AiLimits.ModelMaxLength)
                errors.AddError($"AI:{options.Provider}:Model cannot exceed {AiLimits.ModelMaxLength} characters.");
        }

        if (embeddings is not null)
        {
            if (embeddings != chat)
                ValidateConnection(options, options.EmbeddingProvider, embeddings, errors);
            if (string.IsNullOrWhiteSpace(embeddings.EmbeddingModel))
                errors.AddError($"AI:{options.EmbeddingProvider}:EmbeddingModel is required for embeddings.");
            if (embeddings.EmbeddingDimensions <= 0)
                errors.AddError($"AI:{options.EmbeddingProvider}:EmbeddingDimensions must be positive.");
        }
    }

    private static void ValidateConnection(AiGatewayOptions options, string section, AiProviderOptions provider,
        ValidateOptionsResultBuilder errors)
    {
        var local = provider == options.Ollama;
        if (!Uri.TryCreate(provider.Endpoint, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !(local && uri.Scheme == Uri.UriSchemeHttp)))
            errors.AddError($"AI:{section}:Endpoint must be an absolute {(local ? "HTTP or HTTPS" : "HTTPS")} URL.");
        if (provider == options.OpenAI && string.IsNullOrWhiteSpace(provider.ApiKey))
            errors.AddError("AI:OpenAI:ApiKey is required.");
    }
}
