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
    DailyGoalMet = 3
}

public enum XpEventType
{
    LessonCompleted = 0,
    PracticeCompleted = 1,
    SrsSessionCompleted = 2,
    DailyGoalMet = 3
}

public enum ExerciseType
{
    MultipleChoice = 0,
    FillInBlank = 1,
    TrueFalse = 2,
    WordOrder = 3,
    Matching = 4,
    Translation = 5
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
