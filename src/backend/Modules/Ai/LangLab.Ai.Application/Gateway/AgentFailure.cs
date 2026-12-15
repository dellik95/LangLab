using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Gateway;

internal sealed record AgentFailure(ReservationState State, AiExecutionStatus Status, string Code, string Metric, DomainFailure Error)
{
    public static AgentFailure Map(Exception exception, string locale, bool cancelled)
    {
        if (exception is AiProviderException { Kind: AiProviderErrorKind.TimedOut })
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
        if (exception is OperationCanceledException && !cancelled)
        {
            return new(ReservationState.Failed, AiExecutionStatus.TimedOut, AiErrorCodes.ProviderTimeout, "timeout",
                new DomainFailure(new UnexpectedFailure(
                AiErrorCodes.ProviderTimeout,
                "AI provider request timed out.")));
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
}
