namespace LangLab.Translation.Domain.Constants;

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
    public const string DefaultCurrency = "USD";
}

public static class TranslationRouteReasons
{
    public const string Eligible = "eligible";
    public const string Disabled = "disabled";
    public const string NotRegistered = "not_registered";
    public const string GuestDisallowed = "guest_disallowed";
    public const string NotReadyOrRegionBlocked = "not_ready_or_region_blocked";
    public const string LanguagePairUnsupported = "language_pair_unsupported";
    public const string OperationOrDirectionUnsupported = "operation_or_direction_unsupported";
    public const string ExceedsProviderUnitLimit = "exceeds_provider_unit_limit";
    public const string CircuitOpen = "circuit_open";
    public const string FallbackDisabled = "fallback_disabled";
}

public static class TranslationQualityReasons
{
    public const string EmptyOrTooLong = "empty_or_too_long";
    public const string NumbersDropped = "numbers_dropped";
    public const string WrongExplanationLocale = "wrong_explanation_locale";
    public const string WrongTargetLanguage = "wrong_target_language";
    public const string AmbiguousTargetScript = "ambiguous_target_script";
    public const string NegationMismatch = "negation_mismatch";
    public const string UnchangedText = "unchanged_text";
}
