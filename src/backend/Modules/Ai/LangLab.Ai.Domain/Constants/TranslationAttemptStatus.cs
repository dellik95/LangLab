namespace LangLab.Ai.Domain.Constants;

public static class TranslationAttemptStatus
{
    public const string Pending = "pending";
    public const string Reserved = "reserved";
    public const string Dispatched = "dispatched";
    public const string Success = "success";
    public const string InvalidResponse = "invalid_response";
    public const string PartialFailure = "partial_failure";
    public const string Timeout = "timeout";
    public const string ProviderError = "provider_error";
    public const string Cancelled = "cancelled";
    public const string Rejected = "rejected";
    public const string Unknown = "unknown";

    public static string HttpError(int code) => $"http_{code}";

    public static bool IsInFlight(string status) =>
        status is Pending or Reserved or Dispatched;

    public static bool CountsTowardQuota(string status) =>
        status != Rejected;

    public static bool CountsTowardCircuit(string status) =>
        status is not (Pending or Reserved or Dispatched or Cancelled or Rejected);
}

public static class TranslationUnitTypes
{
    public const string Utf16Chars = "utf16_chars";
    public const string CodePoints = "code_points";
}
