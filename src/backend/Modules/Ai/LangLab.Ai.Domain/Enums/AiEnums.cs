namespace LangLab.Ai.Domain.Enums;

public enum ReservationState
{
    Reserved = 0,
    Committed = 1,
    Released = 2,
    Failed = 3
}

public enum AiExecutionStatus
{
    Succeeded = 0,
    Moderated = 1,
    SchemaInvalid = 2,
    TimedOut = 3,
    RateLimited = 4,
    ProviderError = 5,
    Cancelled = 6
}

public enum AiSafetyReportStatus
{
    Open = 0,
    Reviewed = 1,
    Resolved = 2
}
