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
    Resolved = 2,
    Dismissed = 3
}

public enum AgentVersionStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}

public enum AgentEvalStatus
{
    NotRun = 0,
    Passed = 1,
    Failed = 2
}

public enum AiMessageRole
{
    User = 0,
    Assistant = 1
}

public enum AiMessageState
{
    Pending = 0,
    Completed = 1,
    Failed = 2,
    Cancelled = 3
}

public enum GenerationJobStatus
{
    Pending = 0,
    Completed = 1,
    ValidationFailed = 2,
    Failed = 3
}

public enum GeneratedExerciseReviewStatus
{
    Private = 0,
    PendingEditorialReview = 1,
    Approved = 2,
    Rejected = 3
}

public enum RoleplaySessionStatus
{
    Active = 0,
    Completed = 1
}

public enum StudyPlanState
{
    Draft = 0,
    Active = 1,
    Superseded = 2
}

public enum SpeechAttemptStatus
{
    Completed = 0,
    AudioDeleted = 1
}
