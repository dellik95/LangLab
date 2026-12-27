
using System.ComponentModel;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public sealed record RawStudyPlanItemOutput(
    [property: Description("Day of the 7-day plan from 1 to 7.")]
    int DayIndex,
    [property: Description("One of: lesson, practice, vocabulary, grammar, ai_tutor, roleplay.")]
    string ActivityType,
    [property: Description("Activity or lesson title written in instructionLocale.")]
    string Title,
    [property: Description("For activityType 'lesson', an exact GUID from PUBLISHED_LESSONS; otherwise null.")]
    Guid? ContentId,
    [property: Description("Estimated duration in minutes; daily totals must not exceed DAILY_MINUTES_BUDGET.")]
    int Minutes,
    [property: Description("Short rationale written strictly in instructionLocale.")]
    string Reason);

public sealed record StudyPlanAgentOutput(
    [property: Description("Concise 2-sentence explanation of the weekly study strategy in instructionLocale.")]
    string Rationale,
    [property: Description("Ordered 7-day study activities.")]
    IReadOnlyList<RawStudyPlanItemOutput> Items);
