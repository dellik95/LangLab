namespace LangLab.Content.Domain.Enums;

public enum WritingDirection
{
    Ltr = 0,
    Rtl = 1
}

public enum PublicationStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}

public enum ImportEntityType
{
    Course = 0,
    Module = 1,
    Lesson = 2
}

public enum LearningActivityKind
{
    LessonStudy = 0,
    LessonCompleted = 1,
    PracticeCompleted = 2,
    DailyGoalMet = 3,
    SrsSessionCompleted = 4,
    ProgressSaved = 5
}

public enum XpEventType
{
    LessonCompleted = 0,
    PracticeCompleted = 1,
    SrsSessionCompleted = 2,
    DailyGoalMet = 3,
    LessonExerciseCompleted = 4
}

public enum ExerciseType
{
    MultipleChoice = 0,
    FillInBlank = 1,
    TrueFalse = 2,
    WordOrder = 3,
    Matching = 4,
    Translation = 5,
    Conjugation = 6,
    Dictation = 7,
    ReadingComprehension = 8,
    ErrorCorrection = 9,
    FreeWriting = 10,
    RoleplayPrompt = 11,
    SpokenResponse = 12
}

public enum PlacementAttemptStatus
{
    InProgress = 0,
    Completed = 1,
    Abandoned = 2
}

public enum ExerciseDifficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

public enum AccentPolicy
{
    Lenient = 0,
    Strict = 1
}

public enum TranslationDirection
{
    TargetToInstruction = 0,
    InstructionToTarget = 1
}

public enum ExerciseSessionStatus
{
    InProgress = 0,
    Completed = 1,
    Abandoned = 2
}

public enum WordSourceType
{
    Manual = 0,
    Lesson = 1,
    StarterPack = 2,
    AiTranslator = 3,
    AiTutor = 4
}

public enum SrsCardState
{
    New = 0,
    Learning = 1,
    Review = 2,
    Relearning = 3
}

public enum SrsRating
{
    Again = 1,
    Hard = 2,
    Good = 3,
    Easy = 4
}

public enum LessonReviewStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Rejected = 3
}

public enum MediaAssetKind
{
    Image = 0,
    Audio = 1,
    Document = 2
}

public enum MediaScanStatus
{
    Pending = 0,
    Clean = 1,
    Rejected = 2
}

public enum ContentImportJobStatus
{
    Preview = 0,
    Completed = 1,
    Failed = 2
}

public enum ContentIssueStatus
{
    Open = 0,
    InProgress = 1,
    Resolved = 2,
    Dismissed = 3
}
