namespace LangLab.Ai.Domain.Constants;

public static class TranslationAttemptStatus
{
    public const string Pending = "pending";
    public const string Success = "success";
    public const string InvalidResponse = "invalid_response";
    public const string PartialFailure = "partial_failure";
    public const string Timeout = "timeout";
    public const string ProviderError = "provider_error";
    public const string Cancelled = "cancelled";
    public static string HttpError(int code) => $"http_{code}";
}
