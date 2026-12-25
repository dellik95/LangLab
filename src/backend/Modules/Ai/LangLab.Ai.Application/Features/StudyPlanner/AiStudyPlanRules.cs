using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public static class AiStudyPlanRules
{
    internal const int PlanDays = 7;
    private const double EstimatedPointsPerMinute = 3;
    private const int MinimumEstimatedMinutes = 10;
    private const int MaximumEstimatedMinutes = 60;
    private const int MinimumRequestedMinutes = 5;
    private const int MaximumRequestedMinutes = 120;

    internal static int ResolveDailyMinutes(int? requestedMinutes, int dailyGoalPoints) =>
        requestedMinutes is int minutes
            ? Math.Clamp(minutes, MinimumRequestedMinutes, MaximumRequestedMinutes)
            : Math.Clamp((int)Math.Round(dailyGoalPoints / EstimatedPointsPerMinute),
                MinimumEstimatedMinutes, MaximumEstimatedMinutes);

    internal static readonly HashSet<string> AllowedActivityTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "lesson", "practice", "vocabulary", "ai_tutor", "roleplay", "grammar"
    };

    /// <summary>
    /// Enforces both #43 invariants:
    /// 1) Lesson items referencing unpublished/non-existent lesson IDs are rejected.
    /// 2) Sum of planned minutes for every single day is strictly <= dailyMinutesBudget.
    /// </summary>
    public static IReadOnlyList<ValidatedPlanItem> ValidateAndClampSchedule(
        IReadOnlyList<RawStudyPlanItemOutput> rawItems,
        IReadOnlyDictionary<Guid, PublishedLessonRefDto> publishedById,
        IReadOnlyList<PublishedLessonRefDto> publishedCatalog,
        int dailyMinutesBudget,
        DateOnly fromDate,
        string locale)
    {
        var validated = new List<ValidatedPlanItem>();
        var minutesPerDay = new Dictionary<int, int>();
        var positionPerDay = new Dictionary<int, int>();

        foreach (var raw in rawItems.OrderBy(i => i.DayIndex))
        {
            var dayIndex = Math.Clamp(raw.DayIndex, 1, PlanDays);
            var type = AllowedActivityTypes.Contains(raw.ActivityType?.Trim() ?? string.Empty)
                ? raw.ActivityType!.Trim().ToLowerInvariant()
                : "practice";

            Guid? contentId = null;
            string routePath;
            var title = (raw.Title ?? string.Empty).Trim();

            if (type == "lesson")
            {
                // Strict catalog verification: reject unavailable/unpublished lesson IDs!
                if (raw.ContentId is { } cid)
                {
                    if (!publishedById.TryGetValue(cid, out var published))
                    {
                        continue; // Reject unavailable course/lesson!
                    }
                    contentId = published.LessonId;
                    routePath = $"/app/lessons/{published.LessonId}";
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        title = published.LessonTitle;
                    }
                }
                else if (publishedCatalog.Count > 0)
                {
                    var fallback = publishedCatalog[(dayIndex - 1) % publishedCatalog.Count];
                    contentId = fallback.LessonId;
                    routePath = $"/app/lessons/{fallback.LessonId}";
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        title = fallback.LessonTitle;
                    }
                }
                else
                {
                    // No published lessons exist -> skip lesson item rather than producing dead link
                    continue;
                }
            }
            else
            {
                routePath = type switch
                {
                    "vocabulary" => "/app/vocabulary",
                    "ai_tutor" => "/app/ai-tutor",
                    "roleplay" => "/app/ai/roleplay",
                    "grammar" => "/app/grammar",
                    _ => "/app/practice"
                };
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                title = locale == "en" ? "Focused Spanish Practice" : "Фокусна практика іспанської";
            }

            var usedMinutes = minutesPerDay.GetValueOrDefault(dayIndex, 0);
            var remainingBudget = dailyMinutesBudget - usedMinutes;
            if (remainingBudget < 3)
            {
                continue; // Day already reached dailyMinutesBudget cap
            }

            var requestedMinutes = Math.Clamp(raw.Minutes, 3, dailyMinutesBudget);
            var clampedMinutes = Math.Min(requestedMinutes, remainingBudget);

            var pos = positionPerDay.GetValueOrDefault(dayIndex, 0) + 1;
            positionPerDay[dayIndex] = pos;
            minutesPerDay[dayIndex] = usedMinutes + clampedMinutes;

            validated.Add(new ValidatedPlanItem(
                ScheduledDate: fromDate.AddDays(dayIndex - 1),
                DayIndex: dayIndex,
                Position: pos,
                ActivityType: type,
                Title: title,
                ContentId: contentId,
                RoutePath: routePath,
                Minutes: clampedMinutes,
                Reason: string.IsNullOrWhiteSpace(raw.Reason)
                    ? (locale == "en" ? "Matched to your CEFR level and daily time goal." : "Підібрано під ваш рівень CEFR та денний ліміт часу.")
                    : raw.Reason.Trim()));
        }

        return validated;
    }

    public sealed record ValidatedPlanItem(
        DateOnly ScheduledDate,
        int DayIndex,
        int Position,
        string ActivityType,
        string Title,
        Guid? ContentId,
        string RoutePath,
        int Minutes,
        string Reason);

    internal static StudyPlanDto MapPlan(StudyPlan plan, IReadOnlyList<StudyPlanItem>? explicitItems = null) =>
        new(
            plan.Id,
            plan.TargetLanguage,
            plan.InstructionLocale,
            plan.LevelCode,
            plan.Version,
            plan.DailyMinutesBudget,
            plan.FromDate,
            plan.ToDate,
            plan.State.ToString(),
            plan.Rationale,
            plan.PromptVersion,
            plan.Model,
            plan.TraceId,
            plan.CreatedAtUtc,
            plan.AcceptedAtUtc,
            (explicitItems ?? plan.Items)
                .OrderBy(i => i.DayIndex)
                .ThenBy(i => i.Position)
                .Select(MapItem)
                .ToArray());

    internal static StudyPlanItemDto MapItem(StudyPlanItem item) =>
        new(
            item.Id,
            item.ScheduledDate,
            item.DayIndex,
            item.Position,
            item.ActivityType,
            item.Title,
            item.ContentId,
            item.RoutePath,
            item.Minutes,
            item.Reason,
            item.IsCompleted,
            item.CompletedAtUtc);

    internal static string NormalizeLanguage(string? lang) =>
        string.IsNullOrWhiteSpace(lang) ? "es" : lang.Trim().ToLowerInvariant();
}
