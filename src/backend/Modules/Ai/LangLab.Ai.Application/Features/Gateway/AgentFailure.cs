using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Gateway;

internal sealed record AgentFailure(ReservationState State, AiExecutionStatus Status, string Code, string Metric, DomainFailure Error)
{
    public static AgentFailure Map(Exception exception, string locale, bool cancelled, bool deadlineReached)
    {
        // A provider can wrap cancellation in a transport exception when the deadline expires.
        if (exception is AiProviderException { Kind: AiProviderErrorKind.TimedOut }
            || (!cancelled && (deadlineReached || exception is OperationCanceledException)))
        {
            return new(ReservationState.Failed, AiExecutionStatus.TimedOut, AiErrorCodes.ProviderTimeout, "timeout",
                new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                locale == "uk"
                    ? "Час очікування відповіді AI вичерпано. Спробуйте повторити запит."
                    : "AI provider request timed out. Please try again.")));
        }
        if (exception is AiProviderException { Kind: AiProviderErrorKind.RateLimited } rateLimit)
        {
            return new(ReservationState.Released, AiExecutionStatus.RateLimited, AiErrorCodes.ProviderRateLimited, "provider_429",
                new DomainFailure(new TooManyRequestsFailure(
                AiErrorCodes.ProviderRateLimited,
                locale == "uk"
                    ? "AI-сервіс тимчасово перевантажений. Повторіть спробу за кілька секунд."
                    : "AI service is temporarily rate-limited. Please retry shortly.",
                rateLimit.RetryAfterSeconds ?? AiLimits.ProviderRetrySeconds)));
        }
        if (exception is AiProviderException { Kind: AiProviderErrorKind.Refused })
        {
            return new(ReservationState.Released, AiExecutionStatus.Moderated, AiErrorCodes.ContentModerated, "provider_refused",
                new DomainFailure(ValidationFailure.ForField(
                "text",
                locale == "uk"
                    ? "Модель відхилила запит через політику безпеки. Спробуйте переформулювати."
                    : "The AI model refused this request due to safety policies. Please rephrase.",
                AiErrorCodes.ContentModerated)));
        }
        if (exception is AiProviderException { Kind: AiProviderErrorKind.Truncated or AiProviderErrorKind.InvalidOutput } ex)
        {
            var errorCode = ex.Kind == AiProviderErrorKind.Truncated ? AiErrorCodes.OutputTruncated : AiErrorCodes.SchemaValidationFailed;
            var metricOutcome = ex.Kind == AiProviderErrorKind.Truncated ? "provider_truncated" : "invalid_output";
            return new(ReservationState.Failed, AiExecutionStatus.SchemaInvalid, errorCode, metricOutcome,
                new DomainFailure(new UnexpectedFailure(
                errorCode,
                locale == "uk"
                    ? "AI повернув неповну або некоректно структуровану відповідь. Спробуйте повторити запит."
                    : "The AI returned a truncated or malformed response. Please retry.")));
        }
        if (exception is OperationCanceledException)
        {
            return new(ReservationState.Released, AiExecutionStatus.Cancelled, AiErrorCodes.Cancelled, "cancelled",
                (DomainFailure)new UnexpectedFailure(AiErrorCodes.Cancelled, "Request cancelled."));
        }
        return new(ReservationState.Failed, AiExecutionStatus.ProviderError, AiErrorCodes.ProviderUnavailable, "provider_error",
                new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderUnavailable,
                locale == "uk"
                    ? "AI-сервіс тимчасово недоступний. Спробуйте пізніше."
                    : "AI service is temporarily unavailable. Please try again later.")));
    }

    /// <summary>
    /// Shared upstream failure mapper for Admin Playground, preserving provider-specific diagnostic messages
    /// and upstream HTTP status mappings (504 GatewayTimeout, 429 TooManyRequests, 400 Refused, 503 Unavailable).
    /// </summary>
    public static DomainFailure MapForPlayground(
        Exception exception,
        string providerName,
        string locale,
        bool deadlineReached)
    {
        if (exception is AiProviderException { Kind: AiProviderErrorKind.TimedOut } || deadlineReached || exception is OperationCanceledException)
        {
            return new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                locale == "uk"
                    ? $"Провайдер '{providerName}' не відповів вчасно. Перевірте доступність сервісу та повторіть спробу."
                    : $"AI provider '{providerName}' timed out. Check provider availability and try again.",
                UpstreamErrorKind.GatewayTimeout));
        }

        if (exception is AiProviderException { Kind: AiProviderErrorKind.RateLimited } rateLimit)
        {
            return new DomainFailure(new TooManyRequestsFailure(
                AiErrorCodes.ProviderRateLimited,
                locale == "uk"
                    ? $"Провайдер '{providerName}' тимчасово обмежив кількість запитів. Повторіть спробу пізніше."
                    : $"AI provider '{providerName}' is rate-limited. Please retry shortly.",
                rateLimit.RetryAfterSeconds ?? AiLimits.ProviderRetrySeconds));
        }

        if (exception is AiProviderException { Kind: AiProviderErrorKind.Refused })
        {
            return new DomainFailure(ValidationFailure.ForField(
                "sampleInput",
                locale == "uk"
                    ? "Модель відхилила тестовий запит через політику безпеки."
                    : "The AI model refused this test prompt due to safety policies.",
                AiErrorCodes.ContentModerated));
        }

        if (exception is AiProviderException { Kind: AiProviderErrorKind.Truncated or AiProviderErrorKind.InvalidOutput } outputEx)
        {
            var code = outputEx.Kind == AiProviderErrorKind.Truncated
                ? AiErrorCodes.OutputTruncated
                : AiErrorCodes.SchemaValidationFailed;
            return new DomainFailure(new UnexpectedFailure(
                code,
                locale == "uk"
                    ? $"Провайдер '{providerName}' повернув неповну або некоректну структуровану відповідь."
                    : $"AI provider '{providerName}' returned a truncated or invalid structured response."));
        }

        return new DomainFailure(new UnexpectedFailure(
            AiErrorCodes.ProviderUnavailable,
            locale == "uk"
                ? $"AI-провайдер '{providerName}' недоступний. Перевірте налаштування та запустіть сервіс."
                : $"AI provider '{providerName}' is unavailable. Check configuration and ensure the service is running.",
            UpstreamErrorKind.ServiceUnavailable));
    }
}
