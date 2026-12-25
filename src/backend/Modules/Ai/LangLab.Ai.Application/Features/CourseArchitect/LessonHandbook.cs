namespace LangLab.Ai.Application.Features.CourseArchitect;

// Published langlab.handbook.v1 document consumed by the editor and student preview.
internal sealed record LessonHandbook(string Schema, string Location, int EstimatedMinutes, int XpReward,
    string[] Objectives, List<HandbookSection> Sections, HandbookPractice Practice, QuizItem[] Quiz,
    ReviewList[] ReviewLists, HandbookMission Mission);
internal sealed record HandbookSection(string Id, string Label, string Title, string Description, HandbookBlock[] Blocks);
internal sealed record HandbookBlock(string Id, string Kind, string Title, string[] Notes, BilingualExample[] Examples,
    HandbookTable[] Tables, DialogueTurn[] Dialogue);
internal sealed record HandbookPractice(string[] Words, AnsweredExercise[] Gaps, AnsweredExercise[] Translations);
internal sealed record HandbookMission(string Title, string Prompt, string[] Criteria);
internal sealed record ReviewList(string Title, ReviewItem[] Items);
internal sealed record ReviewItem(string Term, string Meaning);
