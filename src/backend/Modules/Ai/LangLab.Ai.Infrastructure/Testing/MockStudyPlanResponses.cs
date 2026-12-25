using System.Text.RegularExpressions;
using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockStudyPlanResponses
{
    internal static StudyPlanAgentOutput Build(string userPrompt, bool isUk)
    {
        var budgetMatch = Regex.Match(userPrompt, @"DAILY_MINUTES_BUDGET=(\d+)");
        var dailyBudget = budgetMatch.Success && int.TryParse(budgetMatch.Groups[1].Value, out var parsed)
            ? Math.Clamp(parsed, 5, 120)
            : 15;

        var lessonIdMatches = Regex.Matches(userPrompt, @"- ([0-9a-fA-F-]{36})\s*\|\s*([A-Z0-9]+)\s*\|\s*([^(\r\n]+)");
        var publishedIds = lessonIdMatches
            .Select(m => (Id: Guid.TryParse(m.Groups[1].Value, out var g) ? g : Guid.Empty, Title: m.Groups[3].Value.Trim()))
            .Where(x => x.Id != Guid.Empty)
            .ToArray();

        var items = new List<RawStudyPlanItemOutput>();
        for (var day = 1; day <= 7; day++)
        {
            if (day is 1 or 3 or 5 && publishedIds.Length > 0)
            {
                var lesson = publishedIds[(day / 2) % publishedIds.Length];
                var lessonMins = Math.Min(dailyBudget, Math.Max(5, dailyBudget - 3));
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "lesson",
                    Title: lesson.Title,
                    ContentId: lesson.Id,
                    Minutes: lessonMins,
                    Reason: isUk ? "Основний урок каталогу для системного прогресу." : "Core published lesson to advance your CEFR path."));

                if (dailyBudget - lessonMins >= 3)
                {
                    items.Add(new RawStudyPlanItemOutput(
                        DayIndex: day,
                        ActivityType: "vocabulary",
                        Title: isUk ? "Швидке повторення слів" : "Quick vocabulary review",
                        ContentId: null,
                        Minutes: dailyBudget - lessonMins,
                        Reason: isUk ? "Закріплення нових слів із уроку." : "Reinforce key words from the lesson."));
                }
            }
            else if (day is 2 or 6)
            {
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "practice",
                    Title: isUk ? "Інтерактивні вправи на граматику" : "Interactive grammar drills",
                    ContentId: null,
                    Minutes: Math.Min(dailyBudget, 10),
                    Reason: isUk ? "Тренування типових структур без перевантаження." : "Targeted drills within your daily time budget."));
            }
            else if (day == 4)
            {
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "roleplay",
                    Title: isUk ? "Рольовий діалог у ресторані" : "Restaurant roleplay dialogue",
                    ContentId: null,
                    Minutes: Math.Min(dailyBudget, 10),
                    Reason: isUk ? "Жива розмовна практика в безпечному сценарії." : "Build speaking confidence in a guided scenario."));
            }
            else
            {
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "grammar",
                    Title: isUk ? "Повторення ключових правил тижня" : "Weekly grammar reference review",
                    ContentId: null,
                    Minutes: Math.Min(dailyBudget, 10),
                    Reason: isUk ? "Спокійне закріплення вивченого за тиждень." : "Consolidate what you learned throughout the week."));
            }
        }

        return new StudyPlanAgentOutput(
            Rationale: isUk
                ? $"План на 7 днів збалансовано під ваш темп ({dailyBudget} хв/день): чергуємо уроки каталогу, словник, практику та живі діалоги."
                : $"Your 7-day plan fits your {dailyBudget} min/day budget by alternating published lessons, vocabulary, practice drills, and dialogues.",
            Items: items);
    }
}
