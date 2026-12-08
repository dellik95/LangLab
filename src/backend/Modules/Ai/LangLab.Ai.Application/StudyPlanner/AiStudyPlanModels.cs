
namespace LangLab.Ai.Application.StudyPlanner;

public sealed record RawStudyPlanItemOutput(
    int DayIndex,
    string ActivityType,
    string Title,
    Guid? ContentId,
    int Minutes,
    string Reason);

public sealed record StudyPlanAgentOutput(
    string Rationale,
    IReadOnlyList<RawStudyPlanItemOutput> Items);
