namespace LangLab.Content.Domain.Offline;

public static class OfflineActionKinds
{
    public const string LessonProgress = "lesson_progress";
}

public enum OfflineActionStatus
{
    Applied,
    Duplicate,
    RevokedAccess,
    StaleRevision,
    Invalid,
    Conflict
}
